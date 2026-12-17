using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.M2Engine;
using Microsoft.Data.Sqlite;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding legacyEncoding = Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);

CheckSourceAnchors();
CheckNativeSqliteColumnSemantics();
CheckCanonicalSchemaAndStorageIdentity();
CheckInitializationBranchAndBackfill(legacyEncoding);
CheckPackedPersistenceAndNulls(legacyEncoding);
CheckMigrationBranches();
CheckMigrationVersionCoercion();
CheckMigrationTransactionBoundaries();
CheckMigrationRollback();
CheckBackfillRollback();
CheckRollbackFailurePropagation();
CheckConcurrencySerialization();
CheckPragmaFailurePropagation();
CheckLifecycle();

Console.WriteLine("Wave 39/047 SqliteM2DataDB parity checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void CheckNativeSqliteColumnSemantics()
{
    SQLitePCL.Batteries_V2.Init();
    var probes = new List<(string Expression, string NativeType, int NativeInt, double NativeDouble, string NativeText)>();
    int openResult = SQLitePCL.raw.sqlite3_open(":memory:", out SQLitePCL.sqlite3 native);
    Check(openResult == 0, $"native SQLite open succeeds: {openResult}");
    string[] expressions =
    [
        "2147483648", "-2147483649", "4294967361", "9223372036854775807", "-9223372036854775808",
        "2147483648.0", "-2147483649.0", "1e20", "-1e20", "4294967361.0",
        "'20200813.9 trailing'", "'4294967361.9x'", "'1e2'",
        "'9223372036854775808'", "'-9223372036854775809'", "'not-a-number'", "''", "NULL"
    ];
    try
    {
        foreach (string expression in expressions)
        {
            int prepareResult = SQLitePCL.raw.sqlite3_prepare_v2(
                native,
                "select " + expression + ", typeof(" + expression + ")",
                out SQLitePCL.sqlite3_stmt statement);
            Check(prepareResult == 0, $"native SQLite prepares {expression}: {prepareResult}");
            try
            {
                Check(SQLitePCL.raw.sqlite3_step(statement) == 100, $"native SQLite returns a row for {expression}");
                string nativeType = SQLitePCL.raw.sqlite3_column_text(statement, 1).utf8_to_string();
                string nativeText = nativeType == "text"
                    ? SQLitePCL.raw.sqlite3_column_text(statement, 0).utf8_to_string()
                    : string.Empty;
                probes.Add((
                    expression,
                    nativeType,
                    SQLitePCL.raw.sqlite3_column_int(statement, 0),
                    SQLitePCL.raw.sqlite3_column_double(statement, 0),
                    nativeText));
            }
            finally
            {
                SQLitePCL.raw.sqlite3_finalize(statement);
            }
        }
    }
    finally
    {
        SQLitePCL.raw.sqlite3_close(native);
    }

    var textExponent = probes.Single(probe => probe.Expression == "'1e2'");
    var realExponent = probes.Single(probe => probe.Expression == "1e20");
    var negativeRealExponent = probes.Single(probe => probe.Expression == "-1e20");
    Check(textExponent.NativeInt == 1 &&
          realExponent.NativeInt == -1 &&
          negativeRealExponent.NativeInt == 0,
        "native sqlite3_column_int parses TEXT as an integer prefix but narrows REAL after Int64 conversion");

    using var memory = new MemoryDatabase();
    using var db = new SqliteM2DataDB(memory.CreateHost());
    db.Init();
    using SqliteConnection raw = memory.Open();
    Exec(raw,
        "drop table Items;" +
        "create table Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,Name,Dura,DuraMax,HeroM2DressEffect," +
        "UpgradeCount,IsStartTime,LimitTime,HeroM2Light,Color,IsBind,BindOption,Effect,NewLooks,NewShape," +
        "FluteCount,PropertyText,PropertyTextColor,ItemFrom,ItemFromMap,ItemFromMon,ItemFromMaker,ItemFromDate," +
        "InsuranceCount,NewExpand3,NewExpand4);");
    for (int index = 0; index < probes.Count; index++)
    {
        var probe = probes[index];
        Exec(raw,
            $"insert into Items(ParentID,ItemType,ItemIndex,MakeIndex,LimitTime,ItemFromDate,Name) " +
            $"values({index},7,1,{probe.Expression},{probe.Expression},{probe.Expression},{probe.Expression});");
        SqliteM2Item item = db.LoadItem(index, 7, 1);
        Check(item.MakeIndex == probe.NativeInt && item.LimitTime == probe.NativeInt,
            $"managed sqlite3_column_int matches native SQLite for {probe.Expression}");
        Check(item.ItemFromDateTime.Equals(probe.NativeDouble),
            $"managed sqlite3_column_double matches native SQLite for {probe.Expression}");
        if (probe.NativeType is "text" or "null")
            Check(item.Name == probe.NativeText,
                $"managed sqlite3_column_text matches native SQLite for {probe.Expression}");
    }
}

static TException Throws<TException>(Action action, string message) where TException : Exception
{
    try
    {
        action();
    }
    catch (TException error)
    {
        return error;
    }
    catch (Exception error)
    {
        throw new InvalidOperationException(
            $"FAILED: {message}; expected {typeof(TException).Name}, got {error.GetType().Name}: {error.Message}", error);
    }

    throw new InvalidOperationException($"FAILED: {message}; expected {typeof(TException).Name}, no exception was thrown.");
}

static string ReadSource(string name) =>
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Sources", name)).Replace("\r\n", "\n");

static void CheckSourceAnchors()
{
    string m2 = ReadSource("SqliteM2DataDB.pas");
    string storage = ReadSource("SqliteStorageDB.pas");
    string grobal = ReadSource("Grobal2.pas");
    string schema = ReadSource("SqliteCreateTableSql.pas");
    string wrapper = ReadSource("SQLite3DataBase.pas");

    Check(m2.Contains("if not FileExists(FileName) then", StringComparison.Ordinal) &&
          m2.Contains("RS.SaveToFile(FileName);", StringComparison.Ordinal) &&
          m2.Contains("if FileExists(FileName) then", StringComparison.Ordinal) &&
          m2.Contains("DoUpdate;", StringComparison.Ordinal) &&
          m2.Contains("FDB.Execute(SQLITE_CREATE_M2DATA_TABLES);", StringComparison.Ordinal),
        "Delphi chooses the existing path after embedded seeding and only calls DoUpdate on that path");

    string[] versions =
    [
        "DB_Version = 20170506", "DB_Version = 20170603", "DB_Version = 20170610",
        "DB_Version = 20170701", "DB_Version = 20180512", "DB_Version = 20180613",
        "DB_Version = 20180615", "DB_Version <= 20190318", "DB_Version <= 20190606",
        "DB_Version <= 20190928", "DB_Version <= 20200813"
    ];
    Check(versions.All(version => m2.Contains(version, StringComparison.Ordinal)),
        "Delphi dispatch contains every exact version and inclusive range");
    Check(m2.Contains("UpdateDB_1;\n      UpdateDB_3;\n      UpdateDB_5;\n      UpdateDB_6;", StringComparison.Ordinal) &&
          m2.Contains("UpdateDB_2;\n      UpdateDB_3;\n      UpdateDB_4;\n      UpdateDB_5;\n      UpdateDB_6;", StringComparison.Ordinal) &&
          m2.Contains("UpdateDB_4;\n      UpdateDB_5;\n      UpdateDB_6;", StringComparison.Ordinal) &&
          m2.Contains("UpdateDB_5;\n      UpdateDB_6;", StringComparison.Ordinal),
        "Delphi migration steps preserve their exact per-branch order");

    int selectShop = m2.IndexOf("select ParentID, ItemIndex, DBIndex, Name from Items where itemtype = 1;", StringComparison.Ordinal);
    int selectAuction = m2.IndexOf("select ParentID, ItemIndex, DBIndex, Name from Items where itemtype = ' + IntToStr(AUCTION_ITEM_TYPE)", StringComparison.Ordinal);
    Check(selectShop >= 0 && selectAuction > selectShop &&
          m2.IndexOf("UserEngine.GetStdItemName(ItemInfo.DBIndex)", selectShop, StringComparison.Ordinal) <
          m2.IndexOf("ProcessItemName(ItemInfo.Name)", selectShop, StringComparison.Ordinal),
        "Delphi backfills shop rows before auction rows and resolves standard name before processing display name");

    Check(storage.Contains("select StorageID from StorageEx where HumanName = ?;", StringComparison.Ordinal) &&
          storage.Contains("insert into StorageEx(HumanName) values (?);", StringComparison.Ordinal) &&
          storage.Contains("Owner.LoadItemsFromDB(StorageID, 0, True, List)", StringComparison.Ordinal) &&
          storage.Contains("Owner.SaveItemToDB(UserItem, StorageID, STORAGEEX_ITEM_TYPE, I)", StringComparison.Ordinal),
        "Delphi storage resolves StorageID by name and uses it as Items.ParentID");

    Check(grobal.Contains("wIndex: Word", StringComparison.Ordinal) &&
          grobal.Contains("btUpgradeCount: Byte", StringComparison.Ordinal) &&
          grobal.Contains("wEffect: Word", StringComparison.Ordinal) &&
          grobal.Contains("Name: string[ITEM_NAME_LEN]", StringComparison.Ordinal) &&
          grobal.Contains("sName: string[31]", StringComparison.Ordinal) &&
          schema.Contains("SQLITE_M2DBVERSION = '20200916'", StringComparison.Ordinal) &&
          schema.Contains("\"StorageID\"  INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL DEFAULT 0", StringComparison.Ordinal),
        "packed TUserItem widths and canonical schema version/storage definition match the audit assumptions");

    Check(wrapper.Contains("FIsUTF8 := True;", StringComparison.Ordinal) &&
          wrapper.Contains("Result := SQLite3_Column_Int(FHandle, FAutoOrderIndex);", StringComparison.Ordinal) &&
          wrapper.Contains("Result := SQLite3_Column_Double(FHandle, FAutoOrderIndex);", StringComparison.Ordinal) &&
          wrapper.Contains("Result := Utf8ToAnsi(AnsiString(PAnsiChar(SQLite3_Column_Text(FHandle, FAutoOrderIndex))))", StringComparison.Ordinal) &&
          wrapper.Contains("procedure TSQLite3Database.BeginTransaction;", StringComparison.Ordinal) &&
          wrapper.Contains("procedure TSQLite3Database.Commit;", StringComparison.Ordinal) &&
          wrapper.Contains("procedure TSQLite3Database.Rollback;", StringComparison.Ordinal),
        "wrapper reads columns through sqlite3_column_* and terminates text via PAnsiChar, with explicit transaction primitives");
}

static void CheckCanonicalSchemaAndStorageIdentity()
{
    using var memory = new MemoryDatabase();
    var host = memory.CreateHost();
    using var db = new SqliteM2DataDB(host);
    db.Init();

    using SqliteConnection verify = memory.Open();
    foreach (string table in new[]
             {
                 "Items", "ItemValueAdd", "ItemElementAdd", "ItemAddDataByte", "ItemAddDataInt",
                 "ItemAddDataText", "ItemFlute", "ItemProgress", "ItemProperty", "StorageEx",
                 "UserShop", "UserShopItem", "AuctionData", "AuctionAttention", "db_constant"
             })
    {
        Check(Scalar(verify, $"select count(*) from sqlite_master where type='table' and name='{table}'") is long count && count == 1,
            $"canonical schema creates {table}");
    }

    string storageSql = TableSql(verify, "StorageEx");
    Check(ColumnSql(verify, "StorageEx", "StorageID") is { } storageIdSql &&
          storageIdSql.Contains("INTEGER", StringComparison.OrdinalIgnoreCase) &&
          storageIdSql.Contains("NOT NULL", StringComparison.OrdinalIgnoreCase) &&
          storageIdSql.Contains("PRIMARY KEY", StringComparison.OrdinalIgnoreCase) &&
          storageIdSql.Contains("DEFAULT 0", StringComparison.OrdinalIgnoreCase) &&
          storageSql.Contains("AUTOINCREMENT", StringComparison.OrdinalIgnoreCase) &&
          storageSql.Replace("  ", " ", StringComparison.Ordinal)
              .Contains("\"HumanName\" TEXT(14) NOT NULL COLLATE NOCASE", StringComparison.OrdinalIgnoreCase) &&
          storageSql.Contains("UNIQUE (\"HumanName\" ASC)", StringComparison.OrdinalIgnoreCase),
        "StorageEx keeps integer autoincrement key and case-insensitive non-null unique name");
    Check(TableSql(verify, "UserShop").Contains("DEFAULT (strftime('%s', 'now'))", StringComparison.OrdinalIgnoreCase) &&
          TableSql(verify, "UserShop").Contains("UNIQUE (\"HumanName\" ASC)", StringComparison.OrdinalIgnoreCase) &&
          TableSql(verify, "UserShopItem").Contains("PRIMARY KEY (\"ShopID\" ASC, \"ItemID\" ASC)", StringComparison.OrdinalIgnoreCase),
        "shop tables preserve timestamp default, owner uniqueness, and composite item primary key");

    Exec(verify, "insert into StorageEx(HumanName) values('Alice')");
    long firstId = Convert.ToInt64(Scalar(verify, "select StorageID from StorageEx where HumanName='aLiCe'"));
    Check(firstId == 1,
        "StorageEx omitted key autoincrements to 1 and HumanName lookup is NOCASE");
    Throws<SqliteException>(() => Exec(verify, "insert into StorageEx(HumanName) values('ALICE')"),
        "StorageEx duplicate name differs only by case");
    Throws<SqliteException>(() => Exec(verify, "insert into StorageEx(HumanName) values(NULL)"),
        "StorageEx rejects NULL HumanName");
    Exec(verify, "insert into StorageEx(HumanName) values('Bob')");
    Check(Scalar(verify, "select StorageID from StorageEx where HumanName='Bob'") is long secondId && secondId == 2,
        "second storage row receives key 2");
    Exec(verify, "delete from StorageEx where StorageID=2");
    Exec(verify, "insert into StorageEx(HumanName) values('Charlie')");
    long thirdId = Convert.ToInt64(Scalar(verify, "select StorageID from StorageEx where HumanName='Charlie'"));
    Check(thirdId == 3,
        "AUTOINCREMENT does not reuse a deleted StorageID");

    var stored = new SqliteM2Item { Name = "Storage Blade", DbIndex = 33 };
    db.SaveItem(checked((int)firstId), 0, 0, stored);
    Check(Scalar(verify, "select count(*) from Items where ParentID=1 and ItemType=0 and ItemIndex=0") is long itemCount && itemCount == 1 &&
          Scalar(verify, "select A.StorageID from StorageEx A where A.StorageID in " +
                      "(select ParentID from Items where ItemType=0 and ParentID=A.StorageID)") is long linkedId && linkedId == 1,
        "Items.ParentID stores the resolved StorageID used by Delphi storage enumeration");
    Check(db.LoadItems(checked((int)firstId), 0, sortByDbIndex: true).Single().Item.Name == "Storage Blade",
        "storage item loads by the integer StorageID");
    Check(db.LoadItems(999, 0).Count == 0, "empty storage query returns an empty list");

    Exec(verify, "insert into UserShop(HumanName,ShopName,IsBusiness) values('Alice','Alice Shop',1)");
    Check(Scalar(verify, "select CreateDate from UserShop where ShopID=1") is long created && created > 0 &&
          Scalar(verify, "select CareValue from UserShop where ShopID=1") is long care && care == 0,
        "UserShop applies default epoch timestamp and zero care value");
    Throws<SqliteException>(() => Exec(verify, "insert into UserShop(HumanName,ShopName) values('aLiCe','Other')"),
        "UserShop enforces case-insensitive unique owner name");
    Exec(verify, "insert into UserShop(HumanName,ShopName) values('Bob','Alice Shop')");
    Exec(verify, "insert into UserShopItem(ShopID,ItemID,ItemDBName,ItemName) values(1,7,'db','name')");
    Throws<SqliteException>(() => Exec(verify, "insert into UserShopItem(ShopID,ItemID,ItemDBName,ItemName) values(1,7,'x','y')"),
        "UserShopItem enforces composite (ShopID, ItemID) primary key");
}

static void CheckInitializationBranchAndBackfill(Encoding encoding)
{
    const string seededSchema =
        "create table Items(ParentID integer,ItemType integer,ItemIndex integer,DBIndex integer,Name text);" +
        "create table UserShopItem(ShopID integer,ItemID integer,ItemDBName text,ItemName text);" +
        "create table AuctionData(AuctionID integer,ItemDBName text,ItemName text);" +
        "insert into Items values(10,1,7,700,'shop sword');" +
        "insert into UserShopItem values(10,7,'old-db','old-name');" +
        "insert into Items values(20,5,8,800,'auction shield');" +
        "insert into AuctionData values(20,'old-db','old-name');";

    using (var memory = new MemoryDatabase())
    {
        var calls = new List<string>();
        var host = memory.CreateHost(
            schema: seededSchema,
            getStandardItemName: index => { calls.Add("db:" + index); return "std-" + index; },
            processItemName: value => { calls.Add("name:" + value); return "display:" + value; });
        using (var db = new SqliteM2DataDB(host)) db.Init();

        using SqliteConnection raw = memory.Open();
        Check(calls.Count == 0 &&
              Scalar(raw, "select ItemDBName || '|' || ItemName from UserShopItem where ShopID=10 and ItemID=7")?.ToString() == "old-db|old-name" &&
              Scalar(raw, "select ItemDBName || '|' || ItemName from AuctionData where AuctionID=20")?.ToString() == "old-db|old-name",
            "new database creation does not run existing-database name backfill");
    }

    using (var memory = new MemoryDatabase())
    {
        memory.MarkPathExisting();
        var logged = new List<string>();
        var host = memory.CreateHost(log: logged.Add);
        using var db = new SqliteM2DataDB(host);
        var error = Throws<SqliteException>(db.Init,
            "an existing zero-byte path takes the existing-database branch and queries db_constant");
        Check(error.Message.Contains("db_constant", StringComparison.OrdinalIgnoreCase) &&
              logged.Count == 0 &&
              Scalar(memory.Open(), "select count(*) from sqlite_master") is long objects && objects == 0,
            "existing empty file is not treated as a new database and no schema is created");
    }

    using (var memory = new MemoryDatabase())
    {
        var logged = new List<string>();
        var host = memory.CreateHost(embedded: [], log: logged.Add);
        using var db = new SqliteM2DataDB(host);
        var error = Throws<SqliteException>(db.Init,
            "a supplied zero-length embedded resource is saved and selects the existing-database branch");
        Check(error.Message.Contains("db_constant", StringComparison.OrdinalIgnoreCase) &&
              logged.Count == 0 &&
              Scalar(memory.Open(), "select count(*) from sqlite_master") is long objects && objects == 0,
            "zero-length embedded resource follows Delphi SaveToFile followed by FileExists");
    }

    using (var memory = new MemoryDatabase())
    {
        using (var create = new SqliteM2DataDB(memory.CreateHost())) create.Init();
        memory.MarkPathExisting();
        using (var raw = memory.Open())
        {
            Exec(raw,
                "insert into Items(ParentID,ItemType,ItemIndex,DBIndex,Name) values(10,1,7,700,'shop sword');" +
                "insert into UserShopItem(ShopID,ItemID,ItemDBName,ItemName) values(10,7,'old-db','old-name');" +
                "insert into Items(ParentID,ItemType,ItemIndex,DBIndex,Name) values(20,5,8,800,'auction shield');" +
                "insert into AuctionData(AuctionID,HumanName,ItemGroup,AuctionTime) values(20,'seller',0,100);");
        }

        var calls = new List<string>();
        var host = memory.CreateHost(
            encoding: encoding,
            getStandardItemName: index => { calls.Add("db:" + index); return "std-" + index; },
            processItemName: value => { calls.Add("name:" + value); return "display:" + value; });
        using (var db = new SqliteM2DataDB(host)) db.Init();

        using (SqliteConnection current = memory.Open())
        {
            Check(Scalar(current, "select ItemDBName || '|' || ItemName from UserShopItem where ShopID=10 and ItemID=7")?.ToString() == "std-700|display:shop sword" &&
                  Scalar(current, "select ItemDBName || '|' || ItemName from AuctionData where AuctionID=20")?.ToString() == "std-800|display:auction shield",
                "existing current database backfills shop and auction names after DoUpdate");
        }
        Check(calls.SequenceEqual(["db:700", "name:shop sword", "db:800", "name:auction shield"]),
            "existing database backfill preserves row order and DB-name lookup before processing");
    }

    using (var memory = new MemoryDatabase())
    {
        using (var create = new SqliteM2DataDB(memory.CreateHost())) create.Init();
        using (var verify = memory.Open())
        {
            Exec(verify,
                "insert into Items(ParentID,ItemType,ItemIndex,DBIndex,Name) values(30,1,2,300,'embedded shop');" +
                "insert into UserShopItem(ShopID,ItemID) values(30,2);");
        }
        memory.RemoveMarker();
        var host = memory.CreateHost(
            embedded: [1, 2, 3],
            getStandardItemName: _ => "std-embedded",
            processItemName: _ => "processed-embedded");
        using (var db = new SqliteM2DataDB(host)) db.Init();
        using (SqliteConnection embeddedVerify = memory.Open())
        {
            Check(Scalar(embeddedVerify, "select ItemDBName || '|' || ItemName from UserShopItem where ShopID=30 and ItemID=2")?.ToString() == "std-embedded|processed-embedded",
                "embedded resource seeding selects the existing-database path and runs backfill");
        }
    }

    using (var memory = new MemoryDatabase())
    {
        var logged = new List<string>();
        var host = memory.CreateHost(
            schema: "create table Items(id integer); create table SchemaMarker(id integer); this is invalid sql;",
            log: logged.Add);
        using var db = new SqliteM2DataDB(host);
        var error = Throws<SqliteException>(db.Init, "invalid new schema fails after logged rollback");
        Check(logged.Count == 1 && error.Message.Length > 0 &&
              Scalar(memory.Open(), "select count(*) from sqlite_master where type='table' and name in ('Items','SchemaMarker')") is long tableCount && tableCount == 0,
            "new schema DDL is atomic, reports the original error, and leaves no partial tables");
    }
}

static void CheckPackedPersistenceAndNulls(Encoding encoding)
{
    using var memory = new MemoryDatabase();
    using var db = new SqliteM2DataDB(memory.CreateHost(encoding: encoding));
    db.Init();

    var defaults = new SqliteM2Item();
    Check(defaults.AddDataText.Length == 2 && defaults.AddDataText.All(value => value is not null && value.Length == 0) &&
          defaults.Name.Length == 0 && defaults.PropertyText.Length == 0 &&
          defaults.ItemFromMap.Length == 0 && defaults.ItemFromMonster.Length == 0 && defaults.ItemFromMaker.Length == 0,
        "new DTO uses non-null empty strings including both AddDataText slots");
    Check(db.LoadItems(404, 4).Count == 0, "bulk load of absent parent returns an empty collection");
    SqliteM2Item missing = db.LoadItem(404, 4, 1);
    Check(missing.MakeIndex == 0 && missing.HeroDressEffect == 0 && missing.ItemFromDateTime == 0 &&
          missing.Name.Length == 0 && missing.AddDataText.Length == 2 &&
          missing.AddDataText.All(value => value is not null && value.Length == 0),
        "single load of a missing base row returns zeroed DTO with non-null strings");

    var item = new SqliteM2Item
    {
        MakeIndex = 10001,
        DbIndex = 65_537,
        Name = "A\u754C" + new string('N', 70),
        Dura = 70_000,
        DuraMax = -1,
        HeroDressEffect = 0xF0000001u,
        UpgradeCount = 261,
        StartTime = true,
        LimitTime = -5,
        HeroLight = 257,
        Color = -1,
        IsBind = true,
        BindOption = 258,
        Effect = -1,
        NewLooks = 65_536,
        NewShape = 65_537,
        FluteCount = 260,
        PropertyText = new string('P', 129),
        PropertyTextColor = 258,
        ItemFromType = 258,
        ItemFromMap = new string('M', 31),
        ItemFromMonster = new string('O', 41),
        ItemFromMaker = new string('K', 15),
        ItemFromDateTime = 45292.5,
        InsuranceCount = -1,
        NewExpand3 = 65_536,
        NewExpand4 = 65_537
    };
    item.ValueAdd[0] = -7;
    item.ValueAdd[13] = int.MaxValue;
    item.ElementAdd[0] = -1;
    item.ElementAdd[1] = 65_536;
    item.ElementAdd[29] = 5;
    item.AddDataByte[0] = -1;
    item.AddDataByte[1] = 256;
    item.AddDataByte[19] = 9;
    item.AddDataInt[0] = -3;
    item.AddDataInt[9] = int.MinValue;
    item.AddDataText[0] = new string('T', 21);
    item.AddDataText[1] = null!;
    item.Flutes[0].GemIndex = 65_537;
    item.Flutes[0].GemCount = -1;
    item.Flutes[1].GemIndex = 65_536;
    item.Flutes[1].GemCount = 1;
    item.Flutes[2].GemIndex = 555;
    item.Flutes[2].GemCount = 0;
    item.Progress[0].Open = true;
    item.Progress[0].NameColor = 257;
    item.Progress[0].Count = -1;
    item.Progress[0].ShowType = 258;
    item.Progress[0].Max = -1;
    item.Progress[0].Value = 65_536;
    item.Progress[0].Level = 65_537;
    item.Progress[0].Name = new string('G', 32);
    item.Progress[1].Open = false;
    item.Progress[1].Name = "omitted";
    item.Properties[0].Values[0] = -5;
    item.Properties[19].Color = 257;
    item.Properties[19].BindType = -1;
    item.Properties[19].ShowFlag = 256;
    item.Properties[19].Percent = 258;
    item.Properties[19].HintModule = 511;
    item.Properties[19].Values[0] = -1;
    item.Properties[19].Values[1] = 2;
    item.Properties[19].Values[2] = int.MaxValue;

    db.SaveItem(7, 3, 44, item);
    string shortName = "A\u754C" + new string('N', 57);

    using (SqliteConnection raw = memory.Open())
    {
        Check(Scalar(raw, "select DbIndex from Items where ParentID=7 and ItemType=3 and ItemIndex=44") is long dbIndex && dbIndex == 1 &&
              Scalar(raw, "select Dura from Items where ParentID=7 and ItemType=3 and ItemIndex=44") is long dura && dura == 4464 &&
              Scalar(raw, "select DuraMax from Items where ParentID=7 and ItemType=3 and ItemIndex=44") is long duraMax && duraMax == 65_535 &&
              Scalar(raw, "select HeroM2DressEffect from Items where ParentID=7 and ItemType=3 and ItemIndex=44") is long effect &&
              effect == unchecked((int)0xF0000001u),
            "base insert narrows Word fields and stores LongWord HeroM2DressEffect as signed Int32 like OrderBindInt");
        Check(Scalar(raw, "select Name from Items where ParentID=7 and ItemType=3 and ItemIndex=44")?.ToString() == shortName &&
              encoding.GetByteCount(shortName) == 60,
            "Name is truncated by ANSI byte capacity rather than UTF-16 character count");
        Check(Scalar(raw, "select count(*) from ItemElementAdd where ParentID=7 and ItemType=3 and ItemIndex=44") is long elementCount && elementCount == 2 &&
              Scalar(raw, "select Value from ItemElementAdd where ValueIndex=0") is long elementZero && elementZero == 65_535 &&
              Scalar(raw, "select Value from ItemElementAdd where ValueIndex=1") is null,
            "ElementAdd narrows Word before the nonzero gate and insert");
        Check(Scalar(raw, "select count(*) from ItemAddDataByte where ParentID=7 and ItemType=3 and ItemIndex=44") is long byteCount && byteCount == 2 &&
              Scalar(raw, "select Value from ItemAddDataByte where ValueIndex=0") is long byteZero && byteZero == 255 &&
              Scalar(raw, "select Value from ItemAddDataByte where ValueIndex=1") is null,
            "AddDataByte narrows Byte before the nonzero gate and insert");
        Check(Scalar(raw, "select count(*) from ItemAddDataText where ParentID=7 and ItemType=3 and ItemIndex=44") is long textCount && textCount == 1 &&
              Scalar(raw, "select Value from ItemAddDataText where ValueIndex=0")?.ToString() == new string('T', 20),
            "AddDataText stores string[20] and omits null/empty slots");
        Check(Scalar(raw, "select count(*) from ItemFlute where ParentID=7 and ItemType=3 and ItemIndex=44") is long fluteCount && fluteCount == 2 &&
              Scalar(raw, "select Value from ItemFlute where ValueIndex=0") is long fluteZero && fluteZero == 1 &&
              Scalar(raw, "select OverlapCount from ItemFlute where ValueIndex=0") is long fluteOverlap && fluteOverlap == 65_535 &&
              Scalar(raw, "select count(*) from ItemFlute where ValueIndex=1") is long skippedFlute && skippedFlute == 0,
            "flute Word narrowing occurs before the nonzero insert gate");
        Check(Scalar(raw, "select count(*) from ItemProgress where ParentID=7 and ItemType=3 and ItemIndex=44") is long progressCount && progressCount == 1 &&
              Scalar(raw, "select Name from ItemProgress where ValueIndex=0")?.ToString() == new string('G', 31),
            "only open progress rows persist and label uses string[31]");
        Check(Scalar(raw, "select count(*) from ItemProperty where ParentID=7 and ItemType=3 and ItemIndex=44") is long propertyCount && propertyCount == 1 &&
              Scalar(raw, "select HintModule from ItemProperty where ValueIndex=19") is long hint && hint == 255,
            "only positive property values persist and metadata narrows Byte");
    }

    SqliteM2Item loaded = db.LoadItem(7, 3, 44);
    Check(loaded.MakeIndex == 10001 && loaded.DbIndex == 1 && loaded.Name == shortName &&
          loaded.Dura == 4464 && loaded.DuraMax == 65_535 && loaded.HeroDressEffect == 0xF0000001u &&
          loaded.UpgradeCount == 5 && loaded.StartTime && loaded.LimitTime == -5 &&
          loaded.HeroLight == 1 && loaded.Color == 255 && loaded.IsBind && loaded.BindOption == 2 &&
          loaded.Effect == 65_535 && loaded.NewLooks == 0 && loaded.NewShape == 1 && loaded.FluteCount == 4,
        "single load maps all base columns with packed numeric widths");
    Check(loaded.PropertyText == new string('P', 128) && loaded.PropertyTextColor == 2 && loaded.ItemFromType == 2 &&
          loaded.ItemFromMap == new string('M', 30) && loaded.ItemFromMonster == new string('O', 40) &&
          loaded.ItemFromMaker == new string('K', 14) && loaded.ItemFromDateTime == 45292.5 &&
          loaded.InsuranceCount == 65_535 && loaded.NewExpand3 == 0 && loaded.NewExpand4 == 1,
        "single load truncates source strings and narrows source/expansion fields");
    Check(loaded.ValueAdd[0] == -7 && loaded.ValueAdd[13] == int.MaxValue &&
          loaded.ElementAdd[0] == 65_535 && loaded.ElementAdd[1] == 0 && loaded.ElementAdd[29] == 5 &&
          loaded.AddDataByte[0] == 255 && loaded.AddDataByte[1] == 0 && loaded.AddDataByte[19] == 9 &&
          loaded.AddDataInt[0] == -3 && loaded.AddDataInt[9] == int.MinValue,
        "indexed numeric arrays map with source distinctions between Int32, Word, and Byte");
    Check(loaded.AddDataText[0] == new string('T', 20) && loaded.AddDataText[1].Length == 0 &&
          loaded.Flutes[0] is { GemIndex: 1, GemCount: 65_535 } &&
          loaded.Flutes[1] is { GemIndex: 0, GemCount: 0 } &&
          loaded.Flutes[2] is { GemIndex: 555, GemCount: 1 },
        "indexed text, flute values, and legacy zero-count default load correctly");
    Check(loaded.Progress[0] is { Open: true, NameColor: 1, Count: 255, ShowType: 2, Max: 65_535, Value: 0, Level: 1 } &&
          loaded.Progress[0].Name == new string('G', 31) && !loaded.Progress[1].Open &&
          loaded.Properties[19] is { Color: 1, BindType: 255, ShowFlag: 0, Percent: 2, HintModule: 255 } &&
          loaded.Properties[19].Values.SequenceEqual([-1, 2, int.MaxValue]) &&
          loaded.Properties[0].Values.All(value => value == 0),
        "progress and property rows round-trip with narrowed metadata and full Int32 values");

    IReadOnlyList<SqliteM2ItemRow> bulk = db.LoadItems(7, 3, sortByDbIndex: true);
    Check(bulk.Count == 1 && bulk[0].ItemIndex == 44 && bulk[0].Item.Flutes[0].GemIndex == 0,
        "bulk load preserves Delphi's hard-coded ItemType=0 flute query quirk");

    using (SqliteConnection raw = memory.Open())
    {
        Exec(raw,
            "insert into Items(ParentID,ItemType,ItemIndex) values(99,7,5);" +
            "insert into Items(ParentID,ItemType,ItemIndex,Name) values(98,7,6,'" + new string('X', 80) + "');" +
            "insert into Items(ParentID,ItemType,ItemIndex,Name) values(95,7,1,'AB' || char(0) || 'CD');" +
            "insert into ItemAddDataText values(95,7,1,0,'XY' || char(0) || 'ZW');" +
            "insert into ItemElementAdd values(99,7,5,0,-1);" +
            "insert into ItemAddDataByte values(99,7,5,0,258);" +
            "insert into ItemAddDataText values(99,7,5,0,'" + new string('Y', 25) + "');" +
            "insert into ItemAddDataText values(99,7,5,1,NULL);" +
            "insert into ItemFlute values(99,7,5,0,65537,0);" +
            "insert into ItemFlute values(99,7,5,1,0,2);" +
            "insert into ItemProgress values(99,7,5,0,1,257,-1,258,-1,65536,65537,'" + new string('Z', 35) + "');" +
            "insert into ItemProperty values(99,7,5,19,257,-1,256,258,511,-1,2,2147483647);" +
            "insert into Items(ParentID,ItemType,ItemIndex,DBIndex) values(97,7,1,2147483648);" +
            "insert into Items(ParentID,ItemType,ItemIndex,DBIndex,Dura,ItemFromDate) " +
            "values(96,7,1,'not-a-number',123.9,'not-a-number');");
    }

    SqliteM2Item legacy = db.LoadItem(99, 7, 5);
    Check(legacy.Name.Length == 0 && !legacy.StartTime && !legacy.IsBind && legacy.ItemFromDateTime == 0 &&
          legacy.AddDataText.All(value => value is not null) && legacy.AddDataText[1].Length == 0,
        "NULL base columns convert to Delphi zero, false, 0.0, and empty strings");
    Check(legacy.ElementAdd[0] == 65_535 && legacy.AddDataByte[0] == 2 &&
          legacy.AddDataText[0] == new string('Y', 20) && legacy.AddDataText[1].Length == 0 &&
          legacy.Flutes[0] is { GemIndex: 1, GemCount: 1 } && legacy.Flutes[1] is { GemIndex: 0, GemCount: 2 } &&
          legacy.Progress[0] is { Open: true, NameColor: 1, Count: 255, ShowType: 2, Max: 65_535, Value: 0, Level: 1 } &&
          legacy.Progress[0].Name == new string('Z', 31) &&
          legacy.Properties[19] is { Color: 1, BindType: 255, ShowFlag: 0, Percent: 2, HintModule: 255 },
        "raw legacy child rows narrow on read, preserve NULL defaults, and normalize zero flute overlap");
    Check(db.LoadItem(98, 7, 6).Name == new string('X', 60),
        "reader truncates oversized persisted ShortString values");
    Check(db.LoadItem(97, 7, 1).DbIndex == 0,
        "sqlite3_column_int returns the low 32 bits before Word narrowing (2147483648 becomes 0)");
    SqliteM2Item nulText = db.LoadItem(95, 7, 1);
    Check(nulText.Name == "AB" && nulText.AddDataText[0] == "XY",
        "column text reads stop at the first embedded NUL like PAnsiChar(sqlite3_column_text)");

    SqliteM2Item coerced = db.LoadItem(96, 7, 1);
    Check(coerced.DbIndex == 0 && coerced.Dura == 123 && coerced.ItemFromDateTime == 0 &&
          coerced.UpgradeCount == 0 && coerced.Name.Length == 0,
        "SQLite column reads coerce invalid integer text to zero, truncate REAL, and map NULL/empty like sqlite3_column_*");

    using (SqliteConnection raw = memory.Open())
    {
        Exec(raw,
            "update ItemElementAdd set ParentID=100 where ParentID=99;" +
            "update ItemAddDataByte set ParentID=100 where ParentID=99;" +
            "update ItemAddDataText set ParentID=100 where ParentID=99;" +
            "update ItemFlute set ParentID=100 where ParentID=99;" +
            "update ItemProgress set ParentID=100 where ParentID=99;" +
            "update ItemProperty set ParentID=100 where ParentID=99;");
    }
    SqliteM2Item orphan = db.LoadItem(100, 7, 5);
    Check(orphan.MakeIndex == 0 && orphan.AddDataByte[0] == 2 && orphan.Flutes[0].GemIndex == 1,
        "LoadItem still reads orphan child rows when the base row is absent");

    using (SqliteConnection raw = memory.Open())
    {
        Exec(raw, "insert into ItemValueAdd values(50,2,9,5,777)");
    }
    var partial = new SqliteM2Item { Name = "partial" };
    partial.ValueAdd[0] = 11;
    partial.ValueAdd[5] = 22;
    partial.ElementAdd[0] = 33;
    Throws<SqliteException>(() => db.SaveItem(50, 2, 9, partial),
        "SaveItem propagates a child primary-key failure");
    using (SqliteConnection raw = memory.Open())
    {
        Check(Scalar(raw, "select count(*) from Items where ParentID=50 and ItemType=2 and ItemIndex=9") is long priorBase && priorBase == 1 &&
              Scalar(raw, "select count(*) from ItemValueAdd where ParentID=50 and ItemType=2 and ItemIndex=9") is long priorValues && priorValues == 2 &&
              Scalar(raw, "select Value from ItemValueAdd where ParentID=50 and ItemType=2 and ItemIndex=9 and ValueIndex=5") is long existing && existing == 777 &&
              Scalar(raw, "select count(*) from ItemElementAdd where ParentID=50 and ItemType=2 and ItemIndex=9") is long laterCount && laterCount == 0,
            "SaveItem has no enclosing transaction: earlier inserts remain after a later child failure");
    }
}

static void CheckMigrationBranches()
{
    foreach (MigrationCase migrationCase in MigrationCases())
    {
        using var memory = new MemoryDatabase();
        SeedLegacyDatabase(memory, migrationCase);
        memory.MarkPathExisting();
        var errors = new List<string>();
        var host = memory.CreateHost(
            auctionCurrencyType: 9,
            log: errors.Add);
        using (var db = new SqliteM2DataDB(host)) db.Init();
        Check(errors.Count == 0, $"migration {migrationCase.Version} logs no unexpected error: {string.Join("; ", errors)}");

        using SqliteConnection raw = memory.Open();
        Check(Scalar(raw, "select ConstValue from db_constant where ConstName='version'") is long version && version == 20200916,
            $"migration {migrationCase.Version} advances version to 20200916");
        Check(ColumnExists(raw, "ItemProperty", "Value2") == migrationCase.ExpectValueAddColumns &&
              ColumnExists(raw, "ItemProperty", "Value3") == migrationCase.ExpectValueAddColumns,
            $"migration {migrationCase.Version} matches UpdateDB_1 inclusion");
        Check(TableExists(raw, "_AuctionData_old_20190318") == migrationCase.ExpectRebuiltMarket &&
              TableExists(raw, "_UserShopItem_old_20190318") == migrationCase.ExpectRebuiltMarket,
            $"migration {migrationCase.Version} matches UpdateDB_2 inclusion");
        Check(ColumnExists(raw, "ItemFlute", "OverlapCount") == migrationCase.ExpectFluteOverlap,
            $"migration {migrationCase.Version} matches UpdateDB_3 inclusion");
        Check(ColumnExists(raw, "Items", "NewExpand3") == migrationCase.ExpectItemExpansion &&
              ColumnExists(raw, "Items", "NewExpand4") == migrationCase.ExpectItemExpansion,
            $"migration {migrationCase.Version} matches UpdateDB_4 inclusion");
        Check(ColumnExists(raw, "ItemProperty", "HintModule") == migrationCase.ExpectHintModule,
            $"migration {migrationCase.Version} matches UpdateDB_5 inclusion");
        foreach (string table in new[] { "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText" })
        {
            long count = Convert.ToInt64(Scalar(raw, $"select count(*) from {table}"));
            Check((count == 0) == migrationCase.ExpectAddDataRecreated,
                $"migration {migrationCase.Version} matches UpdateDB_6 inclusion for {table}");
        }
        Check(Scalar(raw, "select CurrencyType from AuctionData where AuctionID=20") is long currency &&
              currency == migrationCase.ExpectedCurrency,
            $"migration {migrationCase.Version} currency backfill result");
        if (migrationCase.ExpectShopTables)
        {
            Check(TableExists(raw, "StorageEx") && TableExists(raw, "UserShop") && TableExists(raw, "UserShopItem"),
                $"migration {migrationCase.Version} creates early shop tables");
        }
        if (migrationCase.ExpectAuctionNames)
        {
            Check(ColumnExists(raw, "AuctionData", "ItemDBName") && ColumnExists(raw, "AuctionData", "ItemName"),
                $"migration {migrationCase.Version} upgrades AuctionData names");
        }
        if (migrationCase.ExpectShopItemNames)
        {
            Check(ColumnExists(raw, "UserShopItem", "ItemDBName") && ColumnExists(raw, "UserShopItem", "ItemName"),
                $"migration {migrationCase.Version} upgrades UserShopItem names");
        }
        if (migrationCase.ExpectRebuiltMarket)
        {
            Check(Scalar(raw, "select count(*) from AuctionData where AuctionID=20") is long auctionRows && auctionRows == 1 &&
                  Scalar(raw, "select count(*) from UserShopItem where ShopID=10 and ItemID=7") is long shopRows && shopRows == 1,
                $"migration {migrationCase.Version} preserves market rows through UpdateDB_2");
        }
    }
}

static void CheckMigrationRollback()
{
    using var memory = new MemoryDatabase();
    var migrationCase = MigrationCases().Single(item => item.Version == 20200813);
    SeedLegacyDatabase(memory, migrationCase);
    using (var raw = memory.Open())
    {
        Exec(raw, "CREATE TRIGGER prevent_version BEFORE UPDATE OF ConstValue ON db_constant " +
                  "BEGIN SELECT RAISE(ABORT,'version refused'); END;");
    }
    memory.MarkPathExisting();
    var errors = new List<string>();
    using (var db = new SqliteM2DataDB(memory.CreateHost(log: errors.Add))) db.Init();

    using SqliteConnection verify = memory.Open();
    Check(Scalar(verify, "select ConstValue from db_constant where ConstName='version'") is long version && version == 20200813 &&
          Scalar(verify, "select count(*) from ItemAddDataByte") is long bytes && bytes == 1 &&
          Scalar(verify, "select count(*) from ItemAddDataInt") is long ints && ints == 1 &&
          Scalar(verify, "select count(*) from ItemAddDataText") is long texts && texts == 1,
        "migration exception rolls back UpdateDB_6 drops/creates and version update");
    Check(errors.Any(error => error.Contains("version refused", StringComparison.Ordinal)),
        "migration transaction failure is logged and initialization continues to backfill");

    using var creation = new MemoryDatabase();
    var creationErrors = new List<string>();
    using (var failed = new SqliteM2DataDB(creation.CreateHost(
        schema: "create table Items(ParentID integer,ItemType integer,ItemIndex integer); create table Marker(id integer); broken;",
        log: creationErrors.Add)))
    {
        Throws<SqliteException>(failed.Init, "invalid first-time schema surfaces after logged rollback");
    }
    Check(creationErrors.Count == 1 &&
          Scalar(creation.Open(), "select count(*) from sqlite_master where type='table'") is long remaining && remaining == 0,
        "failed first-time schema transaction rolls back all preceding DDL");
}

static void CheckMigrationVersionCoercion()
{
    using var memory = new MemoryDatabase();
    var migrationCase = MigrationCases().Single(item => item.Version == 20200813);
    SeedLegacyDatabase(memory, migrationCase);
    using (SqliteConnection raw = memory.Open())
    {
        Exec(raw, "update db_constant set ConstValue='20200813.9 trailing' where ConstName='version';");
        Check(Scalar(raw, "select typeof(ConstValue) from db_constant where ConstName='version'")?.ToString() == "text",
            "version coercion fixture stores non-numeric-suffix text without INTEGER affinity conversion");
    }
    memory.MarkPathExisting();

    var errors = new List<string>();
    using (var db = new SqliteM2DataDB(memory.CreateHost(log: errors.Add))) db.Init();

    using SqliteConnection verify = memory.Open();
    Check(Scalar(verify, "select ConstValue from db_constant where ConstName='version'") is long version && version == 20200916 &&
          Scalar(verify, "select count(*) from ItemAddDataByte") is long bytes && bytes == 0 &&
          Scalar(verify, "select count(*) from ItemAddDataInt") is long ints && ints == 0 &&
          Scalar(verify, "select count(*) from ItemAddDataText") is long texts && texts == 0,
        "sqlite3_column_int numeric-prefix coercion reads 20200813.9 trailing as 20200813 and runs UpdateDB_6");
    Check(errors.Count == 0, $"coerced migration version completes without errors: {string.Join("; ", errors)}");

    using (var nullVersionMemory = new MemoryDatabase())
    {
        var zeroCase = MigrationCases().Single(item => item.Version == 0);
        SeedLegacyDatabase(nullVersionMemory, zeroCase);
        using (SqliteConnection raw = nullVersionMemory.Open())
            Exec(raw, "update db_constant set ConstValue=NULL where ConstName='version';");
        nullVersionMemory.MarkPathExisting();
        using (var db = new SqliteM2DataDB(nullVersionMemory.CreateHost())) db.Init();
        using SqliteConnection nullVersionVerify = nullVersionMemory.Open();
        Check(TableExists(nullVersionVerify, "_AuctionData_old_20190318") &&
              Scalar(nullVersionVerify, "select count(*) from ItemAddDataByte") is long nullVersionBytes && nullVersionBytes == 0 &&
              Scalar(nullVersionVerify, "select ConstValue from db_constant where ConstName='version'") is long nullVersion && nullVersion == 20200916,
            "NULL version reads as 0 through sqlite3_column_int and runs the <= 20190318 branch");
    }

    using (var missingVersionMemory = new MemoryDatabase())
    {
        var zeroCase = MigrationCases().Single(item => item.Version == 0);
        SeedLegacyDatabase(missingVersionMemory, zeroCase);
        using (SqliteConnection raw = missingVersionMemory.Open())
            Exec(raw, "delete from db_constant where ConstName='version';");
        missingVersionMemory.MarkPathExisting();
        using (var db = new SqliteM2DataDB(missingVersionMemory.CreateHost())) db.Init();
        using SqliteConnection missingVersionVerify = missingVersionMemory.Open();
        Check(TableExists(missingVersionVerify, "_AuctionData_old_20190318") &&
              Scalar(missingVersionVerify, "select count(*) from ItemAddDataByte") is long missingVersionBytes && missingVersionBytes == 0 &&
              Scalar(missingVersionVerify, "select count(*) from db_constant where ConstName='version'") is long versionRows && versionRows == 0,
            "missing version row defaults to 0, runs the <= 20190318 branch, and leaves the absent row absent on UPDATE");
    }
}

static void CheckMigrationTransactionBoundaries()
{
    using var memory = new MemoryDatabase();
    using (SqliteConnection raw = memory.Open())
    {
        Exec(raw,
            "create table db_constant(ConstName text collate nocase primary key,ConstValue integer);" +
            "insert into db_constant values('version',20200814);" +
            "create table Items(ParentID integer,ItemType integer,ItemIndex integer,DBIndex integer,Name text);" +
            "create table UserShopItem(ShopID integer,ItemID integer,ItemDBName text,ItemName text);" +
            "create table AuctionData(AuctionID integer,ItemDBName text,ItemName text);" +
            "create table ItemAddDataByte(ParentID integer);insert into ItemAddDataByte values(77);");
    }
    memory.MarkPathExisting();

    var tracker = new CommandTracker();
    var host = new SqliteM2DataHost
    {
        DatabasePath = memory.Path,
        ConnectionFactory = _ => new TrackingConnection(memory.Open(), tracker),
        CreateSchemaSql = SqliteCreateTableSql.SQLITE_CREATE_M2DATA_TABLES,
        CurrentVersion = "20200916",
        AuctionItemType = 5
    };
    using (var db = new SqliteM2DataDB(host)) db.Init();

    using SqliteConnection verify = memory.Open();
    Check(tracker.TransactionBegins == 2,
        "schema version 20200814 has no Delphi migration branch; only the two backfill transactions begin");
    Check(Scalar(verify, "select ConstValue from db_constant where ConstName='version'") is long version && version == 20200814 &&
          Scalar(verify, "select count(*) from ItemAddDataByte where ParentID=77") is long marker && marker == 1,
        "unhandled migration version keeps the version and does not run UpdateDB_6");
}

static void CheckBackfillRollback()
{
    using (var memory = new MemoryDatabase())
    {
        SeedBackfillDatabase(memory);
        var tracker = new CommandTracker();
        var errors = new List<string>();
        int shopUpdates = 0;
        var host = new SqliteM2DataHost
        {
            DatabasePath = memory.Path,
            ConnectionFactory = _ => new TrackingConnection(memory.Open(), tracker, sql =>
            {
                if (!sql.Contains("update UserShopItem", StringComparison.OrdinalIgnoreCase)) return false;
                return Interlocked.Increment(ref shopUpdates) == 2;
            }),
            CreateSchemaSql = SqliteCreateTableSql.SQLITE_CREATE_M2DATA_TABLES,
            CurrentVersion = "20200916",
            AuctionItemType = 5,
            GetStandardItemName = index => "std-" + index,
            ProcessItemName = value => "processed:" + value,
            Log = errors.Add
        };

        using (var db = new SqliteM2DataDB(host)) db.Init();

        using SqliteConnection verify = memory.Open();
        Check(shopUpdates == 2 && tracker.TransactionBegins == 2,
            $"shop backfill reaches its second update inside one transaction, then auction backfill starts a second " +
            $"(shopUpdates={shopUpdates}, transactionBegins={tracker.TransactionBegins})");
        Check(Scalar(verify, "select ItemDBName || '|' || ItemName from UserShopItem where ShopID=10")?.ToString() == "old-db|old-name" &&
              Scalar(verify, "select ItemDBName || '|' || ItemName from UserShopItem where ShopID=11")?.ToString() == "old-db|old-name",
            "shop backfill failure rolls back the earlier row's update");
        Check(Scalar(verify, "select ItemDBName || '|' || ItemName from AuctionData where AuctionID=20")?.ToString() == "std-900|processed:auction shield",
            "auction backfill remains independent after shop backfill rolls back");
        Check(errors.Count == 1 && errors[0].Contains("synthetic command failure", StringComparison.Ordinal) &&
              errors[0].Contains("update UserShopItem", StringComparison.Ordinal),
            "shop backfill rollback logs the original failure");
    }

    using (var memory = new MemoryDatabase())
    {
        SeedBackfillDatabase(memory);
        var tracker = new CommandTracker();
        var errors = new List<string>();
        bool selectFailed = false;
        var host = new SqliteM2DataHost
        {
            DatabasePath = memory.Path,
            ConnectionFactory = _ => new TrackingConnection(memory.Open(), tracker, sql =>
            {
                if (!sql.Contains("from Items where ItemType=1", StringComparison.OrdinalIgnoreCase)) return false;
                selectFailed = true;
                return true;
            }),
            CreateSchemaSql = SqliteCreateTableSql.SQLITE_CREATE_M2DATA_TABLES,
            CurrentVersion = "20200916",
            AuctionItemType = 5,
            Log = errors.Add
        };
        using var db = new SqliteM2DataDB(host);
        var error = Throws<InvalidOperationException>(db.Init,
            "a shop backfill SELECT failure is outside Delphi's transaction try/except and propagates");
        Check(selectFailed && error.Message.Contains("synthetic command failure", StringComparison.Ordinal) &&
              tracker.TransactionBegins == 0 && errors.Count == 0,
            "backfill SELECT errors propagate before opening a transaction or logging a rollback");
        Check(Scalar(memory.Open(), "select ItemDBName || '|' || ItemName from UserShopItem where ShopID=10")?.ToString() == "old-db|old-name",
            "failed backfill SELECT leaves shop rows unchanged");
    }
}

static void CheckRollbackFailurePropagation()
{
    using (var memory = new MemoryDatabase())
    {
        var tracker = new CommandTracker();
        var errors = new List<string>();
        var host = new SqliteM2DataHost
        {
            DatabasePath = memory.Path,
            ConnectionFactory = _ => new TrackingConnection(memory.Open(), tracker, failRollback: true),
            CreateSchemaSql = "create table Marker(id integer); broken;",
            CurrentVersion = "20200916",
            AuctionItemType = 5,
            Log = errors.Add
        };
        using var db = new SqliteM2DataDB(host);
        var error = Throws<InvalidOperationException>(db.Init,
            "new-schema creation exposes a rollback failure instead of swallowing it");
        Check(error.Message.Contains("synthetic rollback failure", StringComparison.Ordinal) && errors.Count == 0,
            "new-schema rollback failure propagates before logging the original schema error");
        using SqliteConnection verify = memory.Open();
        Check(Scalar(verify, "select count(*) from sqlite_master where type='table'") is long tables && tables == 0,
            "transaction disposal rolls back new-schema DDL after the injected rollback failure");
    }

    using (var memory = new MemoryDatabase())
    {
        var migrationCase = MigrationCases().Single(item => item.Version == 20200813);
        SeedLegacyDatabase(memory, migrationCase);
        using (SqliteConnection raw = memory.Open())
        {
            Exec(raw, "CREATE TRIGGER prevent_version BEFORE UPDATE OF ConstValue ON db_constant " +
                      "BEGIN SELECT RAISE(ABORT,'version refused'); END;");
        }
        memory.MarkPathExisting();
        var tracker = new CommandTracker();
        var errors = new List<string>();
        var host = new SqliteM2DataHost
        {
            DatabasePath = memory.Path,
            ConnectionFactory = _ => new TrackingConnection(memory.Open(), tracker, failRollback: true),
            CreateSchemaSql = SqliteCreateTableSql.SQLITE_CREATE_M2DATA_TABLES,
            CurrentVersion = "20200916",
            AuctionItemType = 5,
            Log = errors.Add
        };
        using var db = new SqliteM2DataDB(host);
        var error = Throws<InvalidOperationException>(db.Init,
            "migration exposes a rollback failure and does not continue into backfill");
        using SqliteConnection verify = memory.Open();
        Check(error.Message.Contains("synthetic rollback failure", StringComparison.Ordinal) &&
              errors.Count == 0 && tracker.TransactionBegins == 1,
            "migration rollback failure propagates before logging or opening backfill transactions");
        Check(Scalar(verify, "select ConstValue from db_constant where ConstName='version'") is long version && version == 20200813 &&
              Scalar(verify, "select count(*) from ItemAddDataByte") is long rows && rows == 1,
            "migration transaction disposal restores UpdateDB_6 after the injected rollback failure");
    }

    using (var memory = new MemoryDatabase())
    {
        SeedBackfillDatabase(memory);
        var tracker = new CommandTracker();
        var errors = new List<string>();
        int shopUpdates = 0;
        var host = new SqliteM2DataHost
        {
            DatabasePath = memory.Path,
            ConnectionFactory = _ => new TrackingConnection(
                memory.Open(),
                tracker,
                sql => sql.Contains("update UserShopItem", StringComparison.OrdinalIgnoreCase) &&
                       Interlocked.Increment(ref shopUpdates) == 2,
                failRollback: true),
            CreateSchemaSql = SqliteCreateTableSql.SQLITE_CREATE_M2DATA_TABLES,
            CurrentVersion = "20200916",
            AuctionItemType = 5,
            GetStandardItemName = index => "std-" + index,
            ProcessItemName = value => "processed:" + value,
            Log = errors.Add
        };
        using var db = new SqliteM2DataDB(host);
        var error = Throws<InvalidOperationException>(db.Init,
            "shop backfill exposes a rollback failure and does not continue to the auction pass");
        using SqliteConnection verify = memory.Open();
        Check(error.Message.Contains("synthetic rollback failure", StringComparison.Ordinal) &&
              errors.Count == 0 && tracker.TransactionBegins == 1,
            "shop backfill rollback failure propagates before logging or opening the auction transaction");
        Check(Scalar(verify, "select ItemName from UserShopItem where ShopID=10")?.ToString() == "old-name" &&
              Scalar(verify, "select ItemName from AuctionData where AuctionID=20")?.ToString() == "old-name",
            "shop rollback failure rolls back the earlier update and leaves auction data untouched");
    }

    using (var memory = new MemoryDatabase())
    {
        SeedBackfillDatabase(memory);
        var tracker = new CommandTracker();
        var errors = new List<string>();
        var host = new SqliteM2DataHost
        {
            DatabasePath = memory.Path,
            ConnectionFactory = _ => new TrackingConnection(
                memory.Open(),
                tracker,
                sql => sql.Contains("update AuctionData", StringComparison.OrdinalIgnoreCase),
                failRollback: true),
            CreateSchemaSql = SqliteCreateTableSql.SQLITE_CREATE_M2DATA_TABLES,
            CurrentVersion = "20200916",
            AuctionItemType = 5,
            GetStandardItemName = index => "std-" + index,
            ProcessItemName = value => "processed:" + value,
            Log = errors.Add
        };
        using var db = new SqliteM2DataDB(host);
        var error = Throws<InvalidOperationException>(db.Init,
            "auction backfill exposes a rollback failure");
        using SqliteConnection verify = memory.Open();
        Check(error.Message.Contains("synthetic rollback failure", StringComparison.Ordinal) &&
              errors.Count == 0 && tracker.TransactionBegins == 2,
            "auction backfill rollback failure propagates before logging");
        Check(Scalar(verify, "select ItemName from UserShopItem where ShopID=10")?.ToString() == "processed:shop one" &&
              Scalar(verify, "select ItemName from AuctionData where AuctionID=20")?.ToString() == "old-name",
            "auction rollback failure preserves the earlier committed shop transaction and old auction row");
    }
}

static void CheckConcurrencySerialization()
{
    using var memory = new MemoryDatabase();
    var tracker = new CommandTracker();
    var host = new SqliteM2DataHost
    {
        DatabasePath = memory.Path,
        ConnectionFactory = _ => new TrackingConnection(memory.Open(), tracker),
        CreateSchemaSql = SqliteCreateTableSql.SQLITE_CREATE_M2DATA_TABLES,
        CurrentVersion = "20200916",
        AuctionItemType = 5
    };
    using var db = new SqliteM2DataDB(host);
    db.Init();
    tracker.Configure(enabled: true, delayMilliseconds: 20);

    using var barrier = new Barrier(4);
    Task[] tasks = Enumerable.Range(0, 4).Select(index => Task.Run(() =>
    {
        barrier.SignalAndWait();
        _ = db.LoadItem(7, 3, index);
    })).ToArray();
    Check(Task.WaitAll(tasks, TimeSpan.FromSeconds(20)),
        "concurrent public database operations finish within timeout");
    Check(tracker.MaximumActive == 1 && tracker.Active == 0,
        "commands on the shared DbConnection are serialized across public operations");
}

static void CheckPragmaFailurePropagation()
{
    using var memory = new MemoryDatabase();
    using (var seed = new SqliteM2DataDB(memory.CreateHost())) seed.Init();
    using (SqliteConnection raw = memory.Open())
    {
        Exec(raw,
            "insert into Items(ParentID,ItemType,ItemIndex,DBIndex,Name) values(10,1,7,700,'untouched');" +
            "insert into UserShopItem(ShopID,ItemID,ItemDBName,ItemName) values(10,7,'old-db','old-name');");
    }
    memory.MarkPathExisting();

    var tracker = new CommandTracker();
    var errors = new List<string>();
    bool pragmaAttempted = false;
    var host = new SqliteM2DataHost
    {
        DatabasePath = memory.Path,
        ConnectionFactory = _ => new TrackingConnection(memory.Open(), tracker, sql =>
        {
            if (!sql.Contains("PRAGMA cache_size", StringComparison.OrdinalIgnoreCase)) return false;
            pragmaAttempted = true;
            return true;
        }),
        CreateSchemaSql = SqliteCreateTableSql.SQLITE_CREATE_M2DATA_TABLES,
        CurrentVersion = "20200916",
        AuctionItemType = 5,
        GetStandardItemName = _ => "unexpected",
        ProcessItemName = _ => "unexpected",
        Log = errors.Add
    };
    using var db = new SqliteM2DataDB(host);
    var error = Throws<InvalidOperationException>(db.Init,
        "existing-database PRAGMA execution propagates like Delphi FDB.Execute");
    Check(pragmaAttempted && error.Message.Contains("PRAGMA cache_size", StringComparison.OrdinalIgnoreCase) &&
          tracker.TransactionBegins == 0 && errors.Count == 0,
        "PRAGMA failure aborts before migration and backfill transaction boundaries");

    using SqliteConnection verify = memory.Open();
    Check(Scalar(verify, "select ItemDBName || '|' || ItemName from UserShopItem where ShopID=10")?.ToString() == "old-db|old-name" &&
          Scalar(verify, "select ConstValue from db_constant where ConstName='version'") is long version && version == 20200916,
        "PRAGMA failure leaves existing rows and schema version untouched");
}

static void CheckLifecycle()
{
    using var memory = new MemoryDatabase();
    var db = new SqliteM2DataDB(memory.CreateHost());
    db.Init();
    Throws<InvalidOperationException>(db.Init, "duplicate Init is rejected without replacing the connection");
    DbConnection first = db.DataBase ?? throw new InvalidOperationException("FAILED: Init did not publish connection");
    db.Final();
    Check(db.DataBase is null && first.State == ConnectionState.Closed,
        "Final disposes and clears the active connection");
    db.Init();
    Check(db.DataBase is not null && !ReferenceEquals(first, db.DataBase),
        "database can be initialized again after Final");
    db.Dispose();
    db.Dispose();
    db.Final();
    Check(db.DataBase is null, "Dispose is idempotent and leaves no connection");
    Throws<ObjectDisposedException>(() => db.LoadItem(1, 0, 0), "disposed database rejects reads");
    Throws<ObjectDisposedException>(() => db.SaveItem(1, 0, 0, new SqliteM2Item()), "disposed database rejects writes");
    Throws<ObjectDisposedException>(db.Init, "disposed database rejects initialization");
}

static IEnumerable<MigrationCase> MigrationCases()
{
    yield return new(
        20170506, AuctionNames: false, AuctionIndexes: false, ShopTables: false, ShopNames: false,
        ShopItemDbNameOnly: false, ShopIndexes: false, ExpectShopTables: true, ExpectAuctionNames: true,
        ExpectShopItemNames: true, ExpectRebuiltMarket: false, ExpectValueAddColumns: true,
        ExpectFluteOverlap: true, ExpectItemExpansion: false, ExpectHintModule: true,
        ExpectAddDataRecreated: true, ExpectedCurrency: 9);
    yield return new(
        20170603, AuctionNames: false, AuctionIndexes: false, ShopTables: false, ShopNames: false,
        ShopItemDbNameOnly: false, ShopIndexes: false, ExpectShopTables: true, ExpectAuctionNames: true,
        ExpectShopItemNames: true, ExpectRebuiltMarket: false, ExpectValueAddColumns: true,
        ExpectFluteOverlap: true, ExpectItemExpansion: true, ExpectHintModule: true,
        ExpectAddDataRecreated: true, ExpectedCurrency: 9);
    yield return new(
        20170610, AuctionNames: false, AuctionIndexes: false, ShopTables: true, ShopNames: false,
        ShopItemDbNameOnly: false, ShopIndexes: false, ExpectShopTables: false, ExpectAuctionNames: true,
        ExpectShopItemNames: true, ExpectRebuiltMarket: false, ExpectValueAddColumns: true,
        ExpectFluteOverlap: true, ExpectItemExpansion: true, ExpectHintModule: true,
        ExpectAddDataRecreated: true, ExpectedCurrency: 9);
    yield return new(
        20170701, AuctionNames: false, AuctionIndexes: false, ShopTables: true, ShopNames: false,
        ShopItemDbNameOnly: true, ShopIndexes: false, ExpectShopTables: false, ExpectAuctionNames: true,
        ExpectShopItemNames: true, ExpectRebuiltMarket: true, ExpectValueAddColumns: true,
        ExpectFluteOverlap: true, ExpectItemExpansion: true, ExpectHintModule: true,
        ExpectAddDataRecreated: true, ExpectedCurrency: 9);
    yield return new(
        20180512, AuctionNames: false, AuctionIndexes: false, ShopTables: true, ShopNames: true,
        ShopItemDbNameOnly: false, ShopIndexes: false, ExpectShopTables: false, ExpectAuctionNames: true,
        ExpectShopItemNames: true, ExpectRebuiltMarket: true, ExpectValueAddColumns: true,
        ExpectFluteOverlap: true, ExpectItemExpansion: true, ExpectHintModule: true,
        ExpectAddDataRecreated: true, ExpectedCurrency: 9);
    yield return new(
        20180613, AuctionNames: false, AuctionIndexes: false, ShopTables: true, ShopNames: true,
        ShopItemDbNameOnly: false, ShopIndexes: true, ExpectShopTables: false, ExpectAuctionNames: true,
        ExpectShopItemNames: true, ExpectRebuiltMarket: true, ExpectValueAddColumns: true,
        ExpectFluteOverlap: true, ExpectItemExpansion: true, ExpectHintModule: true,
        ExpectAddDataRecreated: true, ExpectedCurrency: 0);
    yield return new(
        20180615, AuctionNames: true, AuctionIndexes: true, ShopTables: true, ShopNames: true,
        ShopItemDbNameOnly: false, ShopIndexes: true, ExpectShopTables: false, ExpectAuctionNames: true,
        ExpectShopItemNames: true, ExpectRebuiltMarket: true, ExpectValueAddColumns: true,
        ExpectFluteOverlap: true, ExpectItemExpansion: true, ExpectHintModule: true,
        ExpectAddDataRecreated: true, ExpectedCurrency: 0);
    yield return new(
        0, AuctionNames: true, AuctionIndexes: true, ShopTables: true, ShopNames: true,
        ShopItemDbNameOnly: false, ShopIndexes: true, ExpectShopTables: false, ExpectAuctionNames: true,
        ExpectShopItemNames: true, ExpectRebuiltMarket: true, ExpectValueAddColumns: false,
        ExpectFluteOverlap: true, ExpectItemExpansion: true, ExpectHintModule: true,
        ExpectAddDataRecreated: true, ExpectedCurrency: 0);
    yield return new(
        20190606, AuctionNames: true, AuctionIndexes: true, ShopTables: true, ShopNames: true,
        ShopItemDbNameOnly: false, ShopIndexes: true, ExpectShopTables: false, ExpectAuctionNames: true,
        ExpectShopItemNames: true, ExpectRebuiltMarket: false, ExpectValueAddColumns: false,
        ExpectFluteOverlap: false, ExpectItemExpansion: true, ExpectHintModule: true,
        ExpectAddDataRecreated: true, ExpectedCurrency: 0);
    yield return new(
        20190928, AuctionNames: true, AuctionIndexes: true, ShopTables: true, ShopNames: true,
        ShopItemDbNameOnly: false, ShopIndexes: true, ExpectShopTables: false, ExpectAuctionNames: true,
        ExpectShopItemNames: true, ExpectRebuiltMarket: false, ExpectValueAddColumns: false,
        ExpectFluteOverlap: false, ExpectItemExpansion: false, ExpectHintModule: true,
        ExpectAddDataRecreated: true, ExpectedCurrency: 0);
    yield return new(
        20200813, AuctionNames: true, AuctionIndexes: true, ShopTables: true, ShopNames: true,
        ShopItemDbNameOnly: false, ShopIndexes: true, ExpectShopTables: false, ExpectAuctionNames: true,
        ExpectShopItemNames: true, ExpectRebuiltMarket: false, ExpectValueAddColumns: false,
        ExpectFluteOverlap: false, ExpectItemExpansion: false, ExpectHintModule: false,
        ExpectAddDataRecreated: true, ExpectedCurrency: 0);
}

static void SeedLegacyDatabase(MemoryDatabase memory, MigrationCase migrationCase)
{
    using SqliteConnection raw = memory.Open();
    Exec(raw,
        "CREATE TABLE db_constant(ConstName TEXT COLLATE NOCASE PRIMARY KEY,ConstValue INTEGER);" +
        $"INSERT INTO db_constant VALUES('version',{migrationCase.Version});" +
        "CREATE TABLE Items(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,DBIndex INTEGER,Name TEXT);" +
        "CREATE TABLE ItemProperty(ParentID INTEGER);" +
        "CREATE TABLE ItemFlute(ParentID INTEGER);" +
        "CREATE TABLE ItemAddDataByte(ParentID INTEGER);INSERT INTO ItemAddDataByte VALUES(1);" +
        "CREATE TABLE ItemAddDataInt(ParentID INTEGER);INSERT INTO ItemAddDataInt VALUES(1);" +
        "CREATE TABLE ItemAddDataText(ParentID INTEGER);INSERT INTO ItemAddDataText VALUES(1);");

    bool hasInitialAuctionExtras = migrationCase.Version != 20170506;
    string auctionColumns =
        "AuctionID INTEGER,HumanName TEXT,ItemGroup INTEGER," +
        (hasInitialAuctionExtras ? "ItemColor INTEGER," : string.Empty) +
        "AddDateTime INTEGER,AuctionTime INTEGER,StartingPrice INTEGER,SellingPrice INTEGER,CurrencyType INTEGER," +
        "LastBidder TEXT,LastBidPrice INTEGER,LastBidTime INTEGER,TradingStatus INTEGER,IsItemGive INTEGER" +
        (hasInitialAuctionExtras ? ",IsTopmost INTEGER" : string.Empty);
    string insertColumns =
        "AuctionID,HumanName,ItemGroup," +
        (hasInitialAuctionExtras ? "ItemColor," : string.Empty) +
        "AddDateTime,AuctionTime,StartingPrice,SellingPrice,CurrencyType,LastBidder,LastBidPrice," +
        "LastBidTime,TradingStatus,IsItemGive" +
        (hasInitialAuctionExtras ? ",IsTopmost" : string.Empty);
    string insertValues =
        "20,'seller',0," +
        (hasInitialAuctionExtras ? "1," : string.Empty) +
        "100,200,10,20,0,'bidder',5,90,0,0" +
        (hasInitialAuctionExtras ? ",0" : string.Empty);
    if (migrationCase.AuctionNames)
    {
        auctionColumns += ",ItemDBName TEXT,ItemName TEXT";
        insertColumns += ",ItemDBName,ItemName";
        insertValues += ",'old-db','old-name'";
    }
    Exec(raw, $"CREATE TABLE AuctionData({auctionColumns})");
    Exec(raw, $"INSERT INTO AuctionData({insertColumns}) VALUES({insertValues})");
    if (migrationCase.AuctionIndexes)
    {
        Exec(raw,
            "CREATE INDEX idx_AuctionDataItemDBName ON AuctionData(ItemDBName ASC);" +
            "CREATE INDEX idx_AuctionDataItemGroup ON AuctionData(ItemGroup ASC);" +
            "CREATE INDEX idx_AuctionDataItemName ON AuctionData(ItemName ASC);");
    }

    if (migrationCase.ShopTables)
    {
        Exec(raw,
            "CREATE TABLE StorageEx(StorageID INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL DEFAULT 0,HumanName TEXT(14) NOT NULL COLLATE NOCASE);" +
            "CREATE TABLE UserShop(ShopID INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL,HumanName TEXT(14) COLLATE NOCASE,ShopName TEXT(14) COLLATE NOCASE,IsBusiness INTEGER,CreateDate INTEGER,CareValue INTEGER DEFAULT 0);");
        string shopItemColumns = "ShopID INTEGER NOT NULL,ItemID INTEGER NOT NULL,ItemType INTEGER,CreateDate INTEGER," +
                                 "IsAllowSell INTEGER,MoneyType INTEGER,ItemPrice INTEGER,IsGetMoney INTEGER,BuyerName TEXT(14)";
        if (migrationCase.ShopNames || migrationCase.ShopItemDbNameOnly) shopItemColumns += ",ItemName TEXT";
        if (migrationCase.ShopNames) shopItemColumns += ",ItemDBName TEXT";
        Exec(raw, $"CREATE TABLE UserShopItem({shopItemColumns})");
        string shopInsertColumns = "ShopID,ItemID";
        string shopInsertValues = "10,7";
        if (migrationCase.ShopNames || migrationCase.ShopItemDbNameOnly)
        {
            shopInsertColumns += ",ItemName";
            shopInsertValues += ",'shop item'";
        }
        if (migrationCase.ShopNames)
        {
            shopInsertColumns += ",ItemDBName";
            shopInsertValues += ",'old-db'";
        }
        Exec(raw, $"INSERT INTO UserShopItem({shopInsertColumns}) VALUES({shopInsertValues})");
        if (migrationCase.ShopIndexes)
        {
            Exec(raw,
                "CREATE INDEX idx_ItemPrices ON UserShopItem(ItemPrice ASC);" +
                "CREATE INDEX idx_ItemName ON UserShopItem(ItemName ASC);" +
                "CREATE INDEX idx_ItemDBName ON UserShopItem(ItemDBName ASC);");
        }
    }
}

static void SeedBackfillDatabase(MemoryDatabase memory)
{
    using SqliteConnection raw = memory.Open();
    Exec(raw,
        "create table db_constant(ConstName text collate nocase primary key,ConstValue integer);" +
        "insert into db_constant values('version',20200916);" +
        "create table Items(ParentID integer,ItemType integer,ItemIndex integer,DBIndex integer,Name text);" +
        "create table UserShopItem(ShopID integer,ItemID integer,ItemDBName text,ItemName text," +
        "primary key(ShopID,ItemID));" +
        "create table AuctionData(AuctionID integer primary key,ItemDBName text,ItemName text);" +
        "insert into Items values(10,1,7,700,'shop one');" +
        "insert into Items values(11,1,8,800,'shop two');" +
        "insert into Items values(20,5,9,900,'auction shield' || char(0) || 'ignored');" +
        "insert into UserShopItem values(10,7,'old-db','old-name');" +
        "insert into UserShopItem values(11,8,'old-db','old-name');" +
        "insert into AuctionData values(20,'old-db','old-name');");
    memory.MarkPathExisting();
}

static void Exec(SqliteConnection connection, string sql)
{
    using SqliteCommand command = connection.CreateCommand();
    command.CommandText = sql;
    command.ExecuteNonQuery();
}

static object? Scalar(SqliteConnection connection, string sql)
{
    using SqliteCommand command = connection.CreateCommand();
    command.CommandText = sql;
    return command.ExecuteScalar();
}

static bool TableExists(SqliteConnection connection, string table) =>
    Scalar(connection, $"select count(*) from sqlite_master where type='table' and name='{table}'") is long count && count == 1;

static string TableSql(SqliteConnection connection, string table) =>
    Scalar(connection, $"select sql from sqlite_master where type='table' and name='{table}'")?.ToString() ?? string.Empty;

static bool ColumnExists(SqliteConnection connection, string table, string column)
{
    using SqliteCommand command = connection.CreateCommand();
    command.CommandText = $"pragma table_info(\"{table}\")";
    using SqliteDataReader reader = command.ExecuteReader();
    while (reader.Read())
        if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase)) return true;
    return false;
}

static string? ColumnSql(SqliteConnection connection, string table, string column)
{
    using SqliteCommand command = connection.CreateCommand();
    command.CommandText = $"pragma table_xinfo(\"{table}\")";
    using SqliteDataReader reader = command.ExecuteReader();
    while (reader.Read())
    {
        if (!string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase)) continue;
        string type = reader.GetString(2);
        bool notNull = reader.GetInt64(3) != 0;
        string? defaultValue = reader.IsDBNull(4) ? null : reader.GetString(4);
        long primaryKey = reader.GetInt64(5);
        return $"{type} {(notNull ? "NOT NULL" : string.Empty)} {(primaryKey > 0 ? "PRIMARY KEY" : string.Empty)} " +
               $"{(defaultValue is null ? string.Empty : "DEFAULT " + defaultValue)}";
    }
    return null;
}

sealed record MigrationCase(
    int Version, bool AuctionNames, bool AuctionIndexes, bool ShopTables, bool ShopNames,
    bool ShopItemDbNameOnly, bool ShopIndexes, bool ExpectShopTables, bool ExpectAuctionNames,
    bool ExpectShopItemNames, bool ExpectRebuiltMarket, bool ExpectValueAddColumns,
    bool ExpectFluteOverlap, bool ExpectItemExpansion, bool ExpectHintModule,
    bool ExpectAddDataRecreated, int ExpectedCurrency);

sealed class MemoryDatabase : IDisposable
{
    private readonly string markerPath;
    private SqliteConnection? anchor;

    public MemoryDatabase()
    {
        string name = "wave39-047-" + Guid.NewGuid().ToString("N");
        ConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = name,
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared
        }.ToString();
        markerPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), name + ".path-marker");
        Path = markerPath;
        anchor = new SqliteConnection(ConnectionString);
        anchor.Open();
    }

    public string ConnectionString { get; }
    public string Path { get; }

    public SqliteConnection Open()
    {
        var result = new SqliteConnection(ConnectionString);
        result.Open();
        return result;
    }

    public void MarkPathExisting()
    {
        if (!File.Exists(markerPath)) using (File.Create(markerPath)) { }
    }

    public void RemoveMarker()
    {
        if (File.Exists(markerPath)) File.Delete(markerPath);
    }

    public SqliteM2DataHost CreateHost(
        string? schema = null,
        byte[]? embedded = null,
        Encoding? encoding = null,
        int auctionCurrencyType = 0,
        Func<int, string>? getStandardItemName = null,
        Func<string, string>? processItemName = null,
        Action<string>? log = null) => new()
    {
        DatabasePath = Path,
        ConnectionFactory = _ => new SqliteConnection(ConnectionString),
        CreateSchemaSql = schema ?? SqliteCreateTableSql.SQLITE_CREATE_M2DATA_TABLES,
        EmbeddedDatabase = embedded,
        AuctionItemType = 5,
        CurrentVersion = "20200916",
        AuctionCurrencyType = auctionCurrencyType,
        LegacyShortStringEncoding = encoding ?? Encoding.UTF8,
        GetStandardItemName = getStandardItemName ?? (_ => string.Empty),
        ProcessItemName = processItemName ?? (value => value),
        Log = log ?? (_ => { })
    };

    public void Dispose()
    {
        RemoveMarker();
        anchor?.Dispose();
        anchor = null;
    }
}

sealed class CommandTracker
{
    private int active;
    private int maximumActive;
    private int transactionBegins;
    private bool enabled;
    private int delayMilliseconds;

    public int Active => Volatile.Read(ref active);
    public int MaximumActive => Volatile.Read(ref maximumActive);
    public int TransactionBegins => Volatile.Read(ref transactionBegins);

    public void RecordTransactionBegin() => Interlocked.Increment(ref transactionBegins);

    public void Configure(bool enabled, int delayMilliseconds)
    {
        this.delayMilliseconds = delayMilliseconds;
        this.enabled = enabled;
    }

    public T Run<T>(Func<T> action)
    {
        if (!enabled) return action();
        int current = Interlocked.Increment(ref active);
        int observed = Volatile.Read(ref maximumActive);
        while (current > observed)
        {
            int previous = Interlocked.CompareExchange(ref maximumActive, current, observed);
            if (previous == observed) break;
            observed = previous;
        }
        try
        {
            Thread.Sleep(delayMilliseconds);
            return action();
        }
        finally
        {
            Interlocked.Decrement(ref active);
        }
    }
}

sealed class TrackingConnection : DbConnection
{
    private readonly DbConnection inner;
    private readonly CommandTracker tracker;
    private readonly Func<string, bool>? shouldFailCommand;
    private readonly bool failRollback;

    public TrackingConnection(
        DbConnection inner,
        CommandTracker tracker,
        Func<string, bool>? shouldFailCommand = null,
        bool failRollback = false)
    {
        this.inner = inner;
        this.tracker = tracker;
        this.shouldFailCommand = shouldFailCommand;
        this.failRollback = failRollback;
    }

    [AllowNull]
    public override string ConnectionString { get => inner.ConnectionString; set => inner.ConnectionString = value; }
    public override string Database => inner.Database;
    public override string DataSource => inner.DataSource;
    public override string ServerVersion => inner.ServerVersion;
    public override ConnectionState State => inner.State;
    public override void ChangeDatabase(string databaseName) => inner.ChangeDatabase(databaseName);
    public override void Close() => inner.Close();
    public override void Open() => inner.Open();
    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
    {
        tracker.RecordTransactionBegin();
        DbTransaction transaction = inner.BeginTransaction(isolationLevel);
        return failRollback ? new TrackingTransaction(this, transaction) : transaction;
    }
    protected override DbCommand CreateDbCommand() => new TrackingCommand(inner.CreateCommand(), tracker, shouldFailCommand);
    protected override void Dispose(bool disposing)
    {
        if (disposing) inner.Dispose();
        base.Dispose(disposing);
    }
}

sealed class TrackingTransaction : DbTransaction
{
    private readonly DbConnection owner;
    private readonly DbTransaction inner;

    public TrackingTransaction(DbConnection owner, DbTransaction inner)
    {
        this.owner = owner;
        this.inner = inner;
    }

    public DbTransaction Inner => inner;
    protected override DbConnection DbConnection => owner;
    public override IsolationLevel IsolationLevel => inner.IsolationLevel;
    public override void Commit() => inner.Commit();
    public override void Rollback() =>
        throw new InvalidOperationException("synthetic rollback failure: " + inner.Connection?.Database);
    protected override void Dispose(bool disposing)
    {
        if (disposing) inner.Dispose();
        base.Dispose(disposing);
    }
}

sealed class TrackingCommand : DbCommand
{
    private readonly DbCommand inner;
    private readonly CommandTracker tracker;
    private readonly Func<string, bool>? shouldFailCommand;

    public TrackingCommand(DbCommand inner, CommandTracker tracker, Func<string, bool>? shouldFailCommand = null)
    {
        this.inner = inner;
        this.tracker = tracker;
        this.shouldFailCommand = shouldFailCommand;
    }

    [AllowNull]
    public override string CommandText { get => inner.CommandText; set => inner.CommandText = value; }
    public override int CommandTimeout { get => inner.CommandTimeout; set => inner.CommandTimeout = value; }
    public override CommandType CommandType { get => inner.CommandType; set => inner.CommandType = value; }
    public override bool DesignTimeVisible { get => inner.DesignTimeVisible; set => inner.DesignTimeVisible = value; }
    public override UpdateRowSource UpdatedRowSource { get => inner.UpdatedRowSource; set => inner.UpdatedRowSource = value; }
    [AllowNull]
    protected override DbConnection DbConnection
    {
        get => inner.Connection ?? throw new InvalidOperationException("The tracking command is not attached to a connection.");
        set => inner.Connection = value;
    }
    protected override DbParameterCollection DbParameterCollection => inner.Parameters;
    protected override DbTransaction? DbTransaction
    {
        get => inner.Transaction;
        set => inner.Transaction = value is TrackingTransaction tracking ? tracking.Inner : value;
    }
    public override void Cancel() => inner.Cancel();
    public override void Prepare() { ThrowIfFaulted(); _ = tracker.Run(() => { inner.Prepare(); return 0; }); }
    public override int ExecuteNonQuery() { ThrowIfFaulted(); return tracker.Run(inner.ExecuteNonQuery); }
    public override object? ExecuteScalar() { ThrowIfFaulted(); return tracker.Run(inner.ExecuteScalar); }
    protected override DbParameter CreateDbParameter() => inner.CreateParameter();
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
    {
        ThrowIfFaulted();
        return tracker.Run(() => inner.ExecuteReader(behavior));
    }
    private void ThrowIfFaulted()
    {
        if (shouldFailCommand?.Invoke(inner.CommandText) == true)
            throw new InvalidOperationException("synthetic command failure: " + inner.CommandText);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) inner.Dispose();
        base.Dispose(disposing);
    }
}
