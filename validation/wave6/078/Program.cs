using Microsoft.Data.Sqlite;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var path = Path.Combine(Path.GetTempPath(), "wave6-sqlite-m2-migration-" + Guid.NewGuid().ToString("N") + ".db");
var nameCalls = new List<string>();
var host = new SqliteM2DataHost
{
    DatabasePath = path,
    ConnectionFactory = p => new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = p }.ToString()),
    EmbeddedDatabase = null,
    CreateSchemaSql = SqliteCreateTableSql.SQLITE_CREATE_M2DATA_TABLES,
    CurrentVersion = "20200916",
    AuctionItemType = 5,
    GetStandardItemName = index => { nameCalls.Add($"db:{index}"); return $"std-{index}"; },
    ProcessItemName = value => { nameCalls.Add($"name:{value}"); return $"display:{value}"; }
};

try
{
    CreateLegacyDatabase(path, addVersionFailureTrigger: false);

    using (var db = new SqliteM2DataDB(host)) db.Init();

    using (var check = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString()))
    {
        check.Open();
        Check(Scalar(check, "select ConstValue from db_constant where ConstName='version'")?.ToString() == "20200916",
            "successful legacy migration advances the schema version");
        foreach (var table in new[] { "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText" })
        {
            Check(Convert.ToInt32(Scalar(check, $"select count(*) from {table}")) == 0,
                $"UpdateDB_6 recreates {table} empty, matching the destructive Delphi migration");
            Check(PrimaryKeyColumns(check, table).SequenceEqual(new[] { "ParentID", "ItemType", "ItemIndex", "ValueIndex" }),
                $"{table} receives the four-column key in source order");
        }
        Check(Scalar(check, "select ItemDBName||'|'||ItemName from UserShopItem where ShopID=10 and ItemID=7")?.ToString()
                == "std-700|display:shop sword",
            "shop item backfill uses DB index and processed item name");
        Check(Scalar(check, "select ItemDBName||'|'||ItemName from AuctionData where AuctionID=20")?.ToString()
                == "std-800|display:auction shield",
            "auction backfill uses parent id as AuctionID");
    }
    Check(nameCalls.SequenceEqual(new[] { "db:700", "name:shop sword", "db:800", "name:auction shield" }),
        "shop rows are backfilled before auction rows, with DB-name lookup before display-name processing");

    var failurePath = Path.Combine(Path.GetTempPath(), "wave6-sqlite-m2-migration-failure-" + Guid.NewGuid().ToString("N") + ".db");
    var migrationErrors = new List<string>();
    try
    {
        CreateLegacyDatabase(failurePath, addVersionFailureTrigger: true);
        var failureHost = new SqliteM2DataHost
        {
            DatabasePath = failurePath,
            ConnectionFactory = p => new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = p }.ToString()),
            CreateSchemaSql = SqliteCreateTableSql.SQLITE_CREATE_M2DATA_TABLES,
            CurrentVersion = "20200916",
            AuctionItemType = 5,
            Log = migrationErrors.Add
        };
        using (var db = new SqliteM2DataDB(failureHost)) db.Init();
        using var afterFailure = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = failurePath }.ToString());
        afterFailure.Open();
        Check(Scalar(afterFailure, "select ConstValue from db_constant where ConstName='version'")?.ToString() == "20200813",
            "failed migration rolls the version update back");
        Check(Convert.ToInt32(Scalar(afterFailure, "select count(*) from ItemAddDataByte")) == 1 &&
              Convert.ToInt32(Scalar(afterFailure, "select Value from ItemAddDataByte")) == 55,
            "failed migration rolls back destructive UpdateDB_6 table recreation");
        Check(migrationErrors.Count == 1 && migrationErrors[0].Contains("version refused", StringComparison.Ordinal),
            "migration failure is logged and initialization continues after rollback");
    }
    finally
    {
        foreach (var suffix in new[] { "", "-shm", "-wal" })
            try { if (File.Exists(failurePath + suffix)) File.Delete(failurePath + suffix); } catch { }
    }

    Console.WriteLine("SqliteM2DataDB legacy migration checks passed.");
}
finally
{
    foreach (var suffix in new[] { "", "-shm", "-wal" })
        try { if (File.Exists(path + suffix)) File.Delete(path + suffix); } catch { }
}

static void CreateLegacyDatabase(string path, bool addVersionFailureTrigger)
{
    using var legacy = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString());
    legacy.Open();
    Exec(legacy, """
        CREATE TABLE db_constant(ConstName TEXT PRIMARY KEY, ConstValue TEXT);
        INSERT INTO db_constant VALUES('version','20200813');
        CREATE TABLE ItemProperty(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,Value2 INTEGER DEFAULT 0,Value3 INTEGER DEFAULT 0,HintModule INTEGER DEFAULT 0);
        CREATE TABLE ItemFlute(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,OverlapCount INTEGER DEFAULT 0);
        CREATE TABLE Items(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,DBIndex INTEGER,Name TEXT);
        CREATE TABLE ItemAddDataByte(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL,ValueIndex INTEGER NOT NULL,Value INTEGER,PRIMARY KEY(ParentID,ItemType,ItemIndex,ValueIndex));
        CREATE TABLE ItemAddDataInt(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL,ValueIndex INTEGER NOT NULL,Value INTEGER,PRIMARY KEY(ParentID,ItemType,ItemIndex,ValueIndex));
        CREATE TABLE ItemAddDataText(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL,ValueIndex INTEGER NOT NULL,Value TEXT,PRIMARY KEY(ParentID,ItemType,ItemIndex,ValueIndex));
        CREATE TABLE UserShopItem(ShopID INTEGER,ItemID INTEGER,ItemDBName TEXT,ItemName TEXT);
        CREATE TABLE AuctionData(AuctionID INTEGER,ItemDBName TEXT,ItemName TEXT);
        INSERT INTO ItemAddDataByte VALUES(1,2,3,4,55);
        INSERT INTO ItemAddDataInt VALUES(1,2,3,4,66);
        INSERT INTO ItemAddDataText VALUES(1,2,3,4,'old');
        INSERT INTO Items VALUES(10,1,7,700,'shop sword');
        INSERT INTO Items VALUES(20,5,8,800,'auction shield');
        INSERT INTO UserShopItem VALUES(10,7,'','');
        INSERT INTO AuctionData VALUES(20,'','');
        """);
    if (addVersionFailureTrigger)
        Exec(legacy, "CREATE TRIGGER prevent_migration_version BEFORE UPDATE OF ConstValue ON db_constant BEGIN SELECT RAISE(ABORT,'version refused'); END;");
}

static void Exec(SqliteConnection connection, string sql)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    command.ExecuteNonQuery();
}

static object? Scalar(SqliteConnection connection, string sql)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    return command.ExecuteScalar();
}

static string[] PrimaryKeyColumns(SqliteConnection connection, string table)
{
    using var command = connection.CreateCommand();
    command.CommandText = $"pragma table_info(\"{table}\")";
    using var reader = command.ExecuteReader();
    return Enumerable.Range(1, 4)
        .Select(rank =>
        {
            reader.Close();
            using var rankCommand = connection.CreateCommand();
            rankCommand.CommandText = $"select name from pragma_table_info('{table}') where pk={rank}";
            return rankCommand.ExecuteScalar()?.ToString();
        })
        .Where(name => name is not null)
        .Cast<string>()
        .ToArray();
}
