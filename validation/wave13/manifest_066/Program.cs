using System.Data.Common;
using System.Text;
using System.Text.Json;
using GameOfGeeM2.CSharp.M2Engine;
using Microsoft.Data.Sqlite;

const string ChildSchema = "CREATE TABLE ItemElementAdd(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value INTEGER);CREATE TABLE ItemAddDataByte(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value INTEGER);CREATE TABLE ItemAddDataInt(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value INTEGER);CREATE TABLE ItemAddDataText(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value TEXT);CREATE TABLE ItemFlute(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value INTEGER,OverlapCount INTEGER);CREATE TABLE ItemProgress(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,IsOpen INTEGER,NameColor INTEGER,Count INTEGER,ShowType INTEGER,Max INTEGER,Value INTEGER,Level INTEGER,Name TEXT);CREATE TABLE ItemProperty(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Color INTEGER,BindType INTEGER,ShowFlag INTEGER,IsPercent INTEGER,HintModule INTEGER,Value INTEGER,Value2 INTEGER,Value3 INTEGER);CREATE TABLE ItemValueAdd(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value INTEGER);";
const string M2Schema = "CREATE TABLE db_constant(ConstName TEXT,ConstValue TEXT);CREATE TABLE Items(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,MakeIndex INTEGER,DBIndex INTEGER,Name TEXT,Dura INTEGER,DuraMax INTEGER,HeroM2DressEffect INTEGER,UpgradeCount INTEGER,IsStartTime INTEGER,LimitTime INTEGER,HeroM2Light INTEGER,Color INTEGER,IsBind INTEGER,BindOption INTEGER,Effect INTEGER,NewLooks INTEGER,NewShape INTEGER,FluteCount INTEGER,PropertyText TEXT,PropertyTextColor INTEGER,ItemFrom INTEGER,ItemFromMap TEXT,ItemFromMon TEXT,ItemFromMaker TEXT,ItemFromDate REAL,InsuranceCount INTEGER,NewExpand3 INTEGER,NewExpand4 INTEGER);CREATE TABLE UserShopItem(ShopID INTEGER,ItemID INTEGER,ItemDBName TEXT,ItemName TEXT);CREATE TABLE AuctionData(AuctionID INTEGER,ItemDBName TEXT,ItemName TEXT);" + ChildSchema + "INSERT INTO db_constant VALUES('version','20200916');";
const string ShopSchema = "CREATE TABLE UserShop(ShopID INTEGER PRIMARY KEY AUTOINCREMENT,HumanName TEXT UNIQUE,ShopName TEXT,IsBusiness INTEGER,CreateDate INTEGER DEFAULT 0,CareValue INTEGER DEFAULT 0);CREATE TABLE UserShopItem(ShopID INTEGER,ItemID INTEGER,ItemType INTEGER,CreateDate INTEGER,IsAllowSell INTEGER,MoneyType INTEGER,ItemPrice INTEGER,IsGetMoney INTEGER,BuyerName TEXT,ItemDBName TEXT,ItemName TEXT,PRIMARY KEY(ShopID,ItemID));CREATE TABLE Items(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,MakeIndex INTEGER,DBIndex INTEGER,Dura INTEGER);" + ChildSchema;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

CheckManifest();
CheckStringListHelper();
CheckStruckDamage();
CheckM2Data();
CheckStorage();
CheckUserShop();
Console.WriteLine("Wave13 manifest 066 checks passed.");

static void CheckManifest()
{
    using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
    var task = json.RootElement.GetProperty("tasks").EnumerateArray().Single(x => x.GetProperty("id").GetString() == "066");
    var expected = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["M2Engine\\SqliteM2DataDB.pas"] = "CSharpPort\\staged\\M2Engine\\SqliteM2DataDB.cs",
        ["M2Engine\\SqliteStorageDB.pas"] = "CSharpPort\\staged\\M2Engine\\SqliteStorageDB.cs",
        ["M2Engine\\SqliteUserShopDB.pas"] = "CSharpPort\\staged\\M2Engine\\SqliteUserShopDB.cs",
        ["M2Engine\\StringListHelper.pas"] = "CSharpPort\\staged\\M2Engine\\StringListHelper.cs",
        ["M2Engine\\StruckDamageAbsorbUtils.pas"] = "CSharpPort\\staged\\M2Engine\\StruckDamageAbsorbUtils.cs"
    };
    var files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 066 contains exactly five assigned units");
    foreach (var file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        string candidate = file.GetProperty("stagedCandidates").EnumerateArray().Single().GetString()!;
        Check(expected.TryGetValue(source, out var expectedCandidate) && candidate == expectedCandidate, $"exact mapping for {source}");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(source))), $"source is present for {source}");
    }
}

static void CheckStringListHelper()
{
    var list = new List<string> { "stale" };
    using var stream = new OneReadStream(Encoding.UTF8.GetBytes("one\r\ntwo\n"));
    StringListHelper.LoadFromStream(stream, list, defaultEncoding: Encoding.UTF8);
    Check(stream.ReadCalls == 1 && list.Count == 1 && list[0].Length == 9 && list[0].StartsWith("on", StringComparison.Ordinal) && list[0][2..].All(ch => ch == '\0'),
        "StringList performs one read and decodes the unread buffer tail as zero bytes");

    list.Clear();
    byte[] utf8 = Encoding.UTF8.GetBytes("前缀");
    StringListHelper.LoadFromStream(new MemoryStream(utf8), list, defaultEncoding: Encoding.ASCII);
    Check(list.Single() == "前缀", "StringList detects valid BOM-free UTF-8");
}

static void CheckStruckDamage()
{
    uint tick = 1000;
    int tickReads = 0;
    using var manager = new TStruckDamageAbsorbMgr(() => { tickReads++; return tick; }, _ => 0, StringComparer.OrdinalIgnoreCase);
    Check(manager.Add("Orc", 200, 50, 2) is { AbsorbDamageRate: 100, AbsorbDamageValue: 50 }, "damage rule caps values and stores sorted rule");
    Check(manager.Add("*", 100, 25, 0) is not null && manager.GetStruckDamage("unknown", 8) == 6, "wildcard damage rule uses Delphi rounding");
    Check(manager.Add("Wolf", 100, 10, 2) is not null, "second timed damage rule is added");
    Check(manager.GetStruckDamage("ORC", 8) == 4, "exact case-insensitive rule wins over wildcard");
    Check(manager.Add("Orc", 0, 1, 0) is null && manager.Count == 2, "zero rate removes an existing rule");
    tick = 3000;
    int readsBeforeRun = tickReads;
    manager.Run();
    Check(manager.Count == 1 && manager[0]!.MonsterName == "*" && tickReads == readsBeforeRun + 1,
        "timed rules expire at the exact tick boundary and permanent rules do not read the clock");
    Check(TStruckDamageAbsorbMgr.TickDiff(uint.MaxValue - 2, 1) == 3, "tick wrap preserves source formula");
}

static void CheckM2Data()
{
    string path = Path.Combine(Path.GetTempPath(), "manifest066-m2-" + Guid.NewGuid().ToString("N") + ".db");
    try
    {
        using var db = new SqliteM2DataDB(new SqliteM2DataHost
        {
            DatabasePath = path, ConnectionFactory = p => new SqliteConnection($"Data Source={p}"),
            CreateSchemaSql = M2Schema, CurrentVersion = "20200916"
        });
        db.Init();
        var item = new SqliteM2Item { MakeIndex = 55, DbIndex = 7, Name = "Blade", Dura = 90, DuraMax = 100, ItemFromDateTime = 2.5 };
        item.ValueAdd[2] = 9; item.ElementAdd[3] = 8;
        item.Progress[0].Open = true; item.Progress[0].Name = "Quest"; item.Properties[2].Values[0] = 4;
        db.SaveItem(11, 2, 4, item);
        using (var flute = db.DataBase!.CreateCommand()) { flute.CommandText = "INSERT INTO ItemFlute(ParentID,ItemType,ItemIndex,ValueIndex,Value,OverlapCount) VALUES(11,0,4,1,12,0)"; flute.ExecuteNonQuery(); }
        var loaded = db.LoadItems(11, 2, true).Single();
        Check(loaded.Item.MakeIndex == 55 && loaded.Item.ValueAdd[2] == 9 && loaded.Item.ElementAdd[3] == 8 &&
              loaded.Item.Flutes[1] is { GemIndex: 12, GemCount: 1 },
            "M2 bulk load preserves item arrays and the source's hard-coded flute type and zero-count default");
        Check(db.LoadItem(11, 2, 4).Properties[2].Values[0] == 4, "M2 data single-item load preserves properties");
    }
    finally { TryDelete(path); TryDelete(path + "-wal"); TryDelete(path + "-shm"); }
}

static void CheckStorage()
{
    const string cs = "Data Source=manifest066-storage;Mode=Memory;Cache=Shared";
    using var anchor = new SqliteConnection(cs); anchor.Open();
    Exec(anchor, "CREATE TABLE StorageEx(StorageID INTEGER PRIMARY KEY AUTOINCREMENT, HumanName TEXT UNIQUE); CREATE TABLE Items(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,MakeIndex INTEGER,DBIndex INTEGER);" + ChildSchema);
    var adapter = new StorageAdapter(); var diagnostics = new Diagnostics();
    var storage = new SqliteStorageDB(() => new SqliteConnection(cs), adapter, diagnostics);
    storage.Initialize();
    Check(storage.AddStorageItem(0, "Alice", "first") && storage.AddStorageItem(0, "Alice", "second"), "storage adds items and resolves a human id");
    var loaded = new List<object>(); int storageId = 0; storage.LoadStorageItems("Alice", loaded, ref storageId);
    Check(storageId == 1 && loaded.SequenceEqual(new object[] { "item-101", "item-102" }), "storage loads sorted item values: " + string.Join(",", loaded));
    Check(storage.DeleteStorageItem(storageId, "Alice", 101, 201), "storage deletes by make/db indexes");
    Check(storage.ClearStorageItem(storageId, "Alice") && storage.GetAllHumans().Count == 0, "storage clears rows used by the source's item-backed human query");
    storage.RenameHumanName("Alice", "Renamed");
    using var renamed = anchor.CreateCommand(); renamed.CommandText = "SELECT HumanName FROM StorageEx WHERE StorageID=1";
    Check(Convert.ToString(renamed.ExecuteScalar()) == "Renamed" && diagnostics.Errors.Count == 0, "storage rename and diagnostics preserve source behavior");
}

static void CheckUserShop()
{
    const string cs = "Data Source=manifest066-shop;Mode=Memory;Cache=Shared";
    using var anchor = new SqliteConnection(cs); anchor.Open(); Exec(anchor, ShopSchema);
    var repo = new ShopRepository(); var options = new ShopOptions(); var shop = new SqliteUserShopDatabase(() => new SqliteConnection(cs), repo, options, 1);
    Check(shop.AddShop("Alice shop", "Alice") && !shop.AddShop("Other", "Alice") && shop.AddShop("Bob shop", "Bob"), "shop creation enforces unique human owner");
    Check(!shop.UpdateHumanBusiness("Alice", true),
        "business update returns false because a completed UPDATE yields SQLITE_DONE");
    Check(shop.GetUserShopInfo("Alice") is { IsBusiness: true },
        "business update still changes the row");
    Check(shop.AddItem(1, NewShopItem(3, 40, "Silver")) && shop.AddItem(1, NewShopItem(4, 90, "Gold")), "shop item insertion delegates payload save");
    Check(shop.GetSellItems(false, 0, humanName: "Alice", category: ShopItemCategory.Selling).Count == 2, "shop listing reads active items");
    Check(shop.BuyItem(1, 1, "Buyer") && shop.GetMoneyItem(1, 1), "shop buy and money collection update state");
    Check(shop.DeleteItem(1, 2) && repo.Deleted.Contains((1, 1, 2)), "shop delete removes detail through repository");
}

static SqliteUserShopItem NewShopItem(byte type, int price, string name) => new() { ItemType = type, AllowSell = 1, Price = price, ItemName = name, ItemDbName = name, CreateDate = DateTime.UtcNow, ItemPayload = [1, 2, 3] };
static void Exec(SqliteConnection c, string sql) { using var command = c.CreateCommand(); command.CommandText = sql; command.ExecuteNonQuery(); }
static void TryDelete(string path) { try { if (File.Exists(path)) File.Delete(path); } catch { } }

sealed class OneReadStream(byte[] bytes) : MemoryStream(bytes)
{
    public int ReadCalls { get; private set; }
    public override int Read(byte[] buffer, int offset, int count) { ReadCalls++; return base.Read(buffer, offset, Math.Min(2, count)); }
}

sealed class StorageAdapter : ISqliteStorageItemAdapter
{
    public IReadOnlyList<object> LoadItems(DbConnection c, int parentId, int type, bool sortByDbIndex) { using var q = c.CreateCommand(); q.CommandText = "SELECT MakeIndex,DBIndex FROM Items WHERE ParentID=@p AND ItemType=@t ORDER BY DBIndex"; Add(q, "@p", parentId); Add(q, "@t", type); using var r = q.ExecuteReader(); var result = new List<object>(); while (r.Read()) result.Add($"item-{r.GetInt32(0)}"); return result; }
    public void SaveItem(DbConnection c, DbTransaction? tx, object item, int parentId, int type, int index) { using var q = c.CreateCommand(); q.Transaction = tx; q.CommandText = "INSERT INTO Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex) VALUES(@p,@t,@i,@m,@d)"; Add(q,"@p",parentId); Add(q,"@t",type); Add(q,"@i",index); Add(q,"@m",index == 1 ? 101 : 102); Add(q,"@d",index == 1 ? 201 : 202); q.ExecuteNonQuery(); }
    static void Add(DbCommand q, string n, object v) { var p=q.CreateParameter(); p.ParameterName=n;p.Value=v;q.Parameters.Add(p); }
}
sealed class Diagnostics : ISqliteStorageDiagnostics { public List<string> Errors { get; } = []; public void Report(string op, Exception e) => Errors.Add(op); }
sealed class ShopRepository : IShopItemRepository
{
    public List<(int,int,int)> Deleted { get; } = [];
    public void Save(DbConnection c, DbTransaction tx, int shop, int type, int id, ReadOnlyMemory<byte> payload) { using var q=c.CreateCommand(); q.Transaction=tx; q.CommandText="INSERT INTO Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,Dura) VALUES(@p,@t,@i,@m,17,900)"; Add(q,"@p",shop);Add(q,"@t",type);Add(q,"@i",id);Add(q,"@m",id+100);q.ExecuteNonQuery(); }
    public void Delete(DbConnection c, DbTransaction tx, int shop, int type, int id) { Deleted.Add((shop,type,id)); using var q=c.CreateCommand();q.Transaction=tx;q.CommandText="DELETE FROM Items WHERE ParentID=@p AND ItemType=@t AND ItemIndex=@i";Add(q,"@p",shop);Add(q,"@t",type);Add(q,"@i",id);q.ExecuteNonQuery(); }
    public SqliteUserShopItem Attach(DbConnection c, SqliteUserShopItem item) => item;
    static void Add(DbCommand q,string n,object v){var p=q.CreateParameter();p.ParameterName=n;p.Value=v;q.Parameters.Add(p);}
}
sealed class ShopOptions : ISqliteUserShopOptions { public bool OfflineCloseShops=>false; public bool TimedListingEnabled=>false; public int TimedListingMinutes=>60; public int MaxStorageItems=>10; public bool CanStoreExpiredItem(SqliteUserShopItem i)=>true; public void OnExpiredItemMoved(SqliteUserShopItem i){} public void LogDatabaseError(Exception e)=>throw new InvalidOperationException(e.Message,e); }

