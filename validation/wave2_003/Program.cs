using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.DBServer;
using Microsoft.Data.Sqlite;

var root = Path.Combine(Path.GetTempPath(), "SqliteRoleDBCheck-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var freshPath = Path.Combine(root, "fresh.db");
    var initialized = false;
    using (var database = new SqliteRoleDatabase(freshPath, new SqliteRoleDatabaseOptions
    {
        ConnectionFactory = path => new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = true, Pooling = false }.ToString()),
        FastSave = true,
        InitializeRoleStores = _ => initialized = true
    }))
    {
        database.Initialize();
        Assert(database.IsInitialized && initialized, "fresh initialization hook");
        Assert(database.DatabaseVersion == SqliteRoleDatabase.CurrentSchemaVersion, "fresh schema version");
        Assert(Convert.ToInt32(ReadScalar(database.Connection, "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='Human';")) == 1, "Human schema missing");
        Assert(Convert.ToInt32(ReadScalar(database.Connection, "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='Hero';")) == 1, "Hero schema missing");
        Assert(Convert.ToInt32(ReadScalar(database.Connection, "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='HumanMoney';")) == 1, "HumanMoney schema missing");
        Assert(Convert.ToInt32(ReadScalar(database.Connection, "PRAGMA cache_size;")) == 8000, "cache_size pragma");
        Assert(Convert.ToInt32(ReadScalar(database.Connection, "PRAGMA temp_store;")) == 2, "temp_store pragma");
        Assert(Convert.ToInt32(ReadScalar(database.Connection, "PRAGMA synchronous;")) == 0, "fast-save synchronous pragma");
    }

    var priorPath = Path.Combine(root, "prior.db");
    using (var setup = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = priorPath, Pooling = false }.ToString()))
    {
        setup.Open();
        Execute(setup, "CREATE TABLE db_constant(ConstName TEXT PRIMARY KEY, ConstValue INTEGER);");
        Execute(setup, "INSERT INTO db_constant VALUES ('version', 20211218);");
    }
    using (var database = new SqliteRoleDatabase(priorPath, new SqliteRoleDatabaseOptions
    {
        ConnectionFactory = path => new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString())
    }))
    {
        database.Initialize();
        Assert(database.DatabaseVersion == 20211218, "DoInit preserves the entering DB version in memory");
        Assert(Convert.ToInt32(ReadScalar(database.Connection, "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='HumanMoney';")) == 1, "20211218 migration did not create HumanMoney");
        Assert(Convert.ToInt32(ReadScalar(database.Connection, "SELECT ConstValue FROM db_constant WHERE ConstName='version';")) == SqliteRoleDatabase.CurrentSchemaVersion,
            "migration did not write current schema version");
    }

    // Exercise the contiguous 20190318 path, including drop/recreate migration 8,
    // all ALTER/CREATE scripts 9..18, data-copy assignments in step 15, and final version.
    var legacyPath = Path.Combine(root, "legacy-20190318.db");
    using (var setup = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = legacyPath, Pooling = false }.ToString()))
    {
        setup.Open();
        Execute(setup, "CREATE TABLE db_constant(ConstName TEXT PRIMARY KEY, ConstValue INTEGER);");
        Execute(setup, "INSERT INTO db_constant VALUES ('version', 20190318);");
        Execute(setup, "CREATE TABLE Human(HumanID INTEGER PRIMARY KEY, IsSavePowerRate INTEGER, PowerRate INTEGER, PowerRateTime INTEGER);");
        Execute(setup, "INSERT INTO Human VALUES (1, 1, 37, 90);");
        Execute(setup, "CREATE TABLE Hero(HeroID INTEGER PRIMARY KEY, IsSavePowerRate INTEGER, PowerRate INTEGER, PowerRateTime INTEGER);");
        Execute(setup, "INSERT INTO Hero VALUES (2, 0, 21, 40);");
        Execute(setup, "CREATE TABLE HumanItemFlute(HumanID INTEGER, ItemIndex INTEGER);");
        Execute(setup, "CREATE TABLE HeroItemFlute(HeroID INTEGER, ItemIndex INTEGER);");
        Execute(setup, "CREATE TABLE HumanItems(HumanID INTEGER, ItemIndex INTEGER);");
        Execute(setup, "CREATE TABLE HeroItems(HeroID INTEGER, ItemIndex INTEGER);");
        Execute(setup, "CREATE TABLE HumanItemProperty(HumanID INTEGER, ItemIndex INTEGER);");
        Execute(setup, "CREATE TABLE HeroItemProperty(HeroID INTEGER, ItemIndex INTEGER);");
        Execute(setup, "CREATE TABLE HumanSkillPower(HumanID INTEGER, OldColumn INTEGER);");
        Execute(setup, "CREATE TABLE HeroSkillPower(HeroID INTEGER, OldColumn INTEGER);");
        Execute(setup, "INSERT INTO HumanSkillPower VALUES (1, 99);");
        Execute(setup, "INSERT INTO HeroSkillPower VALUES (2, 99);");
    }
    using (var database = new SqliteRoleDatabase(legacyPath, new SqliteRoleDatabaseOptions
    {
        ConnectionFactory = path => new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString())
    }))
    {
        database.Initialize();
        Assert(database.DatabaseVersion == 20190318, "legacy version is retained in-memory after migration");
        Assert(Convert.ToInt32(ReadScalar(database.Connection, "SELECT ConstValue FROM db_constant WHERE ConstName='version';")) == SqliteRoleDatabase.CurrentSchemaVersion,
            "migration 9..18 should write current version");
        Assert(Convert.ToInt32(ReadScalar(database.Connection, "SELECT COUNT(*) FROM HumanSkillPower;")) == 0 &&
               Convert.ToInt32(ReadScalar(database.Connection, "SELECT COUNT(*) FROM HeroSkillPower;")) == 0,
            "migration 8 should discard old skill power tables before migration 9 recreates them");
        Assert(HasColumn(database.Connection, "HumanSkillPower", "HumanAttackPercent") &&
               HasColumn(database.Connection, "HeroSkillPower", "DefenseValue"), "migration 9 skill power columns");
        Assert(HasColumn(database.Connection, "Human", "ExtBagPageCount") && HasColumn(database.Connection, "Human", "AddMaxWeight"),
            "migrations 10 and 12 human columns");
        Assert(HasColumn(database.Connection, "HumanItemFlute", "OverlapCount") && HasColumn(database.Connection, "HeroItemFlute", "OverlapCount"),
            "migration 11 flute columns");
        Assert(HasColumn(database.Connection, "HumanItems", "NewExpand3") && HasColumn(database.Connection, "HeroItems", "NewExpand4"),
            "migration 13 item columns");
        Assert(HasColumn(database.Connection, "HumanItemProperty", "HintModule") && HasColumn(database.Connection, "HeroItemProperty", "HintModule"),
            "migration 14 property columns");
        Assert(Convert.ToInt32(ReadScalar(database.Connection, "SELECT IsAttackMonSavePowerRate * 100000 + AttackMonPowerRate * 1000 + AttackMonPowerRateTime FROM Human WHERE HumanID=1;")) == 137090,
            "migration 15 human data copy");
        Assert(Convert.ToInt32(ReadScalar(database.Connection, "SELECT IsAttackMonSavePowerRate * 100000 + AttackMonPowerRate * 1000 + AttackMonPowerRateTime FROM Hero WHERE HeroID=2;")) == 21040,
            "migration 15 hero data copy");
        foreach (string table in new[] { "HumanItemAddDataByte", "HumanItemAddDataInt", "HumanItemAddDataText", "HeroItemAddDataByte", "HeroItemAddDataInt", "HeroItemAddDataText", "HumanVariableZ", "HumanMoney" })
            Assert(Convert.ToInt32(ReadScalar(database.Connection, $"SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='{table}';")) == 1,
                $"migration 16..18 did not create {table}");
    }

    // Legacy 20170420 schema exercises migrations 2..7, including the Hero table
    // rebuild (3), then confirms later migrations can continue on the rebuilt tables.
    var oldVersionPath = Path.Combine(root, "legacy-20170420.db");
    using (var setup = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = oldVersionPath, Pooling = false }.ToString()))
    {
        setup.Open();
        Execute(setup, "CREATE TABLE db_constant(ConstName TEXT PRIMARY KEY, ConstValue INTEGER);");
        Execute(setup, "INSERT INTO db_constant VALUES ('version', 20170420);");
        Execute(setup, "CREATE TABLE Human(HumanID INTEGER PRIMARY KEY, IsSavePowerRate INTEGER, PowerRate INTEGER, PowerRateTime INTEGER);");
        Execute(setup, "INSERT INTO Human VALUES (1, 1, 37, 90);");
        Execute(setup, "CREATE TABLE Hero(HeroID INTEGER PRIMARY KEY AUTOINCREMENT, HumanID INTEGER, HeroName TEXT, IsDelete INTEGER, CreateDate INTEGER, Sex INTEGER, Job INTEGER, Hair INTEGER, Status INTEGER, Dir INTEGER, Level INTEGER, ReLevel INTEGER, Map TEXT, X INTEGER, Y INTEGER, HomeMap TEXT, HomeX INTEGER, HomeY INTEGER, AttackMode INTEGER, CreditPoint INTEGER, PKPoint INTEGER, IncHP INTEGER, IncMP INTEGER, IncHP2 INTEGER, FightZoneDieCount INTEGER, BodyLuck REAL, HungerStatus INTEGER, RevivalTime INTEGER, IsSaveKillMonExpRate INTEGER, KillMonExpRate INTEGER, KillMonExpRateTime INTEGER, IsSavePowerRate INTEGER, PowerRate INTEGER, PowerRateTime INTEGER, IsAttackMonSavePowerRate INTEGER, AttackMonPowerRate INTEGER, AttackMonPowerRateTime INTEGER, IsSaveKillMonBurstRate INTEGER, KillMonBurstRate INTEGER, KillMonBurstRateTime INTEGER, JewelryBoxStatus INTEGER, IsShowFashion INTEGER, IsShowGodBless INTEGER, ActiveFengHao INTEGER);");
        Execute(setup, "INSERT INTO Hero(HeroID, HumanID, HeroName, BodyLuck, IsSavePowerRate, PowerRate, PowerRateTime) VALUES (7, 1, 'legacyhero', 1.25, 1, 37, 90);");
        Execute(setup, "CREATE INDEX idx_HeroName ON Hero(HeroName);");
        Execute(setup, "CREATE TABLE HumanItemProperty(HumanID INTEGER, ItemIndex INTEGER);");
        Execute(setup, "CREATE TABLE HeroItemProperty(HeroID INTEGER, ItemIndex INTEGER);");
        Execute(setup, "CREATE TABLE HumanItemFlute(HumanID INTEGER, ItemIndex INTEGER);");
        Execute(setup, "CREATE TABLE HeroItemFlute(HeroID INTEGER, ItemIndex INTEGER);");
        Execute(setup, "CREATE TABLE HumanItems(HumanID INTEGER, ItemIndex INTEGER);");
        Execute(setup, "CREATE TABLE HeroItems(HeroID INTEGER, ItemIndex INTEGER);");
    }
    var oldVersionLogs = new List<string>();
    using (var database = new SqliteRoleDatabase(oldVersionPath, new SqliteRoleDatabaseOptions
    {
        ConnectionFactory = path => new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()),
        LogMessage = oldVersionLogs.Add
    }))
    {
        database.Initialize();
        Assert(database.DatabaseVersion == 20170420, "old DB version is retained in memory");
        Assert(oldVersionLogs.Count == 0, "legacy Hero rebuild should complete without migration errors: " + string.Join(" | ", oldVersionLogs));
        Assert(Convert.ToInt32(ReadScalar(database.Connection, "SELECT COUNT(*) FROM Hero WHERE HeroID=7 AND HeroName='legacyhero';")) == 1,
            "migration 3 should preserve hero identity");
        Assert(HasColumn(database.Connection, "Hero", "LoyalPoint") && HasColumn(database.Connection, "Hero", "BodyLuck"),
            "migration 3 should retain both luck fields");
        Assert(Convert.ToInt32(ReadScalar(database.Connection, "SELECT ROUND(BodyLuck * 100) FROM Hero WHERE HeroID=7;")) == 125,
            "migration 3 should copy hero luck fields");
        foreach (string column in new[] { "MobileNumber", "IsMobileBind", "MobileVerifyCode", "MobileSendTick", "MobileResendCount", "IsOpenStorage1", "IsOpenStorage2", "IsOpenStorage3", "MemberType", "MemberLevel", "ClearDayVarTime" })
            Assert(HasColumn(database.Connection, "Human", column), $"migration 2..6 should create Human.{column}");
        Assert(Convert.ToInt32(ReadScalar(database.Connection, "SELECT ConstValue FROM db_constant WHERE ConstName='version';")) == SqliteRoleDatabase.CurrentSchemaVersion,
            "legacy path should reach current schema version");
    }

    // Run migration 1 on a partial schema to cover its case-insensitive field test
    // and avoid ALTERing an already-present column.
    var partialPath = Path.Combine(root, "legacy-partial-human.db");
    using (var setup = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = partialPath, Pooling = false }.ToString()))
    {
        setup.Open();
        Execute(setup, "CREATE TABLE db_constant(ConstName TEXT PRIMARY KEY, ConstValue INTEGER);");
        Execute(setup, "INSERT INTO db_constant VALUES ('version', 20220218);");
        Execute(setup, "CREATE TABLE Human(humanid INTEGER PRIMARY KEY, isfilterglobaldropitemmsg INTEGER);");
    }
    using (var database = new SqliteRoleDatabase(partialPath, new SqliteRoleDatabaseOptions
    {
        ConnectionFactory = path => new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString())
    }))
    {
        database.Initialize();
        InvokeUpgradeStep(database, 1);
        Assert(HasColumn(database.Connection, "Human", "IsFilterGlobalDropItemMsg"), "migration 1 should recognize existing field regardless of casing");
        Assert(HasColumn(database.Connection, "Human", "IsFilterGlobalCenterMsg") && HasColumn(database.Connection, "Human", "IsFilterGolbalSendMsg"),
            "migration 1 should add only the missing filter fields");
    }

    var dispatch = new Dictionary<int, int[]>
    {
        [0] = [1, 2, 3, 4, 5, 6, 7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        [20170420] = [2, 3, 4, 5, 6, 7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        [20170425] = [3, 4, 5, 6, 7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        [20170504] = [4, 5, 6, 7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        [20170506] = [5, 6, 7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        [20180206] = [6, 7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        [20180719] = [7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        [20190314] = [9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        [20190318] = [8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        [20190319] = [10, 11, 12, 13, 14, 15, 16, 17, 18],
        [20190512] = [11, 12, 13, 14, 15, 16, 17, 18],
        [20190606] = [12, 13, 14, 15, 16, 17, 18],
        [20190802] = [13, 14, 15, 16, 17, 18],
        [20190928] = [14, 15, 16, 17, 18],
        [20200813] = [15, 16, 17, 18],
        [20200912] = [16, 17, 18],
        [20200916] = [17, 18],
        [20211218] = [18]
    };
    foreach ((int version, int[] expected) in dispatch)
        Assert(SqliteRoleDatabase.UpgradeStepsFor(version).SequenceEqual(expected), $"upgrade dispatch {version}");
    Assert(SqliteRoleDatabase.UpgradeStepsFor(20220218).Count == 0, "unknown nonzero version should not be upgraded");
    Assert(SqliteCreateTableSql.SQLITE_DBVERSION == SqliteRoleDatabase.CurrentSchemaVersion.ToString(), "current SQL version mismatch");
    Console.WriteLine("SqliteRoleDB smoke checks passed.");
}
finally
{
    Directory.Delete(root, recursive: true);
}

static object? ReadScalar(System.Data.Common.DbConnection connection, string sql)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    return command.ExecuteScalar();
}

static bool HasColumn(System.Data.Common.DbConnection connection, string table, string column)
{
    using var command = connection.CreateCommand();
    command.CommandText = $"PRAGMA table_info(\"{table.Replace("\"", "\"\"")}\");";
    using var reader = command.ExecuteReader();
    while (reader.Read())
        if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase)) return true;
    return false;
}

static void InvokeUpgradeStep(SqliteRoleDatabase database, int step)
{
    var method = typeof(SqliteRoleDatabase).GetMethod("RunUpgradeStep", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
        ?? throw new MissingMethodException(typeof(SqliteRoleDatabase).FullName, "RunUpgradeStep");
    method.Invoke(database, new object[] { step });
}

static void Execute(System.Data.Common.DbConnection connection, string sql)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    command.ExecuteNonQuery();
}

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
