using GameOfGeeM2.CSharp.M2Engine;
using Microsoft.Data.Sqlite;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static SqliteConnection NewOpenDb()
{
    var db = new SqliteConnection("Data Source=:memory:");
    db.Open();
    return db;
}

static void Exec(SqliteConnection db, string sql)
{
    using var command = db.CreateCommand(); command.CommandText = sql; command.ExecuteNonQuery();
}

static object? Scalar(SqliteConnection db, string sql)
{
    using var command = db.CreateCommand(); command.CommandText = sql; return command.ExecuteScalar();
}

static void MigrationPlanChecks()
{
    var versions = new[] { 20180615, 20190314, 20190606, 20190929, 20200813 };
    var expected = new[] { "1,2,3,4,5", "2,3,4,5", "3,4,5", "4,5", "5" };
    for (int i = 0; i < versions.Length; i++)
        Check(string.Join(',', MySqlM2SchemaMigrator.Plan(versions[i])) == expected[i], $"version plan {versions[i]}");
    Check(MySqlM2SchemaMigrator.Plan(0).Count == 0, "missing version does not migrate");
    Check(MySqlM2SchemaMigrator.Plan(20200916).Count == 0, "current version does not migrate");
    Check(MySqlM2SchemaMigrator.Plan(20200917).Count == 0, "unknown future version does not migrate");
    Check(MySqlM2SchemaMigrator.StepSql(5).Count == 6, "step 5 drops and recreates all 3 tables");
    Check(MySqlM2SchemaMigrator.StepSql(5)[5].Contains("VARCHAR(30)", StringComparison.Ordinal), "text values retain 30-char type");
    Check(!MySqlM2DataDB.KeepAliveIsDue(599_999, 0) && MySqlM2DataDB.KeepAliveIsDue(600_000, 0),
        "idle connection keepalive runs at ten minutes, not before");
    Check(!MySqlM2DataDB.KeepAliveIsDue(99, uint.MaxValue - 599_899) &&
          MySqlM2DataDB.KeepAliveIsDue(100, uint.MaxValue - 599_899),
        "idle keepalive elapsed time uses wrapping Delphi DWORD subtraction");
}

static void MigrationExecutionChecks()
{
    using var db = NewOpenDb();
    Exec(db, "CREATE TABLE db_constant(ConstName TEXT PRIMARY KEY, ConstValue TEXT);");
    Exec(db, "INSERT INTO db_constant VALUES('m2data_version','20180615');");
    Exec(db, "CREATE TABLE ItemProperty(ValueIndex INTEGER PRIMARY KEY); CREATE TABLE ItemFlute(ValueIndex INTEGER PRIMARY KEY);");
    Exec(db, "CREATE TABLE Items(ItemIndex INTEGER PRIMARY KEY);");
    Exec(db, "CREATE TABLE ItemAddDataByte(ParentID INTEGER,Value INTEGER); CREATE TABLE ItemAddDataInt(ParentID INTEGER,Value INTEGER); CREATE TABLE ItemAddDataText(ParentID INTEGER,Value TEXT);");
    Exec(db, "INSERT INTO ItemAddDataByte VALUES(1,99); INSERT INTO ItemAddDataInt VALUES(1,88); INSERT INTO ItemAddDataText VALUES(1,'legacy');");

    var report = MySqlM2SchemaMigrator.Upgrade(db);
    Check(report.OriginalVersion == 20180615 && report.Succeeded, "all ordered migration steps commit");
    Check(string.Join(',', report.Steps.Select(s => s.Step)) == "1,2,3,4,5", "migration execution order");
    Check(Convert.ToString(Scalar(db, "SELECT ConstValue FROM db_constant WHERE ConstName='m2data_version'")) == MySqlM2SchemaMigrator.CurrentVersion, "version updated after migrations");
    Check(Convert.ToInt64(Scalar(db, "SELECT COUNT(*) FROM ItemAddDataByte")) == 0, "legacy adddata rows are dropped by source step 5");
    Exec(db, "INSERT INTO ItemAddDataText(ParentID,ItemType,ItemIndex,ValueIndex,Value) VALUES(1,0,0,0,'ok');");
    Check(Convert.ToString(Scalar(db, "SELECT Value FROM ItemAddDataText WHERE ParentID=1")) == "ok", "recreated adddata table accepts rows");

    using var failedDb = NewOpenDb();
    Exec(failedDb, "CREATE TABLE db_constant(ConstName TEXT PRIMARY KEY, ConstValue TEXT); INSERT INTO db_constant VALUES('m2data_version','20180615');");
    Exec(failedDb, "CREATE TABLE ItemProperty(Value2 INTEGER, Value3 INTEGER); CREATE TABLE ItemFlute(ValueIndex INTEGER); CREATE TABLE Items(ItemIndex INTEGER);");
    Exec(failedDb, "CREATE TABLE ItemAddDataByte(ParentID INTEGER); CREATE TABLE ItemAddDataInt(ParentID INTEGER); CREATE TABLE ItemAddDataText(ParentID INTEGER);");
    var failures = MySqlM2SchemaMigrator.Upgrade(failedDb);
    Check(!failures.Steps[0].Committed && failures.Steps[0].Error is not null, "step errors are reported after swallowed source exception");
    Check(failures.Steps.Skip(1).All(s => s.Committed), "later independent migration steps still run after a failed step");
}

static void ItemPersistenceChecks()
{
    var db = NewOpenDb();
    Exec(db, "CREATE TABLE db_constant(ConstName TEXT PRIMARY KEY, ConstValue TEXT); INSERT INTO db_constant VALUES('m2data_version','20200916');");
    Exec(db, "CREATE TABLE Items(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,MakeIndex INTEGER,DBIndex INTEGER,Name TEXT,Dura INTEGER,DuraMax INTEGER,HeroM2DressEffect INTEGER,UpgradeCount INTEGER,IsStartTime INTEGER,LimitTime INTEGER,HeroM2Light INTEGER,Color INTEGER,IsBind INTEGER,BindOption INTEGER,Effect INTEGER,NewLooks INTEGER,NewShape INTEGER,FluteCount INTEGER,PropertyText TEXT,PropertyTextColor INTEGER,ItemFrom INTEGER,ItemFromMap TEXT,ItemFromMon TEXT,ItemFromMaker TEXT,ItemFromDate REAL,InsuranceCount INTEGER,NewExpand3 INTEGER,NewExpand4 INTEGER,PRIMARY KEY(ParentID,ItemType,ItemIndex));");
    Exec(db, "CREATE TABLE ItemValueAdd(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value INTEGER); CREATE TABLE ItemElementAdd(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value INTEGER); CREATE TABLE ItemAddDataByte(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value INTEGER); CREATE TABLE ItemAddDataInt(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value INTEGER); CREATE TABLE ItemAddDataText(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value TEXT);");
    Exec(db, "CREATE TABLE ItemFlute(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Value INTEGER,OverlapCount INTEGER); CREATE TABLE ItemProgress(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,IsOpen INTEGER,NameColor INTEGER,Count INTEGER,ShowType INTEGER,Max INTEGER,Value INTEGER,Level INTEGER,Name TEXT); CREATE TABLE ItemProperty(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,ValueIndex INTEGER,Color INTEGER,BindType INTEGER,ShowFlag INTEGER,IsPercent INTEGER,HintModule INTEGER,Value INTEGER,Value2 INTEGER,Value3 INTEGER);");

    bool configured = false;
    using var store = new MySqlM2DataDB(new MySqlM2DataHost
    {
        ConnectionFactory = () => db,
        ConfigureConnection = _ => configured = true
    });
    store.Initialize();
    Check(configured && store.MigrationReport?.OriginalVersion == 20200916, "host config callback and current-schema initialization");

    var item = new MySqlM2Item
    {
        MakeIndex = 10001, DbIndex = 321, Name = "测试'sword", Dura = 14, DuraMax = 88,
        HeroDressEffect = 0xF0000001u, StartTime = true, IsBind = true, ItemFromDateTime = 45292.5,
        ItemFromMap = "地图", ItemFromMonster = "怪物", ItemFromMaker = "制作者", NewExpand3 = 9, NewExpand4 = 10
    };
    item.ValueAdd[13] = 77; item.ElementAdd[29] = 55; item.AddDataByte[19] = 4; item.AddDataInt[9] = -3;
    item.AddDataText[1] = "引号'和中文"; item.Flutes[2].GemIndex = 555; item.Flutes[2].GemCount = 0;
    item.Progress[1].Open = true; item.Progress[1].Name = "里程"; item.Progress[1].Value = 4;
    item.Properties[19].HintModule = 6; item.Properties[19].Values[0] = -1; item.Properties[19].Values[1] = 2;
    item.Properties[0].Values[0] = -5; // negative-only custom-property data is intentionally skipped
    store.SaveItem(7, 3, 44, item);
    Check(Convert.ToInt64(Scalar(db, "SELECT COUNT(*) FROM ItemProperty WHERE ValueIndex=19")) == 1, "positive custom property row saved");
    Check(Convert.ToInt64(Scalar(db, "SELECT COUNT(*) FROM ItemProperty WHERE ValueIndex=0")) == 0, "negative-only custom property row skipped");

    using (var cmd = db.CreateCommand()) { cmd.CommandText = "INSERT INTO ItemFlute VALUES(7,0,44,3,900,0)"; cmd.ExecuteNonQuery(); }
    var sorted = store.LoadItems(7, 3, sortByDbIndex: true).Single();
    Check(sorted.ItemIndex == 44 && sorted.Item.Name == item.Name && sorted.Item.HeroDressEffect == item.HeroDressEffect, "bulk core-column mapping and high bit");
    Check(sorted.Item.ValueAdd[13] == 77 && sorted.Item.ElementAdd[29] == 55 && sorted.Item.AddDataByte[19] == 4 && sorted.Item.AddDataInt[9] == -3, "indexed array records map by bounds-checked index");
    Check(sorted.Item.AddDataText[1] == "引号'和中文" && sorted.Item.ItemFromDateTime == 45292.5, "text parameterization and Delphi TDateTime numeric preservation");
    Check(sorted.Item.Flutes[3].GemIndex == 900 && sorted.Item.Flutes[3].GemCount == 1, "bulk-load ItemType=0 flute quirk and count normalization");
    Check(sorted.Item.Flutes[2].GemIndex == 0, "bulk-load excludes actual-type flute rows per Delphi source");
    Check(sorted.Item.Progress[1].Open && sorted.Item.Progress[1].Name == "里程" && sorted.Item.Properties[19].Values[0] == -1 && sorted.Item.Properties[19].HintModule == 6, "progress and extended property mapping");

    var single = store.LoadItem(7, 3, 44);
    Check(single.Flutes[2].GemIndex == 555 && single.Flutes[2].GemCount == 1 && single.Flutes[3].GemIndex == 0, "single-load uses requested flute ItemType");

    // Pascal TUserItem stores these database columns and child values in packed Byte/Word fields.
    // The adapter's Int32 DTO must therefore wrap at the same assignment boundary on write.
    var narrow = new MySqlM2Item
    {
        DbIndex = 65_537, Dura = -1, DuraMax = 65_536, UpgradeCount = 261, HeroLight = 257,
        Color = -1, BindOption = 258, Effect = -1, NewLooks = 65_536, NewShape = 65_537, FluteCount = 260,
        PropertyTextColor = 258, ItemFromType = 258, InsuranceCount = -1, NewExpand3 = 65_536, NewExpand4 = 65_537
    };
    narrow.ElementAdd[0] = -1; narrow.ElementAdd[1] = 65_536;
    narrow.AddDataByte[0] = -1; narrow.AddDataByte[1] = 256;
    narrow.Flutes[0].GemIndex = 65_537; narrow.Flutes[0].GemCount = -1;
    narrow.Flutes[1].GemIndex = 65_536;
    narrow.Progress[0] = new MySqlM2Progress
    {
        Open = true, NameColor = 257, Count = -1, ShowType = 258, Max = -1, Value = 65_536, Level = 65_537
    };
    narrow.Properties[0].Color = 257; narrow.Properties[0].BindType = -1; narrow.Properties[0].ShowFlag = 256;
    narrow.Properties[0].Percent = 258; narrow.Properties[0].HintModule = 511; narrow.Properties[0].Values[0] = 1;
    store.SaveItem(8, 2, 9, narrow);
    var narrowed = store.LoadItem(8, 2, 9);
    Check(narrowed.DbIndex == 1 && narrowed.Dura == ushort.MaxValue && narrowed.DuraMax == 0, "base integer fields narrow to Delphi Word");
    Check(narrowed.UpgradeCount == 5 && narrowed.HeroLight == 1 && narrowed.Color == byte.MaxValue && narrowed.BindOption == 2, "base byte fields narrow unchecked");
    Check(narrowed.Effect == ushort.MaxValue && narrowed.NewLooks == 0 && narrowed.NewShape == 1 && narrowed.FluteCount == 4, "effect/look/shape/groove width narrowing");
    Check(narrowed.PropertyTextColor == 2 && narrowed.ItemFromType == 2 && narrowed.InsuranceCount == ushort.MaxValue && narrowed.NewExpand3 == 0 && narrowed.NewExpand4 == 1, "item source and expansion field narrowing");
    Check(narrowed.ElementAdd[0] == ushort.MaxValue && narrowed.ElementAdd[1] == 0 && narrowed.AddDataByte[0] == byte.MaxValue && narrowed.AddDataByte[1] == 0, "indexed Word and Byte values narrow and zero values are omitted");
    Check(narrowed.Flutes[0].GemIndex == 1 && narrowed.Flutes[0].GemCount == ushort.MaxValue && narrowed.Flutes[1].GemIndex == 0, "flute values narrow to Word");
    Check(narrowed.Progress[0].NameColor == 1 && narrowed.Progress[0].Count == byte.MaxValue && narrowed.Progress[0].ShowType == 2 &&
        narrowed.Progress[0].Max == ushort.MaxValue && narrowed.Progress[0].Value == 0 && narrowed.Progress[0].Level == 1, "progress Byte/Word fields narrow");
    Check(narrowed.Properties[0].Color == 1 && narrowed.Properties[0].BindType == byte.MaxValue && narrowed.Properties[0].ShowFlag == 0 &&
        narrowed.Properties[0].Percent == 2 && narrowed.Properties[0].HintModule == byte.MaxValue, "custom property Byte fields narrow");

    // Also verify narrowing on read when an old or hand-edited DB contains out-of-range values.
    Exec(db, "UPDATE Items SET Dura=70000,Color=-2 WHERE ParentID=8 AND ItemType=2 AND ItemIndex=9;");
    Exec(db, "UPDATE ItemElementAdd SET Value=65536 WHERE ParentID=8 AND ItemType=2 AND ItemIndex=9 AND ValueIndex=0;");
    Exec(db, "UPDATE ItemAddDataByte SET Value=258 WHERE ParentID=8 AND ItemType=2 AND ItemIndex=9 AND ValueIndex=0;");
    var readNarrowed = store.LoadItem(8, 2, 9);
    Check(readNarrowed.Dura == unchecked((ushort)70_000) && readNarrowed.Color == unchecked((byte)-2), "reader narrows base numeric fields to declared widths");
    Check(readNarrowed.ElementAdd[0] == 0 && readNarrowed.AddDataByte[0] == 2, "reader narrows indexed numeric fields to declared widths");
    store.Final();
}

MigrationPlanChecks();
MigrationExecutionChecks();
ItemPersistenceChecks();
Console.WriteLine("MySqlM2DataDB migration and item persistence checks passed.");
