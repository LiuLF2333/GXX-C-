using Microsoft.Data.Sqlite;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var path = Path.Combine(Path.GetTempPath(), "m2data-port-038-" + Guid.NewGuid().ToString("N") + ".db");
var logged = new List<string>();
var host = new SqliteM2DataHost
{
    DatabasePath = path,
    ConnectionFactory = p => new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = p }.ToString()),
    CreateSchemaSql = SqliteCreateTableSql.SQLITE_CREATE_M2DATA_TABLES,
    CurrentVersion = "20200916",
    AuctionItemType = 5,
    GetStandardItemName = index => "DB-" + index,
    ProcessItemName = value => "P:" + value,
    Log = logged.Add
};

try
{
    using (var db = new SqliteM2DataDB(host))
    {
        db.Init();
        var item = new SqliteM2Item
        {
            MakeIndex = 101, DbIndex = 202, Name = "测试物品", Dura = 700, DuraMax = 900,
            HeroDressEffect = 0xFEDCBA98, UpgradeCount = 3, StartTime = true, LimitTime = 1234,
            HeroLight = 7, Color = 8, IsBind = true, BindOption = 9, Effect = 10, NewLooks = 11,
            NewShape = 12, FluteCount = 2, PropertyText = "特性", PropertyTextColor = 0xABCD,
            ItemFromType = 4, ItemFromMap = "Map", ItemFromMonster = "Monster", ItemFromMaker = "Maker",
            ItemFromDateTime = 45000.25, InsuranceCount = 13, NewExpand3 = 14, NewExpand4 = 15
        };
        item.ValueAdd[0] = 31; item.ValueAdd[13] = 44;
        item.ElementAdd[29] = 56; item.AddDataByte[19] = 67; item.AddDataInt[9] = 78;
        item.AddDataText[1] = "文本";
        item.Flutes[2].GemIndex = 777; item.Flutes[2].GemCount = 0;
        item.Progress[1] = new SqliteM2Progress { Open = true, NameColor = 2, Count = 3, ShowType = 4, Max = 5, Value = 6, Level = 7, Name = "进度" };
        item.Properties[19] = new SqliteM2Property { Color = 5, BindType = 6, ShowFlag = 7, Percent = 8, HintModule = 9 };
        item.Properties[19].Values[0] = 10; item.Properties[19].Values[1] = -11; item.Properties[19].Values[2] = 12;
        db.SaveItem(42, 5, 3, item);

        var loaded = db.LoadItem(42, 5, 3);
        Check(loaded.MakeIndex == 101 && loaded.DbIndex == 202 && loaded.Name == "测试物品", "base item columns");
        Check(loaded.HeroDressEffect == 0xFEDCBA98 && loaded.StartTime && loaded.IsBind, "unsigned/bool fields");
        Check(loaded.ItemFromDateTime == 45000.25 && loaded.ItemFromType == 4 && loaded.NewExpand4 == 15, "date and expanded columns");
        Check(loaded.ValueAdd[0] == 31 && loaded.ValueAdd[13] == 44 && loaded.ElementAdd[29] == 56, "indexed item values");
        Check(loaded.AddDataByte[19] == 67 && loaded.AddDataInt[9] == 78 && loaded.AddDataText[1] == "文本", "add data boundaries/text");
        Check(loaded.Flutes[2].GemIndex == 777 && loaded.Flutes[2].GemCount == 1, "legacy missing flute overlap default");
        Check(loaded.Progress[1].Open && loaded.Progress[1].Name == "进度", "progress child row");
        Check(loaded.Properties[19].Values[0] == 10 && loaded.Properties[19].Values[1] == -11 && loaded.Properties[19].Values[2] == 12, "property row values");

        var rows = db.LoadItems(42, 5, sortByDbIndex: true);
        Check(rows.Count == 1 && rows[0].ItemIndex == 3 && rows[0].Item.DbIndex == 202, "bulk load and order");
        // Delphi bulk load accidentally binds ItemType=0 for flute rows; preserve and verify that behavior.
        Check(rows[0].Item.Flutes[2].GemIndex == 0, "bulk load flute ItemType=0 source quirk");

        var another = new SqliteM2Item { DbIndex = 100, Name = "second" };
        db.SaveItem(42, 5, 4, another);
        var sorted = db.LoadItems(42, 5, sortByDbIndex: true);
        Check(sorted.Count == 2 && sorted[0].ItemIndex == 4 && sorted[1].ItemIndex == 3, "DBIndex sort");
        Check(logged.Count == 0, "no unexpected DB errors");
        db.Final();
    }

    // Initialization of an existing DB applies the same PRAGMAs/backfill path and can reopen cleanly.
    using (var reopened = new SqliteM2DataDB(host))
    {
        reopened.Init();
        var loaded = reopened.LoadItem(42, 5, 3);
        Check(loaded.Name == "测试物品", "reopen persistence");
    }

    // Delphi does not catch errors from preparing/stepping the db_constant query
    // in DoUpdate. A structurally incomplete existing database must abort Init
    // instead of silently skipping migration and reaching name backfill.
    var incompletePath = Path.Combine(Path.GetTempPath(), "m2data-port-038-incomplete-" + Guid.NewGuid().ToString("N") + ".db");
    try
    {
        using (var incomplete = new SqliteConnection($"Data Source={incompletePath}"))
        {
            incomplete.Open();
            using var command = incomplete.CreateCommand();
            command.CommandText = "CREATE TABLE Items(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,DBIndex INTEGER,Name TEXT); CREATE TABLE UserShopItem(ShopID INTEGER,ItemID INTEGER,ItemDBName TEXT,ItemName TEXT); CREATE TABLE AuctionData(AuctionID INTEGER,ItemDBName TEXT,ItemName TEXT);";
            command.ExecuteNonQuery();
        }

        bool missingVersionTablePropagated = false;
        try
        {
            using var malformedDb = new SqliteM2DataDB(new SqliteM2DataHost
            {
                DatabasePath = incompletePath,
                ConnectionFactory = host.ConnectionFactory,
                CreateSchemaSql = host.CreateSchemaSql,
                CurrentVersion = host.CurrentVersion,
                AuctionItemType = host.AuctionItemType,
                GetStandardItemName = host.GetStandardItemName,
                ProcessItemName = host.ProcessItemName,
                Log = host.Log
            });
            malformedDb.Init();
        }
        catch (SqliteException e) when (e.Message.Contains("db_constant", StringComparison.OrdinalIgnoreCase))
        {
            missingVersionTablePropagated = true;
        }
        Check(missingVersionTablePropagated, "missing db_constant aborts initialization like the unhandled Delphi statement error");

        string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SqliteM2DataDB.pas"));
        int doUpdate = source.IndexOf("procedure TSqliteM2DataDB.DoUpdate;", StringComparison.Ordinal);
        Check(doUpdate >= 0 && source.IndexOf("sm.Prepare;", doUpdate, StringComparison.Ordinal) >= 0,
            "Pascal DoUpdate prepares version lookup without a surrounding handler");
    }
    finally
    {
        foreach (var suffix in new[] { "", "-shm", "-wal" })
            try { if (File.Exists(incompletePath + suffix)) File.Delete(incompletePath + suffix); } catch { }
    }

    Console.WriteLine("SqliteM2DataDB compatibility checks passed.");
}
finally
{
    foreach (var suffix in new[] { "", "-shm", "-wal" })
        try { if (File.Exists(path + suffix)) File.Delete(path + suffix); } catch { }
}
