using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.DBServer;

public sealed record MySqlRoleDatabaseOptions(
    string Server,
    string User,
    string Password,
    string Database,
    ushort Port,
    int CurrentSchemaVersion = 20220219,
    TimeSpan? KeepAliveInterval = null);

public sealed record MySqlRoleSearchResult(
    string Account, string RoleName, int IsDelete, int Sex, int Job, uint Level, bool IsHero = false);
public sealed record MySqlHumanBaseInfo(int Sex, int Job, int Level, int LastLogin);
public sealed record MySqlHumanHeroNames(string HeroName, string DeputyHeroName);

/// <summary>
/// Provider-neutral ADO.NET connection and transaction layer for the former
/// DBServer/MySqlRoleDB.pas. The schema SQL remains MySQL-compatible SQL.
/// The large Delphi THumData/THeroData multi-table codecs are not guessed here;
/// full character load/save still needs the provider-independent data mapper wired
/// to the host's packed-record port.
/// </summary>
public sealed class MySqlRoleDatabase : IDisposable
{
    public const int LatestSchemaVersion = 20220219;
    private readonly DbConnection _connection;
    private readonly object _sync = new();
    private readonly TimeSpan _keepAliveInterval;
    private long _lastRequestTimestamp;
    private bool _disposed;
    private DbTransaction? _transaction;

    public MySqlRoleDatabase(MySqlRoleDatabaseOptions options, Func<MySqlRoleDatabaseOptions, DbConnection> connectionFactory)
    {
        Options = options ?? throw new ArgumentNullException(nameof(options));
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connection = connectionFactory(options) ?? throw new InvalidOperationException("Connection factory returned null.");
        _keepAliveInterval = options.KeepAliveInterval ?? TimeSpan.FromMinutes(10);
        _lastRequestTimestamp = Stopwatch.GetTimestamp();
    }

    public MySqlRoleDatabaseOptions Options { get; }
    public DbConnection Connection => _connection;
    public bool IsConnected => _connection.State == ConnectionState.Open;
    public bool HasActiveTransaction => _transaction is not null;
    public List<Exception> MigrationErrors { get; } = new();

    public void Initialize()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_connection.State != ConnectionState.Open) _connection.Open();
            ExecuteNonQueryCore("SET NAMES utf8", Array.Empty<object?>());
            object? rawVersion = ExecuteScalarCore("select ConstValue from db_constant where ConstName = ?;", "role_version");
            int version = ToInt32(rawVersion, 0);
            RunUpgradeChain(version);
            Touch();
        }
    }

    public DbCommand CreateCommand(string sql, params object?[] values)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(sql);
        ArgumentNullException.ThrowIfNull(values);
        var command = _connection.CreateCommand();
        command.CommandText = RewritePositionalParameters(sql, values.Length);
        command.Transaction = _transaction;
        for (int i = 0; i < values.Length; i++)
        {
            DbParameter parameter = command.CreateParameter();
            parameter.ParameterName = "@p" + i.ToString(CultureInfo.InvariantCulture);
            parameter.Value = values[i] ?? DBNull.Value;
            if (values[i] is bool boolean) parameter.Value = boolean ? 1 : 0;
            command.Parameters.Add(parameter);
        }
        return command;
    }

    public int ExecuteNonQuery(string sql, params object?[] values)
    {
        lock (_sync) { ThrowIfDisposed(); return ExecuteNonQueryCore(sql, values); }
    }

    public object? ExecuteScalar(string sql, params object?[] values)
    {
        lock (_sync) { ThrowIfDisposed(); return ExecuteScalarCore(sql, values); }
    }

    public List<T> Query<T>(string sql, Func<DbDataReader, T> map, params object?[] values)
    {
        ArgumentNullException.ThrowIfNull(map);
        lock (_sync)
        {
            ThrowIfDisposed();
            using DbCommand command = CreateCommand(sql, values);
            using DbDataReader reader = command.ExecuteReader();
            Touch();
            var result = new List<T>();
            while (reader.Read()) result.Add(map(reader));
            return result;
        }
    }

    public void BeginTransaction()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_transaction is not null) throw new InvalidOperationException("A role database transaction is already active.");
            _transaction = _connection.BeginTransaction();
            Touch();
        }
    }

    public void Commit()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            DbTransaction tx = _transaction ?? throw new InvalidOperationException("No role database transaction is active.");
            try { tx.Commit(); }
            finally { _transaction = null; tx.Dispose(); Touch(); }
        }
    }

    public void RollBack()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            DbTransaction? tx = _transaction;
            if (tx is null) return;
            try { tx.Rollback(); }
            finally { _transaction = null; tx.Dispose(); Touch(); }
        }
    }

    /// <summary>Runs the caller's sequence atomically and rolls back before rethrowing failures.</summary>
    public T InTransaction<T>(Func<MySqlRoleDatabase, T> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        lock (_sync)
        {
            BeginTransaction();
            try
            {
                T result = operation(this);
                Commit();
                return result;
            }
            catch
            {
                if (_transaction is not null) RollBack();
                throw;
            }
        }
    }

    public void Run()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_connection.State == ConnectionState.Open && Stopwatch.GetElapsedTime(_lastRequestTimestamp) >= _keepAliveInterval)
                ExecuteNonQueryCore("select 1", Array.Empty<object?>());
        }
    }

    public MySqlHumanRepository Humans => new(this);
    public MySqlHeroRepository Heroes => new(this);

    internal object? Scalar(string sql, params object?[] values) => ExecuteScalar(sql, values);
    internal int Execute(string sql, params object?[] values) => ExecuteNonQuery(sql, values);
    internal List<T> Read<T>(string sql, Func<DbDataReader, T> map, params object?[] values) => Query(sql, map, values);

    private int ExecuteNonQueryCore(string sql, params object?[] values)
    {
        using DbCommand command = CreateCommand(sql, values);
        int affected = command.ExecuteNonQuery();
        Touch();
        return affected;
    }

    private object? ExecuteScalarCore(string sql, params object?[] values)
    {
        using DbCommand command = CreateCommand(sql, values);
        object? value = command.ExecuteScalar();
        Touch();
        return value is DBNull ? null : value;
    }

    private void RunUpgradeChain(int version)
    {
        IEnumerable<int> steps = version switch
        {
            20180719 => [1, 3, 4, 5, 6, 7, 8, 9, 10],
            20190314 => [3, 4, 5, 6, 7, 8, 9, 10],
            20190318 => [2, 3, 4, 5, 6, 7, 8, 9, 10],
            20190319 => [4, 5, 6, 7, 8, 9, 10],
            20190512 => [5, 6, 7, 8, 9, 10],
            20190606 => [6, 7, 8, 9, 10],
            20190802 => [7, 8, 9, 10],
            20190928 => [8, 9, 10],
            20200813 => [9, 10],
            20220105 => [10],
            _ => Array.Empty<int>()
        };

        foreach (int step in steps) RunMigrationStep(step);
    }

    private void RunMigrationStep(int step)
    {
        try
        {
            InTransaction(db =>
            {
                foreach (string sql in MigrationSql(step)) db.Execute(sql);
                if (step != 2)
                    db.Execute("REPLACE INTO db_constant(ConstName, ConstValue) values (?, ?);", "role_version", Options.CurrentSchemaVersion);
                return true;
            });
        }
        catch (Exception error)
        {
            // Delphi catches and rolls back each migration independently, then continues the chain.
            MigrationErrors.Add(error);
            RoleDbDiagnostics.Report(error);
        }
    }

    private static IReadOnlyList<string> MigrationSql(int step) => step switch
    {
        1 => ["ALTER TABLE HumanItemProperty ADD COLUMN `Value2` INTEGER DEFAULT 0;",
             "ALTER TABLE HumanItemProperty ADD COLUMN `Value3` INTEGER DEFAULT 0;",
             "ALTER TABLE HeroItemProperty ADD COLUMN `Value2` INTEGER DEFAULT 0;",
             "ALTER TABLE HeroItemProperty ADD COLUMN `Value3` INTEGER DEFAULT 0;"],
        2 => ["DROP TABLE IF EXISTS `HumanSkillPower`;", "DROP TABLE IF EXISTS `HeroSkillPower`;"],
        3 => [
            "CREATE TABLE `HumanSkillPower` (`HumanID` INTEGER NOT NULL, `SkillID` INTEGER NOT NULL, `HumanAttackPercent` INTEGER DEFAULT 0, `HumanAttackValue` INTEGER DEFAULT 0, `MonAttackPercent` INTEGER DEFAULT 0, `MonAttackValue` INTEGER DEFAULT 0, `DefensePercent` INTEGER DEFAULT 0, `DefenseValue` INTEGER DEFAULT 0, `RemainingTime` INTEGER DEFAULT 0, PRIMARY KEY (`HumanID`, `SkillID`));",
            "CREATE TABLE `HeroSkillPower` (`HeroID` INTEGER NOT NULL, `SkillID` INTEGER NOT NULL, `HumanAttackPercent` INTEGER DEFAULT 0, `HumanAttackValue` INTEGER DEFAULT 0, `MonAttackPercent` INTEGER DEFAULT 0, `MonAttackValue` INTEGER DEFAULT 0, `DefensePercent` INTEGER DEFAULT 0, `DefenseValue` INTEGER DEFAULT 0, `RemainingTime` INTEGER DEFAULT 0, PRIMARY KEY (`HeroID`, `SkillID`));"],
        4 => ["ALTER TABLE Human ADD COLUMN `ExtBagPageCount` INTEGER DEFAULT 0;", "ALTER TABLE Human ADD COLUMN `ExtBagOpenItemCount` INTEGER DEFAULT 0;"],
        5 => ["ALTER TABLE HumanItemFlute ADD COLUMN `OverlapCount` INTEGER DEFAULT 0;", "ALTER TABLE HeroItemFlute ADD COLUMN `OverlapCount` INTEGER DEFAULT 0;"],
        6 => ["ALTER TABLE Human ADD COLUMN `AddMaxWeight` INTEGER DEFAULT 0;"],
        7 => ["ALTER TABLE HumanItems ADD COLUMN `NewExpand3` INTEGER DEFAULT 0;", "ALTER TABLE HumanItems ADD COLUMN `NewExpand4` INTEGER DEFAULT 0;", "ALTER TABLE HeroItems ADD COLUMN `NewExpand3` INTEGER DEFAULT 0;", "ALTER TABLE HeroItems ADD COLUMN `NewExpand4` INTEGER DEFAULT 0;"],
        8 => ["ALTER TABLE HumanItemProperty ADD COLUMN `HintModule` INTEGER DEFAULT 0;", "ALTER TABLE HeroItemProperty ADD COLUMN `HintModule` INTEGER DEFAULT 0;"],
        9 => ["CREATE TABLE `HumanVariableZ` (`HumanID` INTEGER NOT NULL, `Index` INTEGER NOT NULL, `Value` VARCHAR(100), PRIMARY KEY (`HumanID`, `Index`), FOREIGN KEY (`HumanID`) REFERENCES `Human` (`HumanID`));"],
        // The source has an invalid trailing comma before the FOREIGN KEY clause; omit it so a fresh migration is executable.
        10 => ["CREATE TABLE `HumanMoney` (`HumanID` INTEGER NOT NULL, `MoneyName` VARCHAR(30), `Value` INTEGER DEFAULT 0, FOREIGN KEY (`HumanID`) REFERENCES `Human` (`HumanID`));"],
        _ => throw new ArgumentOutOfRangeException(nameof(step))
    };

    private static string RewritePositionalParameters(string sql, int count)
    {
        var result = new StringBuilder(sql.Length + count * 3);
        int index = 0;
        char quote = '\0';
        bool lineComment = false;
        bool blockComment = false;
        for (int i = 0; i < sql.Length; i++)
        {
            char ch = sql[i];
            char next = i + 1 < sql.Length ? sql[i + 1] : '\0';
            if (lineComment)
            {
                result.Append(ch);
                if (ch is '\r' or '\n') lineComment = false;
                continue;
            }
            if (blockComment)
            {
                result.Append(ch);
                if (ch == '*' && next == '/') { result.Append(next); i++; blockComment = false; }
                continue;
            }
            if (quote != '\0')
            {
                result.Append(ch);
                if (ch == '\\' && i + 1 < sql.Length) { result.Append(sql[++i]); continue; }
                if (ch == quote)
                {
                    if (next == quote) { result.Append(sql[++i]); continue; }
                    quote = '\0';
                }
                continue;
            }
            if (ch == '/' && next == '*') { result.Append("/*"); i++; blockComment = true; continue; }
            if (ch == '-' && next == '-') { result.Append("--"); i++; lineComment = true; continue; }
            if (ch == '#') { result.Append(ch); lineComment = true; continue; }
            if (ch is '\'' or '"' or '`') { quote = ch; result.Append(ch); continue; }
            if (ch == '?') result.Append("@p").Append(index++.ToString(CultureInfo.InvariantCulture));
            else result.Append(ch);
        }
        if (index != count)
            throw new ArgumentException($"SQL has {index} positional placeholders but {count} values were supplied.", nameof(sql));
        return result.ToString();
    }

    private static int ToInt32(object? value, int fallback)
    {
        if (value is null || value is DBNull) return fallback;
        try { return Convert.ToInt32(value, CultureInfo.InvariantCulture); }
        catch (Exception error) when (error is FormatException or InvalidCastException or OverflowException) { return fallback; }
    }

    private void Touch() => _lastRequestTimestamp = Stopwatch.GetTimestamp();
    private void ThrowIfDisposed() { if (_disposed) throw new ObjectDisposedException(nameof(MySqlRoleDatabase)); }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            try { _transaction?.Rollback(); } catch { }
            _transaction?.Dispose();
            _transaction = null;
            try { if (_connection.State != ConnectionState.Closed) _connection.Close(); }
            finally { _connection.Dispose(); }
        }
    }
}

/// <summary>Provider-neutral subset of TMySqlHumanDB's account, search and profile queries.</summary>
public sealed class MySqlHumanRepository
{
    private readonly MySqlRoleDatabase _db;
    internal MySqlHumanRepository(MySqlRoleDatabase db) => _db = db;

    public int GetId(string humanName) => ConvertInt(_db.Scalar("select HumanID from Human where HumanName = ?;", humanName), -1);
    public bool Exists(string account, string humanName) => _db.Scalar("select HumanID from Human where Account = ? and HumanName = ?;", account, humanName) is not null;
    public int GetCount(string account) => ConvertInt(_db.Scalar("select count(*) from Human where (Account = ?) and (IsDelete = 0);", account), 0);
    public string GetOtherHumanName(string account, string humanName) => _db.Read("select HumanName from Human where (Account = ?) and (HumanName <> ?) and (IsDelete = 0);", r => r.GetString(0), account, humanName).FirstOrDefault() ?? string.Empty;

    public MySqlHumanHeroNames? GetHeroNames(string humanName) => _db.Read(
        "select HeroName, DeputyHeroName from Human where (HumanName = ?);",
        r => new MySqlHumanHeroNames(Text(r, 0), Text(r, 1)), humanName).FirstOrDefault();

    public MySqlHumanBaseInfo? GetBaseInfo(string humanName) => _db.Read(
        "select Sex, Job, Level, LoginDate from Human where HumanName = ?;",
        r => new MySqlHumanBaseInfo(ConvertInt(r.GetValue(0), 0), ConvertInt(r.GetValue(1), 0), ConvertInt(r.GetValue(2), 0), ConvertInt(r.GetValue(3), 0)), humanName).FirstOrDefault();

    public IReadOnlyList<TQueryHumanData> Query(string account, bool deleted = false) => _db.Read(
        "select a.HumanName, a.IsSelect, a.Sex, a.Job, a.Hair, a.Level from Human a where (Account = ?) and (IsDelete = ?);",
        r =>
        {
            int sex = ConvertInt(r.GetValue(2), 0);
            int job = ConvertInt(r.GetValue(3), 0);
            // TMySqlHumanDB.DoQueryHumans normalizes these two fields, but the
            // separate DoQueryDeleteHumans implementation copies them verbatim.
            if (!deleted)
            {
                sex = ValidSex(sex);
                job = ValidJob(job);
            }
            return new TQueryHumanData
            {
                HumanName = Text(r, 0), IsSelect = ConvertInt(r.GetValue(1), 0) != 0,
                Sex = sex, Job = job,
                Hair = ConvertInt(r.GetValue(4), 0), Level = unchecked((uint)ConvertInt(r.GetValue(5), 0))
            };
        }, account, deleted ? 1 : 0);

    public IReadOnlyList<MySqlRoleSearchResult> SearchByAccount(string account, TSearchMatchType matchType) =>
        Search("a.Account", account, matchType);
    public IReadOnlyList<MySqlRoleSearchResult> SearchByName(string name, TSearchMatchType matchType) =>
        Search("a.HumanName", name, matchType);

    private IReadOnlyList<MySqlRoleSearchResult> Search(string column, string value, TSearchMatchType matchType)
    {
        if (column is not ("a.Account" or "a.HumanName")) throw new ArgumentOutOfRangeException(nameof(column));
        string comparator = matchType == TSearchMatchType.smtComplete ? "=" : "like";
        string pattern = matchType == TSearchMatchType.smtComplete ? value : "%" + value + "%";
        return _db.Read($"select a.Account, a.HumanName, a.IsDelete, a.Sex, a.Job, a.Level from Human a where ({column} {comparator} ?);",
            r => new MySqlRoleSearchResult(Text(r, 0), Text(r, 1), ConvertInt(r.GetValue(2), 0),
                ConvertInt(r.GetValue(3), 0), ConvertInt(r.GetValue(4), 0), unchecked((uint)ConvertInt(r.GetValue(5), 0))), pattern);
    }

    public IReadOnlyList<MySqlRoleSearchResult> SearchByLevel(int limitCount, int minimumLevel) => _db.Read(
        "select a.Account, a.HumanName, a.IsDelete, a.Sex, a.Job, a.Level from Human a where (a.Level >= ?) LIMIT ?;",
        r => new MySqlRoleSearchResult(Text(r, 0), Text(r, 1), ConvertInt(r.GetValue(2), 0), ConvertInt(r.GetValue(3), 0),
            ConvertInt(r.GetValue(4), 0), unchecked((uint)ConvertInt(r.GetValue(5), 0))), minimumLevel, limitCount);

    public IReadOnlyList<string> GetMobileNumbers(bool onlyBound) => _db.Read(
        onlyBound ? "select DISTINCT MobileNumber from Human where (Length(MobileNumber) > 0) and (IsMobileBind = 1);" :
                    "SELECT DISTINCT MobileNumber FROM Human WHERE Length(MobileNumber) > 0;",
        r => Text(r, 0));

    public bool Select(string account, string humanName) => _db.InTransaction(db =>
    {
        db.Execute("update Human set IsSelect = 1 where (Account = ?) and (HumanName = ?);", account, humanName);
        db.Execute("update Human set IsSelect = 0 where (Account = ?) and (HumanName <> ?);", account, humanName);
        return true;
    });

    public bool Add(string account, string humanName, bool isSelect, byte sex, byte job, byte hair) =>
        ExecuteSucceeded(() => _db.Execute("insert into Human (Account, HumanName, IsDelete, IsSelect, CreateDate, Sex, Job, Hair) values (?, ?, ?, ?, ?, ?, ?, ?);",
            account, humanName, false, isSelect, DBShare.Date2MyDate(DateTime.Now), sex,
            job, hair));

    public bool SetDeleteState(string account, string humanName, int state) =>
        ExecuteSucceeded(() => _db.Execute("update Human set IsDelete = ? where (Account = ?) and (HumanName = ?);", state, account, humanName));

    public bool RecordLoginTime(string account, string humanName, DateTime? at = null) =>
        ExecuteSucceeded(() => _db.Execute("update Human set LoginDate = ? where (Account = ?) and (HumanName = ?);",
            DBShare.Date2MyDate(at ?? DateTime.Now), account, humanName));

    public bool Rename(string account, string oldName, int humanId, string newName) => _db.InTransaction(db =>
    {
        bool updated = db.Execute("update Human set HumanName = ? where HumanID = ?;", newName, humanId) >= 0;
        if (updated)
        {
            db.Execute("update Human set DearName = ? where DearName = ?;", newName, oldName);
            db.Execute("update Human set MasterName = ? where MasterName = ?;", newName, oldName);
        }
        return updated;
    });

    public uint? ChangeGold(string humanName, TDBChangeGoldType changeType, int changedValue)
    {
        if (changeType is TDBChangeGoldType.cgtCustomMoney) throw new ArgumentException("Use ChangeCustomMoney for custom currency.", nameof(changeType));
        var values = _db.Read("select Gold, GameGold, GamePoint, GameDiamond, GameGird from Human where (HumanName = ?);",
            r => Enumerable.Range(0, 5).Select(i => ReadUInt32(r.GetValue(i))).ToArray(), humanName).FirstOrDefault();
        if (values is null) return null;
        int index = changeType switch
        {
            TDBChangeGoldType.cgtGold => 0,
            TDBChangeGoldType.cgtGameGold => 1,
            TDBChangeGoldType.cgtGamePoint => 2,
            TDBChangeGoldType.cgtGameDiamond => 3,
            TDBChangeGoldType.cgtGameGird => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(changeType))
        };
        ulong updated = changedValue < 0 ? values[index] > (ulong)(-((long)changedValue)) ? values[index] - (ulong)(-((long)changedValue)) : 0UL :
            Math.Min(uint.MaxValue, values[index] + (ulong)changedValue);
        values[index] = updated;
        _db.Execute("update Human set Gold = ?, GameGold = ?, GamePoint = ?, GameDiamond = ?, GameGird = ? where (HumanName = ?);",
            values[0], values[1], values[2], values[3], values[4], humanName);
        return (uint)updated;
    }

    /// <summary>
    /// Physically removes the same role-owned tables as Delphi DoErase. The account
    /// argument is intentionally unused: the source resolves solely by HumanName.
    /// </summary>
    public bool Erase(string account, string humanName)
    {
        _ = account;
        int humanId = GetId(humanName);
        if (humanId < 0) return false;
        int[] heroIds = _db.Read("select HeroID from Hero where (HumanID = ?);",
            r => ConvertInt(r.GetValue(0), -1), humanId).Where(id => id >= 0).ToArray();
        try
        {
            return _db.InTransaction(db =>
            {
                if (heroIds.Length > 0)
                {
                    string idMarkers = string.Join(",", Enumerable.Repeat("?", heroIds.Length));
                    object?[] ids = heroIds.Cast<object?>().ToArray();
                    foreach (string table in HeroOwnedTables)
                        db.Execute($"delete from {table} where HeroID in ({idMarkers});", ids);
                }
                foreach (string table in HumanOwnedTables)
                    db.Execute($"delete from {table} where HumanID = ?;", humanId);
                return true;
            });
        }
        catch (Exception error)
        {
            RoleDbDiagnostics.MainOutMessage(error.Message);
            return false;
        }
    }

    private static readonly string[] HeroOwnedTables =
    [
        "HeroItemElementAdd", "HeroItemAddDataByte", "HeroItemAddDataInt", "HeroItemAddDataText",
        "HeroItemFlute", "HeroItemProgress", "HeroItemProperty", "HeroItemValueAdd", "HeroItems",
        "HeroAbil", "HeroAbilNG", "HeroAbilNpcAdd", "HeroAbilWine", "HeroGodBlessState", "HeroMagic",
        "HeroQuestFlag", "HeroStatusTime", "HeroSkillPower", "Hero"
    ];

    private static readonly string[] HumanOwnedTables =
    [
        "HumanItemElementAdd", "HumanItemAddDataByte", "HumanItemAddDataInt", "HumanItemAddDataText",
        "HumanItemFlute", "HumanItemProgress", "HumanItemProperty", "HumanItems", "HumanAbil",
        "HumanAbilNG", "HumanAbilNpcAdd", "HumanAbilWine", "HumanGamePetData", "HumanGodBlessState",
        "HumanMagic", "HumanMagicUseTick", "HumanQuestFlag", "HumanStatusTime", "HumanVariableT",
        "HumanVariableU", "HumanVariableJ", "HumanVariableZ", "HumanSkillPower", "HumanMoney", "Human"
    ];

    private static int ValidSex(int value) => value is >= 0 and <= 1 ? value : 0;
    private static int ValidJob(int value) => value is >= 0 and <= 2 ? value : 0;
    private static string Text(DbDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? string.Empty : Convert.ToString(reader.GetValue(ordinal), CultureInfo.InvariantCulture) ?? string.Empty;
    private static int ConvertInt(object? value, int fallback) => value is null || value is DBNull ? fallback : int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out int result) ? result : fallback;
    private static ulong ReadUInt32(object? value)
    {
        if (value is null or DBNull) return 0;
        try { return Math.Min(uint.MaxValue, Convert.ToUInt64(value, CultureInfo.InvariantCulture)); }
        catch (Exception error) when (error is FormatException or InvalidCastException or OverflowException)
        {
            if (long.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out long signed))
                return signed <= 0 ? 0 : Math.Min(uint.MaxValue, (ulong)signed);
            return 0;
        }
    }
    private static bool ExecuteSucceeded(Func<int> operation) { try { _ = operation(); return true; } catch { return false; } }
}

/// <summary>Provider-neutral subset for hero ID lookup and joined account/name searches.</summary>
public sealed class MySqlHeroRepository
{
    private readonly MySqlRoleDatabase _db;
    internal MySqlHeroRepository(MySqlRoleDatabase db) => _db = db;
    public int GetId(string heroName) => ConvertInt(_db.Scalar("select HeroID from Hero where HeroName = ?;", heroName), -1);
    public IReadOnlyList<MySqlRoleSearchResult> SearchByAccount(string account, TSearchMatchType matchType)
    {
        string comparator = matchType == TSearchMatchType.smtComplete ? "=" : "like";
        string value = matchType == TSearchMatchType.smtComplete ? account : "%" + account + "%";
        return _db.Read($"select b.Account, a.HeroName, a.Sex, a.Job, a.Level from Hero a, Human b where (a.HumanID = b.HumanID) and (b.Account {comparator} ?);",
            r => new MySqlRoleSearchResult(Text(r, 0), Text(r, 1), 0, ConvertInt(r.GetValue(2), 0), ConvertInt(r.GetValue(3), 0), unchecked((uint)ConvertInt(r.GetValue(4), 0)), true), value);
    }
    public IReadOnlyList<MySqlRoleSearchResult> SearchByName(string heroName, TSearchMatchType matchType)
    {
        string comparator = matchType == TSearchMatchType.smtComplete ? "=" : "like";
        string value = matchType == TSearchMatchType.smtComplete ? heroName : "%" + heroName + "%";
        return _db.Read($"select b.Account, a.HeroName, a.Sex, a.Job, a.Level from Hero a, Human b where (a.HumanID = b.HumanID) and (a.HeroName {comparator} ?);",
            r => new MySqlRoleSearchResult(Text(r, 0), Text(r, 1), 0, ConvertInt(r.GetValue(2), 0), ConvertInt(r.GetValue(3), 0), unchecked((uint)ConvertInt(r.GetValue(4), 0)), true), value);
    }
    private static string Text(DbDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? string.Empty : Convert.ToString(reader.GetValue(ordinal), CultureInfo.InvariantCulture) ?? string.Empty;
    private static int ConvertInt(object? value, int fallback) => value is null || value is DBNull ? fallback : int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out int result) ? result : fallback;
}
