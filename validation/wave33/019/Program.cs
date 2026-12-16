using System.Text;
using GameOfGeeM2.CSharp.M2Engine;
using Microsoft.Data.Sqlite;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding encoding = Encoding.GetEncoding(932, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Sources", "MySqlM2DataDB.pas"));
string grobal2 = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Sources", "Grobal2.pas"));
Check(pascal.Contains("OrderBindParamText(UserItem.Name)", StringComparison.Ordinal), "source saves Name from TUserItem");
Check(grobal2.Contains("Name: string[ITEM_NAME_LEN]", StringComparison.Ordinal) &&
      grobal2.Contains("sText: string[128]", StringComparison.Ordinal) &&
      grobal2.Contains("sMapName: string[MAP_NAME_LEN]", StringComparison.Ordinal) &&
      grobal2.Contains("sMonName: string[40]", StringComparison.Ordinal) &&
      grobal2.Contains("sMakerName: string[ACTOR_NAME_LEN]", StringComparison.Ordinal) &&
      grobal2.Contains("sName: string[31]", StringComparison.Ordinal) &&
      grobal2.Contains("sAddDataText: array [0 .. USER_ITEM_ADD_DATA_TEXT_COUNT - 1] of string[20]", StringComparison.Ordinal),
    "source record declares bounded ShortString fields");

using var db = new SqliteConnection("Data Source=:memory:");
db.Open();
Exec(db, "CREATE TABLE db_constant(ConstName TEXT PRIMARY KEY, ConstValue TEXT); INSERT INTO db_constant VALUES('m2data_version','20200916');");
Exec(db, "CREATE TABLE Items(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,MakeIndex INTEGER,DBIndex INTEGER,Name TEXT,Dura INTEGER,DuraMax INTEGER,HeroM2DressEffect INTEGER,UpgradeCount INTEGER,IsStartTime INTEGER,LimitTime INTEGER,HeroM2Light INTEGER,Color INTEGER,IsBind INTEGER,BindOption INTEGER,Effect INTEGER,NewLooks INTEGER,NewShape INTEGER,FluteCount INTEGER,PropertyText TEXT,PropertyTextColor INTEGER,ItemFrom INTEGER,ItemFromMap TEXT,ItemFromMon TEXT,ItemFromMaker TEXT,ItemFromDate REAL,InsuranceCount INTEGER,NewExpand3 INTEGER,NewExpand4 INTEGER,PRIMARY KEY(ParentID,ItemType,ItemIndex));");
Exec(db, "CREATE TABLE ItemValueAdd(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value INTEGER); CREATE TABLE ItemElementAdd(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value INTEGER); CREATE TABLE ItemAddDataByte(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value INTEGER); CREATE TABLE ItemAddDataInt(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value INTEGER); CREATE TABLE ItemAddDataText(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value TEXT);");
Exec(db, "CREATE TABLE ItemFlute(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value INTEGER,OverlapCount INTEGER); CREATE TABLE ItemProgress(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,IsOpen INTEGER,NameColor INTEGER,Count INTEGER,ShowType INTEGER,Max INTEGER,Value INTEGER,Level INTEGER,Name TEXT); CREATE TABLE ItemProperty(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Color INTEGER,BindType INTEGER,ShowFlag INTEGER,IsPercent INTEGER,HintModule INTEGER,Value INTEGER,Value2 INTEGER,Value3 INTEGER);");

using var store = new MySqlM2DataDB(new MySqlM2DataHost
{
    ConnectionFactory = () => db,
    LegacyShortStringEncoding = encoding
});
store.Initialize();

var item = new MySqlM2Item
{
    Name = new string('N', 61),
    PropertyText = new string('P', 129),
    ItemFromMap = new string('M', 31),
    ItemFromMonster = new string('O', 41),
    ItemFromMaker = new string('K', 15)
};
item.AddDataText[0] = new string('T', 21);
item.Progress[0].Open = true;
item.Progress[0].Name = new string('G', 32);
store.SaveItem(1, 0, 7, item);

Check(Convert.ToString(Scalar(db, "SELECT Name FROM Items WHERE ItemIndex=7")) == new string('N', 60), "save truncates item name to 60 ANSI bytes");
Check(Convert.ToString(Scalar(db, "SELECT PropertyText FROM Items WHERE ItemIndex=7")) == new string('P', 128), "save truncates property text to 128 ANSI bytes");
Check(Convert.ToString(Scalar(db, "SELECT ItemFromMap FROM Items WHERE ItemIndex=7")) == new string('M', 30), "save truncates map to 30 ANSI bytes");
Check(Convert.ToString(Scalar(db, "SELECT ItemFromMon FROM Items WHERE ItemIndex=7")) == new string('O', 40), "save truncates monster to 40 ANSI bytes");
Check(Convert.ToString(Scalar(db, "SELECT ItemFromMaker FROM Items WHERE ItemIndex=7")) == new string('K', 14), "save truncates maker to 14 ANSI bytes");
Check(Convert.ToString(Scalar(db, "SELECT Value FROM ItemAddDataText WHERE ValueIndex=0")) == new string('T', 20), "save truncates add-data text to 20 ANSI bytes");
Check(Convert.ToString(Scalar(db, "SELECT Name FROM ItemProgress WHERE ValueIndex=0")) == new string('G', 31), "save truncates progress label to 31 ANSI bytes");

var multibyte = new MySqlM2Item { Name = string.Concat(Enumerable.Repeat("界", 31)) };
store.SaveItem(1, 0, 8, multibyte);
Check(Convert.ToString(Scalar(db, "SELECT Name FROM Items WHERE ItemIndex=8")) == string.Concat(Enumerable.Repeat("界", 30)),
    "capacity is counted in the configured ANSI byte encoding, not UTF-16 chars");
string splitAtLeadByte = new string('A', 59) + "界";
byte[] splitBytes = encoding.GetBytes(splitAtLeadByte);
string splitExpected = encoding.GetString(splitBytes, 0, 60);
store.SaveItem(1, 0, 10, new MySqlM2Item { Name = splitAtLeadByte });
string splitStored = Convert.ToString(Scalar(db, "SELECT Name FROM Items WHERE ItemIndex=10"))!;
Check(splitStored == splitExpected && encoding.GetByteCount(splitStored) <= 60,
    "C# ACP decoding applies its replacement fallback when the byte capacity ends inside a CP932 character");
var unrepresentable = new MySqlM2Item { Name = "A😀B" };
store.SaveItem(1, 0, 9, unrepresentable);
string ansiRoundTrip = encoding.GetString(encoding.GetBytes("A😀B"));
Check(Convert.ToString(Scalar(db, "SELECT Name FROM Items WHERE ItemIndex=9")) == ansiRoundTrip,
    "ShortString assignment canonicalizes characters unavailable in the configured ANSI code page");

Exec(db, "UPDATE Items SET Name=printf('%080d',0),PropertyText=printf('%140d',0),ItemFromMap=printf('%040d',0),ItemFromMon=printf('%050d',0),ItemFromMaker=printf('%020d',0) WHERE ItemIndex=7;");
Exec(db, "UPDATE ItemAddDataText SET Value=printf('%025d',0) WHERE ValueIndex=0;");
Exec(db, "UPDATE ItemProgress SET Name=printf('%040d',0) WHERE ValueIndex=0;");
MySqlM2Item loaded = store.LoadItem(1, 0, 7);
Check(encoding.GetByteCount(loaded.Name) <= 60 && loaded.Name.Length == 60, "read constrains legacy oversized item names");
Check(loaded.PropertyText.Length == 128 && loaded.ItemFromMap.Length == 30 && loaded.ItemFromMonster.Length == 40 && loaded.ItemFromMaker.Length == 14,
    "read constrains base-record ShortString fields");
Check(loaded.AddDataText[0].Length == 20 && loaded.Progress[0].Name.Length == 31, "read constrains indexed and progress ShortString fields");

Console.WriteLine("MySqlM2DataDB Delphi ShortString byte-capacity checks passed.");

static void Exec(SqliteConnection db, string sql)
{
    using var command = db.CreateCommand();
    command.CommandText = sql;
    command.ExecuteNonQuery();
}

static object? Scalar(SqliteConnection db, string sql)
{
    using var command = db.CreateCommand();
    command.CommandText = sql;
    return command.ExecuteScalar();
}
