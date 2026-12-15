// First-pass C# port of the SQLite schema and connection lifecycle in
// GameOfGeeM2/DBServer/SqliteRoleDB.pas. The very large THumanDB/THeroDB CRUD
// statement layer still depends on Delphi RoleDB/DBShare record types; this
// class isolates the DB initialization, exact schema scripts, and versioned
// schema-upgrade behavior so those types can be integrated without SQL stubs.

using System.Data;
using System.Data.Common;
using System.Reflection;
using GameOfGeeM2.CSharp.Common;

namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>Injected boundary for SQLite provider, logging, and post-schema host initialization.</summary>
public sealed class SqliteRoleDatabaseOptions
{
    public required Func<string, DbConnection> ConnectionFactory { get; init; }
    public bool FastSave { get; init; }
    public Action<string>? LogMessage { get; init; }
    public Action<DbConnection>? InitializeRoleStores { get; init; }
    public Action<DbConnection>? FinalizeRoleStores { get; init; }
}

/// <summary>
/// SQLite role database schema initializer. Provider-specific types are kept
/// outside this unit by using ADO.NET DbConnection.
/// </summary>
public sealed class SqliteRoleDatabase : IDisposable
{
    public const int CurrentSchemaVersion = 20220219;
    private readonly string _fileName;
    private readonly SqliteRoleDatabaseOptions _options;
    private DbConnection? _connection;
    private DbTransaction? _transaction;
    // Delphi TRoleDB serializes every backend operation with a critical
    // section. Keep the same boundary for the provider-neutral SQLite port so
    // HumanExport and host callbacks cannot race a schema/save operation.
    private readonly object _sync = new();
    private bool _initialized;
    private bool _disposed;

    public SqliteRoleDatabase(string fileName, SqliteRoleDatabaseOptions options)
    {
        _fileName = string.IsNullOrWhiteSpace(fileName)
            ? throw new ArgumentException("RoleDB init must set file name.", nameof(fileName))
            : fileName;
        _options = options ?? throw new ArgumentNullException(nameof(options));
        ArgumentNullException.ThrowIfNull(options.ConnectionFactory);
    }

    public string FileName => _fileName;
    public DbConnection Connection => _connection ?? throw new InvalidOperationException("Role database is not initialized.");
    public int DatabaseVersion { get; private set; }
    public bool IsInitialized => _initialized;

    internal T WithConnection<T>(Func<DbConnection, T> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        lock (_sync)
        {
            ThrowIfDisposed();
            return operation(Connection);
        }
    }

    public void Initialize()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_initialized) return;

            var existedBeforeOpen = File.Exists(_fileName);
            _connection = _options.ConnectionFactory(_fileName)
                ?? throw new InvalidOperationException("The SQLite connection factory returned null.");
            try
            {
                OpenWithCorruptionRetry(_connection);
                if (!existedBeforeOpen) CreateCurrentSchema();
                UpgradeSchema();
                _options.InitializeRoleStores?.Invoke(_connection);
                ApplyRuntimePragmas();
                _initialized = true;
            }
            catch
            {
                _connection.Dispose();
                _connection = null;
                throw;
            }
        }
    }

    private void OpenWithCorruptionRetry(DbConnection connection)
    {
        try
        {
            if (connection.State != ConnectionState.Open) connection.Open();
        }
        catch (Exception ex) when (GetSqliteErrorCode(ex) == 11)
        {
            // Match the legacy repair attempt: retry only SQLite CORRUPT (11),
            // deleting the stale WAL sidecars when present, and let retry errors escape.
            DeleteIfPresent(_fileName + "-shm");
            DeleteIfPresent(_fileName + "-wal");
            if (connection.State != ConnectionState.Open) connection.Open();
        }
    }

    private static int? GetSqliteErrorCode(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException!)
        {
            var property = current.GetType().GetProperty("SqliteErrorCode", BindingFlags.Public | BindingFlags.Instance);
            if (property?.GetValue(current) is IConvertible value)
            {
                try { return value.ToInt32(System.Globalization.CultureInfo.InvariantCulture); }
                catch (FormatException) { }
                catch (InvalidCastException) { }
            }
        }
        return null;
    }

    private static void DeleteIfPresent(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }

    private void CreateCurrentSchema()
    {
        Execute(SqliteCreateTableSql.SQLITE_CREATE_ROLEDATA_TABLES_HUMAN);
        Execute(SqliteCreateTableSql.SQLITE_CREATE_ROLEDATA_TABLES_HERO1);
        Execute(SqliteCreateTableSql.SQLITE_CREATE_ROLEDATA_TABLES_HERO2);
        Execute(SqliteCreateTableSql.SQLITE_CREATE_ROLEDATA_TABLES_HERO3);
        Execute(SqliteCreateTableSql.SQLITE_CREATE_ROLEDATA_TABLES_HERO4);
    }

    private void UpgradeSchema()
    {
        if (!TableExists("db_constant"))
        {
            Execute("PRAGMA foreign_keys = OFF;");
            try
            {
                BeginTransaction();
                try
                {
                    Execute(LegacyHumanHeroMigrationSql);
                    Commit();
                    DatabaseVersion = CurrentSchemaVersion;
                }
                catch (Exception ex)
                {
                    Log(ex);
                    RollBack();
                    DatabaseVersion = 0;
                }
            }
            finally { Execute("PRAGMA foreign_keys = ON;"); }
        }
        else
        {
            DatabaseVersion = ReadDatabaseVersion();
        }

        foreach (var step in UpgradeStepsFor(DatabaseVersion)) RunUpgradeStep(step);
    }

    private int ReadDatabaseVersion()
    {
        using var command = Connection.CreateCommand();
        command.CommandText = "SELECT ConstValue FROM db_constant WHERE ConstName = @name;";
        AddParameter(command, "@name", "version");
        var value = command.ExecuteScalar();
        if (value is null or DBNull) return 0;
        return int.TryParse(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture), out var version)
            ? version : 0;
    }

    /// <summary>The original version switch is intentionally an explicit allowlist.</summary>
    public static IReadOnlyList<int> UpgradeStepsFor(int version) => version switch
    {
        0 => [1, 2, 3, 4, 5, 6, 7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        20170420 => [2, 3, 4, 5, 6, 7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        20170425 => [3, 4, 5, 6, 7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        20170504 => [4, 5, 6, 7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        20170506 => [5, 6, 7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        20180206 => [6, 7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        20180719 => [7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        20190314 => [9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        20190318 => [8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18],
        20190319 => [10, 11, 12, 13, 14, 15, 16, 17, 18],
        20190512 => [11, 12, 13, 14, 15, 16, 17, 18],
        20190606 => [12, 13, 14, 15, 16, 17, 18],
        20190802 => [13, 14, 15, 16, 17, 18],
        20190928 => [14, 15, 16, 17, 18],
        20200813 => [15, 16, 17, 18],
        20200912 => [16, 17, 18],
        20200916 => [17, 18],
        20211218 => [18],
        _ => Array.Empty<int>()
    };

    private void RunUpgradeStep(int step)
    {
        if (step == 1)
        {
            var columns = GetColumnNames("Human");
            if (columns.Count == 0) return;
            if (!columns.Contains("IsFilterGlobalDropItemMsg", StringComparer.OrdinalIgnoreCase)) Execute("ALTER TABLE Human ADD COLUMN IsFilterGlobalDropItemMsg INTEGER;");
            if (!columns.Contains("IsFilterGlobalCenterMsg", StringComparer.OrdinalIgnoreCase)) Execute("ALTER TABLE Human ADD COLUMN IsFilterGlobalCenterMsg INTEGER;");
            if (!columns.Contains("IsFilterGolbalSendMsg", StringComparer.OrdinalIgnoreCase)) Execute("ALTER TABLE Human ADD COLUMN IsFilterGolbalSendMsg INTEGER;");
            return;
        }

        if (step == 3)
        {
            Execute("PRAGMA foreign_keys = OFF;");
            try
            {
                BeginTransaction();
                try { Execute(LegacyHeroBodyLuckMigrationSql); Commit(); }
                catch (Exception ex) { Log(ex); RollBack(); }
            }
            finally { Execute("PRAGMA foreign_keys = ON;"); }
            return;
        }

        var sql = UpgradeSql(step);
        if (sql is null) return;
        BeginTransaction();
        try
        {
            Execute(sql);
            Commit();
        }
        catch (Exception)
        {
            if (step == 8) { RollBack(); return; }
            RollBack(); // UpdateDB_2 and UpdateDB_4..18 swallowed failures.
        }
    }

    private static string? UpgradeSql(int step) => step switch
    {
        2 => $"ALTER TABLE Human ADD COLUMN \"MobileNumber\" TEXT(20) COLLATE NOCASE;\nALTER TABLE Human ADD COLUMN \"IsMobileBind\" INTEGER;\nALTER TABLE Human ADD COLUMN \"MobileVerifyCode\" TEXT(8) COLLATE NOCASE;\nALTER TABLE Human ADD COLUMN \"MobileSendTick\" INTEGER;\nALTER TABLE Human ADD COLUMN \"MobileResendCount\" INTEGER;\n{SetVersionSql}",
        4 => $"ALTER TABLE Human ADD COLUMN \"IsOpenStorage1\" INTEGER;\nALTER TABLE Human ADD COLUMN \"IsOpenStorage2\" INTEGER;\nALTER TABLE Human ADD COLUMN \"IsOpenStorage3\" INTEGER;\n{SetVersionSql}",
        5 => $"ALTER TABLE Human ADD COLUMN \"MemberType\" INTEGER DEFAULT 0;\nALTER TABLE Human ADD COLUMN \"MemberLevel\" INTEGER DEFAULT 0;\n{SetVersionSql}",
        6 => $"ALTER TABLE Human ADD COLUMN \"ClearDayVarTime\" INTEGER DEFAULT 0;\nCREATE TABLE \"HumanVariableJ\" (\"HumanID\" INTEGER NOT NULL, \"Index\" INTEGER NOT NULL, \"Value\" INTEGER DEFAULT 0, PRIMARY KEY (\"HumanID\" ASC, \"Index\" ASC), CONSTRAINT \"fk_HumanID\" FOREIGN KEY (\"HumanID\") REFERENCES \"Human\" (\"HumanID\") ON DELETE SET NULL);\n{SetVersionSql}",
        7 => $"ALTER TABLE HumanItemProperty ADD COLUMN \"Value2\" INTEGER DEFAULT 0;\nALTER TABLE HumanItemProperty ADD COLUMN \"Value3\" INTEGER DEFAULT 0;\nALTER TABLE HeroItemProperty ADD COLUMN \"Value2\" INTEGER DEFAULT 0;\nALTER TABLE HeroItemProperty ADD COLUMN \"Value3\" INTEGER DEFAULT 0;\n{SetVersionSql}",
        8 => "DROP TABLE IF EXISTS \"HumanSkillPower\";\nDROP TABLE IF EXISTS \"HeroSkillPower\";",
        9 => $"CREATE TABLE \"HumanSkillPower\" (\"HumanID\" INTEGER NOT NULL, \"SkillID\" INTEGER NOT NULL, \"HumanAttackPercent\" INTEGER DEFAULT 0, \"HumanAttackValue\" INTEGER DEFAULT 0, \"MonAttackPercent\" INTEGER DEFAULT 0, \"MonAttackValue\" INTEGER DEFAULT 0, \"DefensePercent\" INTEGER DEFAULT 0, \"DefenseValue\" INTEGER DEFAULT 0, \"RemainingTime\" INTEGER DEFAULT 0, PRIMARY KEY (\"HumanID\", \"SkillID\"));\nCREATE TABLE \"HeroSkillPower\" (\"HeroID\" INTEGER NOT NULL, \"SkillID\" INTEGER NOT NULL, \"HumanAttackPercent\" INTEGER DEFAULT 0, \"HumanAttackValue\" INTEGER DEFAULT 0, \"MonAttackPercent\" INTEGER DEFAULT 0, \"MonAttackValue\" INTEGER DEFAULT 0, \"DefensePercent\" INTEGER DEFAULT 0, \"DefenseValue\" INTEGER DEFAULT 0, \"RemainingTime\" INTEGER DEFAULT 0, PRIMARY KEY (\"HeroID\", \"SkillID\"));\n{SetVersionSql}",
        10 => $"ALTER TABLE Human ADD COLUMN \"ExtBagPageCount\" INTEGER DEFAULT 0;\nALTER TABLE Human ADD COLUMN \"ExtBagOpenItemCount\" INTEGER DEFAULT 0;\n{SetVersionSql}",
        11 => $"ALTER TABLE HumanItemFlute ADD COLUMN \"OverlapCount\" INTEGER DEFAULT 0;\nALTER TABLE HeroItemFlute ADD COLUMN \"OverlapCount\" INTEGER DEFAULT 0;\n{SetVersionSql}",
        12 => $"ALTER TABLE Human ADD COLUMN \"AddMaxWeight\" INTEGER DEFAULT 0;\n{SetVersionSql}",
        13 => $"ALTER TABLE HumanItems ADD COLUMN \"NewExpand3\" INTEGER DEFAULT 0;\nALTER TABLE HumanItems ADD COLUMN \"NewExpand4\" INTEGER DEFAULT 0;\nALTER TABLE HeroItems ADD COLUMN \"NewExpand3\" INTEGER DEFAULT 0;\nALTER TABLE HeroItems ADD COLUMN \"NewExpand4\" INTEGER DEFAULT 0;\n{SetVersionSql}",
        14 => $"ALTER TABLE HumanItemProperty ADD COLUMN \"HintModule\" INTEGER DEFAULT 0;\nALTER TABLE HeroItemProperty ADD COLUMN \"HintModule\" INTEGER DEFAULT 0;\n{SetVersionSql}",
        15 => $"ALTER TABLE Human ADD COLUMN \"IsAttackMonSavePowerRate\" INTEGER DEFAULT 0;\nALTER TABLE Human ADD COLUMN \"AttackMonPowerRate\" INTEGER DEFAULT 0;\nALTER TABLE Human ADD COLUMN \"AttackMonPowerRateTime\" INTEGER DEFAULT 0;\nALTER TABLE Hero ADD COLUMN \"IsAttackMonSavePowerRate\" INTEGER DEFAULT 0;\nALTER TABLE Hero ADD COLUMN \"AttackMonPowerRate\" INTEGER DEFAULT 0;\nALTER TABLE Hero ADD COLUMN \"AttackMonPowerRateTime\" INTEGER DEFAULT 0;\nUPDATE Human SET IsAttackMonSavePowerRate = IsSavePowerRate, AttackMonPowerRate = PowerRate, AttackMonPowerRateTime = PowerRateTime;\nUPDATE Hero SET IsAttackMonSavePowerRate = IsSavePowerRate, AttackMonPowerRate = PowerRate, AttackMonPowerRateTime = PowerRateTime;\n{SetVersionSql}",
        16 => $"CREATE TABLE \"HumanItemAddDataByte\" (\"HumanID\" INTEGER NOT NULL, \"ItemType\" INTEGER NOT NULL, \"ItemIndex\" INTEGER NOT NULL, \"ValueIndex\" INTEGER NOT NULL, \"Value\" INTEGER, PRIMARY KEY (\"HumanID\" ASC, \"ItemType\" ASC, \"ItemIndex\" ASC, \"ValueIndex\" ASC));\nCREATE TABLE \"HumanItemAddDataInt\" (\"HumanID\" INTEGER NOT NULL, \"ItemType\" INTEGER NOT NULL, \"ItemIndex\" INTEGER NOT NULL, \"ValueIndex\" INTEGER NOT NULL, \"Value\" INTEGER, PRIMARY KEY (\"HumanID\" ASC, \"ItemType\" ASC, \"ItemIndex\" ASC, \"ValueIndex\" ASC));\nCREATE TABLE \"HumanItemAddDataText\" (\"HumanID\" INTEGER NOT NULL, \"ItemType\" INTEGER NOT NULL, \"ItemIndex\" INTEGER NOT NULL, \"ValueIndex\" INTEGER NOT NULL, \"Value\" TEXT, PRIMARY KEY (\"HumanID\" ASC, \"ItemType\" ASC, \"ItemIndex\" ASC, \"ValueIndex\" ASC));\nCREATE TABLE \"HeroItemAddDataByte\" (\"HeroID\" INTEGER NOT NULL, \"ItemType\" INTEGER NOT NULL, \"ItemIndex\" INTEGER NOT NULL, \"ValueIndex\" INTEGER NOT NULL, \"Value\" INTEGER, PRIMARY KEY (\"HeroID\" ASC, \"ItemType\" ASC, \"ItemIndex\" ASC, \"ValueIndex\" ASC));\nCREATE TABLE \"HeroItemAddDataInt\" (\"HeroID\" INTEGER NOT NULL, \"ItemType\" INTEGER NOT NULL, \"ItemIndex\" INTEGER NOT NULL, \"ValueIndex\" INTEGER NOT NULL, \"Value\" INTEGER, PRIMARY KEY (\"HeroID\" ASC, \"ItemType\" ASC, \"ItemIndex\" ASC, \"ValueIndex\" ASC));\nCREATE TABLE \"HeroItemAddDataText\" (\"HeroID\" INTEGER NOT NULL, \"ItemType\" INTEGER NOT NULL, \"ItemIndex\" INTEGER NOT NULL, \"ValueIndex\" INTEGER NOT NULL, \"Value\" TEXT, PRIMARY KEY (\"HeroID\" ASC, \"ItemType\" ASC, \"ItemIndex\" ASC, \"ValueIndex\" ASC));\n{SetVersionSql}",
        17 => $"CREATE TABLE \"HumanVariableZ\" (\"HumanID\" INTEGER NOT NULL, \"Index\" INTEGER NOT NULL, \"Value\" TEXT DEFAULT 0, PRIMARY KEY (\"HumanID\" ASC, \"Index\" ASC), CONSTRAINT \"fk_HumanID\" FOREIGN KEY (\"HumanID\") REFERENCES \"Human\" (\"HumanID\") ON DELETE SET NULL);\n{SetVersionSql}",
        18 => $"CREATE TABLE \"HumanMoney\" (\"HumanID\" INTEGER NOT NULL, \"MoneyName\" TEXT, \"Value\" INTEGER DEFAULT 0, CONSTRAINT \"fk_HumanID\" FOREIGN KEY (\"HumanID\") REFERENCES \"Human\" (\"HumanID\") ON DELETE SET NULL);\n{SetVersionSql}",
        _ => null
    };

    private const string SetVersionSql = "REPLACE INTO db_constant(ConstName, ConstValue) VALUES ('version', 20220219);";

    private void ApplyRuntimePragmas()
    {
        Execute(_options.FastSave ? "PRAGMA synchronous = OFF;" : "PRAGMA synchronous = NORMAL;");
        Execute("PRAGMA cache_size = 8000;");
        Execute("PRAGMA temp_store = MEMORY;");
    }

    public void BeginTransaction()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_transaction is not null) throw new InvalidOperationException("A role DB transaction is already active.");
            _transaction = Connection.BeginTransaction();
        }
    }

    public void Commit()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            var transaction = _transaction ?? throw new InvalidOperationException("No role DB transaction is active.");
            transaction.Commit();
            _transaction = null;
            transaction.Dispose();
        }
    }

    public void RollBack()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            var transaction = _transaction ?? throw new InvalidOperationException("No role DB transaction is active.");
            _transaction = null;
            try { transaction.Rollback(); }
            finally { transaction.Dispose(); }
        }
    }

    private void Execute(string sql)
    {
        using var command = Connection.CreateCommand();
        command.CommandText = sql;
        if (_transaction is not null) command.Transaction = _transaction;
        command.ExecuteNonQuery();
    }

    private bool TableExists(string tableName)
    {
        using var command = Connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = @name;";
        AddParameter(command, "@name", tableName);
        return command.ExecuteScalar() is not null and not DBNull;
    }

    private HashSet<string> GetColumnNames(string tableName)
    {
        using var command = Connection.CreateCommand();
        command.CommandText = $"SELECT * FROM \"{tableName.Replace("\"", "\"\"")}\" LIMIT 0;";
        using var reader = command.ExecuteReader();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < reader.FieldCount; i++) names.Add(reader.GetName(i));
        return names;
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private void Log(Exception exception) => _options.LogMessage?.Invoke(exception.Message);

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(SqliteRoleDatabase));
    }

    public void Final()
    {
        lock (_sync)
        {
            if (_connection is null) return;
            _options.FinalizeRoleStores?.Invoke(_connection);
            if (_transaction is not null)
            {
                try { RollBack(); } catch { _transaction?.Dispose(); _transaction = null; }
            }
            _connection.Dispose();
            _connection = null;
            _initialized = false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        Final();
        _disposed = true;
    }

    // SQL generated directly from the Delphi expressions to retain the historical
    // table/column lists used when an old DB has no db_constant schema marker.
    private const string LegacyHumanHeroMigrationSql = "ALTER TABLE \"main\".\"Human\" RENAME TO \"_Human_old_20170420\";\r\nDROP INDEX \"main\".\"idx_Account\";\r\nDROP INDEX \"main\".\"idx_HumanName\";\r\nCREATE TABLE \"main\".\"Human\" (\r\n\t\"HumanID\" INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL,\r\n\t\"Account\" TEXT (10) NOT NULL COLLATE NOCASE,\r\n\t\"HumanName\" TEXT (14) NOT NULL COLLATE NOCASE,\r\n\t\"IsDelete\" INTEGER,\r\n\t\"IsSelect\" INTEGER,\r\n\t\"CreateDate\" INTEGER,\r\n\t\"LoginDate\" INTEGER,\r\n\t\"Sex\" INTEGER,\r\n\t\"Job\" INTEGER,\r\n\t\"Hair\" INTEGER,\r\n\t\"Dir\" INTEGER,\r\n\t\"Level\" INTEGER DEFAULT 0,\r\n\t\"ReLevel\" INTEGER DEFAULT 0,\r\n\t\"Map\" TEXT (30),\r\n\t\"X\" INTEGER,\r\n\t\"Y\" INTEGER,\r\n\t\"HomeMap\" TEXT (30),\r\n\t\"HomeX\" INTEGER,\r\n\t\"HomeY\" INTEGER,\r\n\t\"AttackMode\" INTEGER,\r\n\t\"StoragePassword\" TEXT (7),\r\n\t\"CreditPoint\" INTEGER,\r\n\t\"Gold\" INTEGER,\r\n\t\"GameGold\" INTEGER,\r\n\t\"GamePoint\" INTEGER,\r\n\t\"GameDiamond\" INTEGER,\r\n\t\"GameGird\" INTEGER,\r\n\t\"GameGoldEx\" INTEGER,\r\n\t\"GameGlory\" INTEGER,\r\n\t\"PKPoint\" INTEGER,\r\n\t\"MasterName\" TEXT (14),\r\n\t\"MasterCount\" INTEGER,\r\n\t\"MarryCount\" INTEGER,\r\n\t\"DearName\" TEXT (14),\r\n\t\"IncHP\" INTEGER,\r\n\t\"IncMP\" INTEGER,\r\n\t\"IncHP2\" INTEGER,\r\n\t\"FightZoneDieCount\" INTEGER,\r\n\t\"BodyLuck\" REAL,\r\n\t\"Contribution\" INTEGER,\r\n\t\"HungerStatus\" INTEGER,\r\n\t\"KickCount\" INTEGER,\r\n\t\"IsLockLogin\" INTEGER,\r\n\t\"IsAllowGroup\" INTEGER,\r\n\t\"IsAllowGroupRecall\" INTEGER,\r\n\t\"GroupRecallTime\" INTEGER,\r\n\t\"IsAllowGuildReCall\" INTEGER,\r\n\t\"IsDisableTrading\" INTEGER,\r\n\t\"IsDisableInviteHorseRiding\" INTEGER,\r\n\t\"IsGameGoldTrading\" INTEGER,\r\n\t\"IsNewServer\" INTEGER,\r\n\t\"IsFilterGlobalDropItemMsg\" INTEGER,\r\n\t\"IsFilterGlobalCenterMsg\" INTEGER,\r\n\t\"IsFilterGolbalSendMsg\" INTEGER,\r\n\t\"IsFixedHero\" INTEGER,\r\n\t\"IsStorageHero\" INTEGER,\r\n\t\"IsStorageDeputyHero\" INTEGER,\r\n\t\"HeroName\" TEXT,\r\n\t\"DeputyHeroName\" TEXT,\r\n\t\"DeputyHeroJob\" INTEGER,\r\n\t\"Nation\" INTEGER,\r\n\t\"NationCredit\" INTEGER,\r\n\t\"RevivalTime\" INTEGER,\r\n\t\"InfinityStorageExtCount\" INTEGER,\r\n\t\"IsSaveKillMonExpRate\" INTEGER,\r\n\t\"KillMonExpRate\" INTEGER,\r\n\t\"KillMonExpRateTime\" INTEGER,\r\n\t\"IsSavePowerRate\" INTEGER,\r\n\t\"PowerRate\" INTEGER,\r\n\t\"PowerRateTime\" INTEGER,\r\n\t\"IsAttackMonSavePowerRate\" INTEGER,\r\n\t\"AttackMonPowerRate\" INTEGER,\r\n\t\"AttackMonPowerRateTime\" INTEGER,\r\n\t\"IsSaveKillMonBurstRate\" INTEGER,\r\n\t\"KillMonBurstRate\" INTEGER,\r\n\t\"KillMonBurstRateTime\" INTEGER,\r\n\t\"FBCreateTime\" INTEGER,\r\n\t\"PayMentPoint\" INTEGER,\r\n\t\"MemberType\" INTEGER DEFAULT 0,\r\n\t\"MemberLevel\" INTEGER DEFAULT 0,\r\n\t\"IsMaster\" INTEGER,\r\n\t\"JewelryBoxStatus\" INTEGER,\r\n\t\"IsShowFashion\" INTEGER,\r\n\t\"IsShowGodBless\" INTEGER,\r\n\t\"ActiveFengHao\" INTEGER,\r\n\t\"IsOpenStorage1\" INTEGER,\r\n\t\"IsOpenStorage2\" INTEGER,\r\n\t\"IsOpenStorage3\" INTEGER,\r\n\t\"ExtBagPageCount\" INTEGER DEFAULT 0,\r\n\t\"ExtBagOpenItemCount\" INTEGER DEFAULT 0,\r\n\t\"AddMaxWeight\" INTEGER DEFAULT 0,\r\n\t\"HighLevelKillMonFixExpTimeLeft\" INTEGER,\r\n \"MobileNumber\"  TEXT(20) COLLATE NOCASE ,\r\n \"IsMobileBind\"  INTEGER,\r\n \"MobileVerifyCode\"  TEXT(8) COLLATE NOCASE ,\r\n \"MobileSendTick\"  INTEGER,\r\n \"MobileResendCount\"  INTEGER,\r\n\tCONSTRAINT \"uk_HumanName\" UNIQUE (\"HumanName\" ASC)\r\n);\r\nINSERT INTO \"main\".\"Human\" (\r\n\t\"HumanID\",\r\n\t\"Account\",\r\n\t\"HumanName\",\r\n\t\"IsDelete\",\r\n\t\"IsSelect\",\r\n\t\"CreateDate\",\r\n\t\"LoginDate\",\r\n\t\"Sex\",\r\n\t\"Job\",\r\n\t\"Hair\",\r\n\t\"Dir\",\r\n\t\"Level\",\r\n\t\"ReLevel\",\r\n\t\"Map\",\r\n\t\"X\",\r\n\t\"Y\",\r\n\t\"HomeMap\",\r\n\t\"HomeX\",\r\n\t\"HomeY\",\r\n\t\"AttackMode\",\r\n\t\"StoragePassword\",\r\n\t\"CreditPoint\",\r\n\t\"Gold\",\r\n\t\"GameGold\",\r\n\t\"GamePoint\",\r\n\t\"GameDiamond\",\r\n\t\"GameGird\",\r\n\t\"GameGoldEx\",\r\n\t\"GameGlory\",\r\n\t\"PKPoint\",\r\n\t\"PayMentPoint\",\r\n\t\"IsMaster\",\r\n\t\"MasterName\",\r\n\t\"MasterCount\",\r\n\t\"MarryCount\",\r\n\t\"DearName\",\r\n\t\"IncHP\",\r\n\t\"IncMP\",\r\n\t\"IncHP2\",\r\n\t\"FightZoneDieCount\",\r\n\t\"BodyLuck\",\r\n\t\"Contribution\",\r\n\t\"HungerStatus\",\r\n\t\"KickCount\",\r\n\t\"IsLockLogin\",\r\n\t\"IsAllowGroup\",\r\n\t\"IsAllowGroupRecall\",\r\n\t\"GroupRecallTime\",\r\n\t\"IsAllowGuildReCall\",\r\n\t\"IsDisableTrading\",\r\n\t\"IsDisableInviteHorseRiding\",\r\n\t\"IsGameGoldTrading\",\r\n\t\"IsNewServer\",\r\n\t\"IsFilterGlobalDropItemMsg\",\r\n\t\"IsFilterGlobalCenterMsg\",\r\n\t\"IsFilterGolbalSendMsg\",\r\n\t\"IsFixedHero\",\r\n\t\"IsStorageHero\",\r\n\t\"IsStorageDeputyHero\",\r\n\t\"HeroName\",\r\n\t\"DeputyHeroName\",\r\n\t\"DeputyHeroJob\",\r\n\t\"Nation\",\r\n\t\"NationCredit\",\r\n\t\"RevivalTime\",\r\n\t\"InfinityStorageExtCount\",\r\n\t\"IsSaveKillMonExpRate\",\r\n\t\"KillMonExpRate\",\r\n\t\"KillMonExpRateTime\",\r\n\t\"IsSavePowerRate\",\r\n\t\"PowerRate\",\r\n\t\"PowerRateTime\",\r\n\t\"IsAttackMonSavePowerRate\",\r\n\t\"AttackMonPowerRate\",\r\n\t\"AttackMonPowerRateTime\",\r\n\t\"IsSaveKillMonBurstRate\",\r\n\t\"KillMonBurstRate\",\r\n\t\"KillMonBurstRateTime\",\r\n\t\"FBCreateTime\",\r\n\t\"JewelryBoxStatus\",\r\n\t\"IsShowFashion\",\r\n\t\"IsShowGodBless\",\r\n\t\"ActiveFengHao\",\r\n\t\"HighLevelKillMonFixExpTimeLeft\" \r\n) SELECT\r\n\t\"HumanID\",\r\n\t\"Account\",\r\n\t\"HumanName\",\r\n\t\"IsDelete\",\r\n\t\"IsSelect\",\r\n\t\"CreateDate\",\r\n\t\"LoginDate\",\r\n\t\"Sex\",\r\n\t\"Job\",\r\n\t\"Hair\",\r\n\t\"Dir\",\r\n\t\"Level\",\r\n\t\"ReLevel\",\r\n\t\"Map\",\r\n\t\"X\",\r\n\t\"Y\",\r\n\t\"HomeMap\",\r\n\t\"HomeX\",\r\n\t\"HomeY\",\r\n\t\"AttackMode\",\r\n\t\"StoragePassword\",\r\n\t\"CreditPoint\",\r\n\t\"Gold\",\r\n\t\"GameGold\",\r\n\t\"GamePoint\",\r\n\t\"GameDiamond\",\r\n\t\"GameGird\",\r\n\t\"GameGoldEx\",\r\n\t\"GameGlory\",\r\n\t\"PKPoint\",\r\n\t\"PayMentPoint\",\r\n\t\"IsMaster\",\r\n\t\"MasterName\",\r\n\t\"MasterCount\",\r\n\t\"MarryCount\",\r\n\t\"DearName\",\r\n\t\"IncHP\",\r\n\t\"IncMP\",\r\n\t\"IncHP2\",\r\n\t\"FightZoneDieCount\",\r\n\t\"BodyLuck\",\r\n\t\"Contribution\",\r\n\t\"HungerStatus\",\r\n\t\"KickCount\",\r\n\t\"IsLockLogin\",\r\n\t\"IsAllowGroup\",\r\n\t\"IsAllowGroupRecall\",\r\n\t\"GroupRecallTime\",\r\n\t\"IsAllowGuildReCall\",\r\n\t\"IsDisableTrading\",\r\n\t\"IsDisableInviteHorseRiding\",\r\n\t\"IsGameGoldTrading\",\r\n\t\"IsNewServer\",\r\n\t\"IsFilterGlobalDropItemMsg\",\r\n\t\"IsFilterGlobalCenterMsg\",\r\n\t\"IsFilterGolbalSendMsg\",\r\n\t\"IsFixedHero\",\r\n\t\"IsStorageHero\",\r\n\t\"IsStorageDeputyHero\",\r\n\t\"HeroName\",\r\n\t\"DeputyHeroName\",\r\n\t\"DeputyHeroJob\",\r\n\t\"Nation\",\r\n\t\"NationCredit\",\r\n\t\"RevivalTime\",\r\n\t\"InfinityStorageExtCount\",\r\n\t\"IsSaveKillMonExpRate\",\r\n\t\"KillMonExpRate\",\r\n\t\"KillMonExpRateTime\",\r\n\t\"IsSavePowerRate\",\r\n\t\"PowerRate\",\r\n\t\"PowerRateTime\",\r\n\t\"IsSavePowerRate\",\r\n\t\"PowerRate\",\r\n\t\"PowerRateTime\",\r\n\t\"IsSaveKillMonBurstRate\",\r\n\t\"KillMonBurstRate\",\r\n\t\"KillMonBurstRateTime\",\r\n\t\"FBCreateTime\",\r\n\t\"JewelryBoxStatus\",\r\n\t\"IsShowFashion\",\r\n\t\"IsShowGodBless\",\r\n\t\"ActiveFengHao\",\r\n\t\"HighLevelKillMonFixExpTimeLeft\" \r\nFROM \"_Human_old_20170420\";\r\nCREATE INDEX \"main\".\"idx_Account\" ON \"Human\" (\"Account\" ASC);\r\nCREATE INDEX \"main\".\"idx_HumanName\" ON \"Human\" (\"HumanName\" ASC);\r\nUPDATE \"sqlite_sequence\"\r\nSET seq = (SELECT HumanID + 1 FROM human ORDER BY HumanID desc LIMIT 1)\r\nWHERE name = \"Human\";\r\nDROP TABLE _Human_old_20170420;\r\n----------------------------------------------------------------------------------------------------\r\nALTER TABLE \"main\".\"Hero\" RENAME TO \"_Hero_old_20170420\";\r\nDROP INDEX \"main\".\"idx_HeroName\";\r\nCREATE TABLE \"main\".\"Hero\" (\r\n\t\"HeroID\" INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL,\r\n\t\"HumanID\" INTEGER NOT NULL,\r\n\t\"HeroName\" TEXT (14) NOT NULL COLLATE NOCASE,\r\n\t\"IsDelete\" INTEGER,\r\n\t\"CreateDate\" INTEGER,\r\n\t\"Sex\" INTEGER,\r\n\t\"Job\" INTEGER,\r\n\t\"Hair\" INTEGER,\r\n\t\"Status\" INTEGER,\r\n\t\"Dir\" INTEGER,\r\n\t\"Level\" INTEGER,\r\n\t\"ReLevel\" INTEGER,\r\n \"LoyalPoint\"  REAL, \r\n\t\"Map\" TEXT (30),\r\n\t\"X\" INTEGER,\r\n\t\"Y\" INTEGER,\r\n\t\"HomeMap\" TEXT (30),\r\n\t\"HomeX\" INTEGER,\r\n\t\"HomeY\" INTEGER,\r\n\t\"AttackMode\" INTEGER,\r\n\t\"CreditPoint\" INTEGER,\r\n\t\"PKPoint\" INTEGER,\r\n\t\"IncHP\" INTEGER,\r\n\t\"IncMP\" INTEGER,\r\n\t\"IncHP2\" INTEGER,\r\n\t\"FightZoneDieCount\" INTEGER,\r\n\t\"BodyLuck\" REAL,\r\n\t\"HungerStatus\" INTEGER,\r\n\t\"RevivalTime\" INTEGER,\r\n\t\"IsSaveKillMonExpRate\" INTEGER,\r\n\t\"KillMonExpRate\" INTEGER,\r\n\t\"KillMonExpRateTime\" INTEGER,\r\n\t\"IsSavePowerRate\" INTEGER,\r\n\t\"PowerRate\" INTEGER,\r\n\t\"PowerRateTime\" INTEGER,\r\n\t\"IsAttackMonSavePowerRate\" INTEGER,\r\n\t\"AttackMonPowerRate\" INTEGER,\r\n\t\"AttackMonPowerRateTime\" INTEGER,\r\n\t\"IsSaveKillMonBurstRate\" INTEGER,\r\n\t\"KillMonBurstRate\" INTEGER,\r\n\t\"KillMonBurstRateTime\" INTEGER,\r\n\t\"JewelryBoxStatus\" INTEGER,\r\n\t\"IsShowFashion\" INTEGER,\r\n\t\"IsShowGodBless\" INTEGER,\r\n\t\"ActiveFengHao\" INTEGER,\r\n\tCONSTRAINT \"fk_HuamID\" FOREIGN KEY (\"HumanID\") REFERENCES \"Human\" (\"HumanID\") ON DELETE SET NULL,\r\n\tCONSTRAINT \"uk_HeroName\" UNIQUE (\"HeroName\" ASC)\r\n);\r\nINSERT INTO \"main\".\"Hero\" (\r\n\t\"HeroID\",\r\n\t\"HumanID\",\r\n\t\"HeroName\",\r\n\t\"IsDelete\",\r\n\t\"CreateDate\",\r\n\t\"Sex\",\r\n\t\"Job\",\r\n\t\"Hair\",\r\n\t\"Status\",\r\n\t\"Dir\",\r\n\t\"Level\",\r\n\t\"ReLevel\",\r\n\t\"Map\",\r\n\t\"X\",\r\n\t\"Y\",\r\n\t\"HomeMap\",\r\n\t\"HomeX\",\r\n\t\"HomeY\",\r\n\t\"AttackMode\",\r\n\t\"CreditPoint\",\r\n\t\"PKPoint\",\r\n\t\"IncHP\",\r\n\t\"IncMP\",\r\n\t\"IncHP2\",\r\n\t\"FightZoneDieCount\",\r\n\t\"BodyLuck\",\r\n\t\"HungerStatus\",\r\n\t\"RevivalTime\",\r\n\t\"IsSaveKillMonExpRate\",\r\n\t\"KillMonExpRate\",\r\n\t\"KillMonExpRateTime\",\r\n\t\"IsSavePowerRate\",\r\n\t\"PowerRate\",\r\n\t\"PowerRateTime\",\r\n\t\"IsAttackMonSavePowerRate\",\r\n\t\"AttackMonPowerRate\",\r\n\t\"AttackMonPowerRateTime\",\r\n\t\"IsSaveKillMonBurstRate\",\r\n\t\"KillMonBurstRate\",\r\n\t\"KillMonBurstRateTime\",\r\n\t\"JewelryBoxStatus\",\r\n\t\"IsShowFashion\",\r\n\t\"IsShowGodBless\",\r\n\t\"ActiveFengHao\"\r\n) SELECT\r\n\t\"HeroID\",\r\n\t\"HumanID\",\r\n\t\"HeroName\",\r\n\t\"IsDelete\",\r\n\t\"CreateDate\",\r\n\t\"Sex\",\r\n\t\"Job\",\r\n\t\"Hair\",\r\n\t\"Status\",\r\n\t\"Dir\",\r\n\t\"Level\",\r\n\t\"ReLevel\",\r\n\t\"Map\",\r\n\t\"X\",\r\n\t\"Y\",\r\n\t\"HomeMap\",\r\n\t\"HomeX\",\r\n\t\"HomeY\",\r\n\t\"AttackMode\",\r\n\t\"CreditPoint\",\r\n\t\"PKPoint\",\r\n\t\"IncHP\",\r\n\t\"IncMP\",\r\n\t\"IncHP2\",\r\n\t\"FightZoneDieCount\",\r\n\t\"BodyLuck\",\r\n\t\"HungerStatus\",\r\n\t\"RevivalTime\",\r\n\t\"IsSaveKillMonExpRate\",\r\n\t\"KillMonExpRate\",\r\n\t\"KillMonExpRateTime\",\r\n\t\"IsSavePowerRate\",\r\n\t\"PowerRate\",\r\n\t\"PowerRateTime\",\r\n\t\"IsSavePowerRate\",\r\n\t\"PowerRate\",\r\n\t\"PowerRateTime\",\r\n\t\"IsSaveKillMonBurstRate\",\r\n\t\"KillMonBurstRate\",\r\n\t\"KillMonBurstRateTime\",\r\n\t\"JewelryBoxStatus\",\r\n\t\"IsShowFashion\",\r\n\t\"IsShowGodBless\",\r\n\t\"ActiveFengHao\"\r\nFROM \"_Hero_old_20170420\";\r\nCREATE INDEX \"main\".\"idx_HeroName\" ON \"Hero\" (\"HeroName\" ASC);\r\nUPDATE \"sqlite_sequence\"\r\nSET seq = (SELECT HEROID + 1 FROM HERO ORDER BY HEROID desc LIMIT 1)\r\nWHERE\tname = \"Hero\";\r\nDROP TABLE _Hero_old_20170420;CREATE TABLE IF NOT EXISTS \"db_constant\" (\r\n\"ConstName\"  TEXT(30) NOT NULL COLLATE NOCASE ,\r\n\"ConstValue\"  INTEGER,\r\nPRIMARY KEY (\"ConstName\")\r\n);\r\nREPLACE INTO db_constant(ConstName, ConstValue) values (\"version\", 20220219);";
    private const string LegacyHeroBodyLuckMigrationSql = "ALTER TABLE \"main\".\"Hero\" RENAME TO \"_Hero_old_20170504\";\r\nDROP INDEX \"main\".\"idx_HeroName\";\r\nCREATE TABLE \"main\".\"Hero\" (\r\n\t\"HeroID\" INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL,\r\n\t\"HumanID\" INTEGER NOT NULL,\r\n\t\"HeroName\" TEXT (14) NOT NULL COLLATE NOCASE,\r\n\t\"IsDelete\" INTEGER,\r\n\t\"CreateDate\" INTEGER,\r\n\t\"Sex\" INTEGER,\r\n\t\"Job\" INTEGER,\r\n\t\"Hair\" INTEGER,\r\n\t\"Status\" INTEGER,\r\n\t\"Dir\" INTEGER,\r\n\t\"Level\" INTEGER,\r\n\t\"ReLevel\" INTEGER,\r\n \"LoyalPoint\"  REAL, \r\n\t\"Map\" TEXT (30),\r\n\t\"X\" INTEGER,\r\n\t\"Y\" INTEGER,\r\n\t\"HomeMap\" TEXT (30),\r\n\t\"HomeX\" INTEGER,\r\n\t\"HomeY\" INTEGER,\r\n\t\"AttackMode\" INTEGER,\r\n\t\"CreditPoint\" INTEGER,\r\n\t\"PKPoint\" INTEGER,\r\n\t\"IncHP\" INTEGER,\r\n\t\"IncMP\" INTEGER,\r\n\t\"IncHP2\" INTEGER,\r\n\t\"FightZoneDieCount\" INTEGER,\r\n\t\"BodyLuck\" REAL,\r\n\t\"HungerStatus\" INTEGER,\r\n\t\"RevivalTime\" INTEGER,\r\n\t\"IsSaveKillMonExpRate\" INTEGER,\r\n\t\"KillMonExpRate\" INTEGER,\r\n\t\"KillMonExpRateTime\" INTEGER,\r\n\t\"IsSavePowerRate\" INTEGER,\r\n\t\"PowerRate\" INTEGER,\r\n\t\"PowerRateTime\" INTEGER,\r\n\t\"IsSaveKillMonBurstRate\" INTEGER,\r\n\t\"KillMonBurstRate\" INTEGER,\r\n\t\"KillMonBurstRateTime\" INTEGER,\r\n\t\"JewelryBoxStatus\" INTEGER,\r\n\t\"IsShowFashion\" INTEGER,\r\n\t\"IsShowGodBless\" INTEGER,\r\n\t\"ActiveFengHao\" INTEGER,\r\n\tCONSTRAINT \"fk_HuamID\" FOREIGN KEY (\"HumanID\") REFERENCES \"Human\" (\"HumanID\") ON DELETE SET NULL,\r\n\tCONSTRAINT \"uk_HeroName\" UNIQUE (\"HeroName\" ASC)\r\n);\r\nINSERT INTO \"main\".\"Hero\" (\r\n\t\"HeroID\",\r\n\t\"HumanID\",\r\n\t\"HeroName\",\r\n\t\"IsDelete\",\r\n\t\"CreateDate\",\r\n\t\"Sex\",\r\n\t\"Job\",\r\n\t\"Hair\",\r\n\t\"Status\",\r\n\t\"Dir\",\r\n\t\"Level\",\r\n\t\"ReLevel\",\r\n\t\"Map\",\r\n\t\"X\",\r\n\t\"Y\",\r\n\t\"HomeMap\",\r\n\t\"HomeX\",\r\n\t\"HomeY\",\r\n\t\"AttackMode\",\r\n\t\"CreditPoint\",\r\n\t\"PKPoint\",\r\n\t\"IncHP\",\r\n\t\"IncMP\",\r\n\t\"IncHP2\",\r\n\t\"FightZoneDieCount\",\r\n\t\"BodyLuck\",\r\n\t\"HungerStatus\",\r\n\t\"RevivalTime\",\r\n\t\"IsSaveKillMonExpRate\",\r\n\t\"KillMonExpRate\",\r\n\t\"KillMonExpRateTime\",\r\n\t\"IsSavePowerRate\",\r\n\t\"PowerRate\",\r\n\t\"PowerRateTime\",\r\n\t\"IsSaveKillMonBurstRate\",\r\n\t\"KillMonBurstRate\",\r\n\t\"KillMonBurstRateTime\",\r\n\t\"JewelryBoxStatus\",\r\n\t\"IsShowFashion\",\r\n\t\"IsShowGodBless\",\r\n\t\"ActiveFengHao\"\r\n) SELECT\r\n\t\"HeroID\",\r\n\t\"HumanID\",\r\n\t\"HeroName\",\r\n\t\"IsDelete\",\r\n\t\"CreateDate\",\r\n\t\"Sex\",\r\n\t\"Job\",\r\n\t\"Hair\",\r\n\t\"Status\",\r\n\t\"Dir\",\r\n\t\"Level\",\r\n\t\"ReLevel\",\r\n\t\"Map\",\r\n\t\"X\",\r\n\t\"Y\",\r\n\t\"HomeMap\",\r\n\t\"HomeX\",\r\n\t\"HomeY\",\r\n\t\"AttackMode\",\r\n\t\"CreditPoint\",\r\n\t\"PKPoint\",\r\n\t\"IncHP\",\r\n\t\"IncMP\",\r\n\t\"IncHP2\",\r\n\t\"FightZoneDieCount\",\r\n\t\"BodyLuck\",\r\n\t\"HungerStatus\",\r\n\t\"RevivalTime\",\r\n\t\"IsSaveKillMonExpRate\",\r\n\t\"KillMonExpRate\",\r\n\t\"KillMonExpRateTime\",\r\n\t\"IsSavePowerRate\",\r\n\t\"PowerRate\",\r\n\t\"PowerRateTime\",\r\n\t\"IsSaveKillMonBurstRate\",\r\n\t\"KillMonBurstRate\",\r\n\t\"KillMonBurstRateTime\",\r\n\t\"JewelryBoxStatus\",\r\n\t\"IsShowFashion\",\r\n\t\"IsShowGodBless\",\r\n\t\"ActiveFengHao\"\r\nFROM \"_Hero_old_20170504\";\r\nCREATE INDEX \"main\".\"idx_HeroName\" ON \"Hero\" (\"HeroName\" ASC);\r\nUPDATE \"sqlite_sequence\"\r\nSET seq = (SELECT HEROID + 1 FROM HERO ORDER BY HEROID desc LIMIT 1)\r\nWHERE\tname = \"Hero\";\r\nDROP TABLE _Hero_old_20170504;CREATE TABLE IF NOT EXISTS \"db_constant\" (\r\n\"ConstName\"  TEXT(30) NOT NULL COLLATE NOCASE ,\r\n\"ConstValue\"  INTEGER,\r\nPRIMARY KEY (\"ConstName\")\r\n);\r\nALTER TABLE Human ADD COLUMN \"IsOpenStorage1\" INTEGER;\r\nALTER TABLE Human ADD COLUMN \"IsOpenStorage2\" INTEGER;\r\nALTER TABLE Human ADD COLUMN \"IsOpenStorage3\" INTEGER;\r\nALTER TABLE Human ADD COLUMN \"MemberType\" INTEGER DEFAULT 0;\r\nALTER TABLE Human ADD COLUMN \"MemberLevel\" INTEGER DEFAULT 0;\r\nREPLACE INTO db_constant(ConstName, ConstValue) values (\"version\", 20220219);";
}
