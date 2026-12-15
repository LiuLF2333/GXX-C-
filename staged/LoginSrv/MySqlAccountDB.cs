// Port of GameOfGeeM2/LoginSrv/MySqlAccountDB.pas targeting .NET 10.
//
// Database integration uses only System.Data.Common. The host must provide an ADO.NET
// MySQL provider (for example, the MySqlConnector NuGet package) and a connection factory
// that consumes MySqlAccountDbConfig. Configure the connection for the listed server,
// port, credentials and database, with multiple statements enabled to match
// CLIENT_MULTI_STATEMENTS. Initialize sends SET NAMES utf8, and this unit expects an
// existing Account table; it does not create or migrate schema. Quick-login and account
// insertion require UID and CID columns. The Delphi libmysql-32.dll and wrapper units are
// replaced by the managed ADO.NET provider.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using GameOfGeeM2.CSharp.LoginSrv.RecoveredSlices;

namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>Connection settings corresponding to the Delphi TDBServerConfig record.</summary>
public sealed record MySqlAccountDbConfig(
    string Server,
    ushort Port,
    string User,
    string Password,
    string Database);

/// <summary>
/// Managed representation of the database fields used by LoginSrv's TAccountInfo.
/// The wire/packed Delphi record is deliberately not represented here; its ShortString
/// layout belongs to the protocol layer.
/// </summary>
public sealed class MySqlAccountInfo
{
    public string AccountName { get; set; } = "";
    public bool IsDisabled { get; set; }
    public string Password { get; set; } = "";
    public string UserName { get; set; } = "";
    public string IdCard { get; set; } = "";
    public string BirthDay { get; set; } = "";
    public string Question1 { get; set; } = "";
    public string Answer1 { get; set; } = "";
    public string Question2 { get; set; } = "";
    public string Answer2 { get; set; } = "";
    public string Phone { get; set; } = "";
    public string MobilePhone { get; set; } = "";
    public string Mail { get; set; } = "";
    public string SecondPassword { get; set; } = "";
    public int CreateDate { get; set; }
    public int LoginDate { get; set; }
    public string LoginMac { get; set; } = "";
    public int LoginIp { get; set; }
    public uint LastActionTick { get; set; }
    public int ErrorCount { get; set; }
    public string Memo { get; set; } = "";
    public string Uid { get; set; } = "";
    public string Cid { get; set; } = "";
}

/// <summary>
/// Account plus the database's raw Disable integer. Delphi TStrings.AddObject stores
/// this integer as the associated object value, so keep the source value intact.
/// </summary>
public sealed record MySqlAccountStatus(string AccountName, int Disable);

/// <summary>
/// MySQL-backed LoginSrv account store. SQL, parameter order, row mapping, date encoding,
/// idle keepalive, and transaction behavior are ported from MySqlAccountDB.pas. Supply a
/// connection factory backed by the application's .NET 10 MySQL provider.
/// </summary>
public sealed class MySqlAccountDatabase : IDisposable
{
    private const string AccountColumns =
        "Account, Disable, Password, UserName, IDCard, BirthDay, " +
        "Questions1, Answers1, Questions2, Answers2, Phone, MobilePhone, Mail, " +
        "L2Password, CreateDate, LoginDate, LoginMac, LoginIP, LastActionTick, " +
        "ErrorCount, Memo";

    private readonly object _sync = new();
    private readonly MySqlAccountDbConfig _config;
    private readonly Func<MySqlAccountDbConfig, DbConnection> _connectionFactory;
    private DbConnection? _connection;
    private long _lastRequestTimestamp;
    private bool _initialized;
    private bool _disposed;

    public MySqlAccountDatabase(MySqlAccountDbConfig config, Func<MySqlAccountDbConfig, DbConnection> connectionFactory)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        _lastRequestTimestamp = Stopwatch.GetTimestamp();
    }

    /// <summary>Connects using the supplied provider factory and selects the source charset.</summary>
    public void Initialize()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_initialized)
                return;

            DbConnection connection = _connectionFactory(_config)
                ?? throw new InvalidOperationException("The MySQL connection factory returned null.");
            try
            {
                if (connection.State != ConnectionState.Open)
                    connection.Open();
                _connection = connection;
                using (DbCommand command = connection.CreateCommand())
                {
                    command.CommandText = "SET NAMES utf8";
                    command.ExecuteNonQuery();
                }
                _initialized = true;
                TouchRequest();
            }
            catch
            {
                connection.Dispose();
                _connection = null;
                throw;
            }
        }
    }

    public void FinalizeStore()
    {
        lock (_sync)
        {
            if (!_initialized)
                return;
            _connection?.Dispose();
            _connection = null;
            _initialized = false;
        }
    }

    public bool GetAccount(string accountName, out MySqlAccountInfo account) =>
        GetOne("select " + AccountColumns + " from Account where Account = @p0", [accountName], false, out account);

    /// <summary>Delphi var-output equivalent: a miss leaves the supplied account untouched.</summary>
    public bool TryGetAccount(string accountName, ref MySqlAccountInfo account) =>
        GetOnePreservingOutput("select " + AccountColumns + " from Account where Account = @p0", [accountName], false, ref account);

    public bool GetAccountByPhone(string phone, out MySqlAccountInfo account) =>
        GetOne("select " + AccountColumns + " from Account where MobilePhone = @p0", [phone], false, out account);

    /// <summary>Delphi var-output equivalent: a miss leaves the supplied account untouched.</summary>
    public bool TryGetAccountByPhone(string phone, ref MySqlAccountInfo account) =>
        GetOnePreservingOutput("select " + AccountColumns + " from Account where MobilePhone = @p0", [phone], false, ref account);

    public bool GetAccountByQuick(string uid, string id, out MySqlAccountInfo account) =>
        GetOne("select " + AccountColumns + ", UID, CID from Account where UID = @p0 and CID = @p1", [uid, id], true, out account);

    /// <summary>Delphi var-output equivalent: a miss leaves the supplied account untouched.</summary>
    public bool TryGetAccountByQuick(string uid, string id, ref MySqlAccountInfo account) =>
        GetOnePreservingOutput("select " + AccountColumns + ", UID, CID from Account where UID = @p0 and CID = @p1", [uid, id], true, ref account);

    /// <summary>Returns accounts whose names start with <paramref name="prefix"/>.</summary>
    public IReadOnlyList<MySqlAccountInfo> FindAccounts(string prefix)
    {
        lock (_sync)
        {
            EnsureInitialized();
            const string sql = "select " + AccountColumns + " from Account where Account LIKE @p0";
            using DbCommand command = CreateCommand(sql, [prefix + "%"]);
            using DbDataReader reader = command.ExecuteReader();
            TouchRequest();
            EnsureFieldCount(reader, 21, "FindAccount");

            var accounts = new List<MySqlAccountInfo>();
            while (reader.Read())
                accounts.Add(ReadAccount(reader, false));
            return accounts;
        }
    }

    public bool UpdateAccount(MySqlAccountInfo account, bool partialFields)
    {
        ArgumentNullException.ThrowIfNull(account);
        lock (_sync)
        {
            EnsureInitialized();
            if (partialFields)
            {
                const string sql = "update Account set L2Password = @p0, LoginDate = @p1, LoginMac = @p2, " +
                    "LoginIP = @p3, LastActionTick = @p4, ErrorCount = @p5 where Account = @p6";
                return Execute(sql, account.SecondPassword, account.LoginDate, account.LoginMac,
                    account.LoginIp, account.LastActionTick, account.ErrorCount, account.AccountName);
            }

            const string fullSql = "update Account set Password = @p0, UserName = @p1, IDCard = @p2, " +
                "BirthDay = @p3, Questions1 = @p4, Answers1 = @p5, Questions2 = @p6, Answers2 = @p7, " +
                "Phone = @p8, MobilePhone = @p9, Mail = @p10, L2Password = @p11, Memo = @p12 where Account = @p13";
            return Execute(fullSql, account.Password, account.UserName, account.IdCard, account.BirthDay,
                account.Question1, account.Answer1, account.Question2, account.Answer2, account.Phone,
                account.MobilePhone, account.Mail, account.SecondPassword, account.Memo, account.AccountName);
        }
    }

    public bool CheckAccountExists(string accountName)
    {
        lock (_sync)
        {
            EnsureInitialized();
            using DbCommand command = CreateCommand("select 1 from Account where Account = @p0", [accountName]);
            using DbDataReader reader = command.ExecuteReader();
            TouchRequest();
            return reader.Read();
        }
    }

    public bool AddAccount(MySqlAccountInfo account)
    {
        ArgumentNullException.ThrowIfNull(account);
        lock (_sync)
        {
            EnsureInitialized();
            const string sql = "insert into Account(Account, Password, UserName, IDCard, BirthDay, Questions1, " +
                "Answers1, Questions2, Answers2, Phone, MobilePhone, Mail, L2Password, CreateDate, Memo, UID, CID) " +
                "values(@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p8, @p9, @p10, @p11, @p12, @p13, @p14, @p15, @p16)";
            return Execute(sql, account.AccountName, account.Password, account.UserName, account.IdCard,
                account.BirthDay, account.Question1, account.Answer1, account.Question2, account.Answer2,
                account.Phone, account.MobilePhone, account.Mail, account.SecondPassword,
                EncodeDate(DateTime.Now), account.Memo, account.Uid, account.Cid);
        }
    }

    public bool UnlockAccount(string accountName)
    {
        lock (_sync)
        {
            EnsureInitialized();
            return Execute("update Account set LastActionTick = 0, ErrorCount = 0 where Account = @p0", accountName);
        }
    }

    public IReadOnlyList<MySqlAccountStatus> GetAllAccounts()
    {
        lock (_sync)
        {
            EnsureInitialized();
            using DbCommand command = CreateCommand("select Account, Disable from Account", []);
            using DbDataReader reader = command.ExecuteReader();
            TouchRequest();
            var result = new List<MySqlAccountStatus>();
            while (reader.Read())
                result.Add(new MySqlAccountStatus(ReadText(reader, 0), ReadInt32(reader, 1)));
            return result;
        }
    }

    /// <summary>
    /// Changes Disable for every supplied account in one transaction. The legacy method
    /// reports success when all statements execute; it does not require affected rows.
    /// </summary>
    public bool SetAccountsEnabled(IEnumerable<string> accountNames, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(accountNames);
        lock (_sync)
        {
            EnsureInitialized();
            using DbTransaction transaction = Connection.BeginTransaction();
            try
            {
                foreach (string accountName in accountNames)
                {
                    using DbCommand command = CreateCommand(
                        "update Account set Disable = @p0 where Account = @p1", [enabled ? 0 : 1], transaction);
                    AddParameter(command, "@p1", accountName);
                    command.ExecuteNonQuery();
                    TouchRequest();
                }
                transaction.Commit();
                return true;
            }
            catch
            {
                transaction.Rollback();
                return false;
            }
        }
    }

    /// <summary>Runs the source's ten-minute idle connection keepalive.</summary>
    public void Run()
    {
        lock (_sync)
        {
            if (!_initialized || Stopwatch.GetElapsedTime(_lastRequestTimestamp) < TimeSpan.FromMinutes(10))
                return;
            using DbCommand command = CreateCommand("select 1", []);
            command.ExecuteScalar();
            TouchRequest();
        }
    }

    private bool GetOne(string sql, object?[] values, bool includeQuickIds, out MySqlAccountInfo account)
    {
        // Keep the established C# out contract, which returns an empty account on a miss.
        account = new MySqlAccountInfo();
        return GetOnePreservingOutput(sql, values, includeQuickIds, ref account);
    }

    private bool GetOnePreservingOutput(string sql, object?[] values, bool includeQuickIds, ref MySqlAccountInfo account)
    {
        lock (_sync)
        {
            EnsureInitialized();
            using DbCommand command = CreateCommand(sql, values);
            using DbDataReader reader = command.ExecuteReader();
            TouchRequest();
            if (!reader.Read())
                return false;
            EnsureFieldCount(reader, includeQuickIds ? 23 : 21, "GetAccount");
            MySqlAccountInfo mapped = ReadAccount(reader, includeQuickIds);
        Wave9_093_MySqlAccountMissOutputPolicy.AssignIfFetched(true, true, ref account, mapped);
            return true;
        }
    }

    private static MySqlAccountInfo ReadAccount(DbDataReader reader, bool includeQuickIds) => new()
    {
        AccountName = ReadText(reader, 0),
        IsDisabled = ReadInt32(reader, 1) != 0,
        Password = ReadText(reader, 2),
        UserName = ReadText(reader, 3),
        IdCard = ReadText(reader, 4),
        BirthDay = ReadText(reader, 5),
        Question1 = ReadText(reader, 6),
        Answer1 = ReadText(reader, 7),
        Question2 = ReadText(reader, 8),
        Answer2 = ReadText(reader, 9),
        Phone = ReadText(reader, 10),
        MobilePhone = ReadText(reader, 11),
        Mail = ReadText(reader, 12),
        SecondPassword = ReadText(reader, 13),
        CreateDate = ReadInt32(reader, 14),
        LoginDate = ReadInt32(reader, 15),
        LoginMac = ReadText(reader, 16),
        LoginIp = ReadInt32(reader, 17),
        LastActionTick = unchecked((uint)ReadInt64(reader, 18)),
        ErrorCount = ReadInt32(reader, 19),
        Memo = ReadText(reader, 20),
        Uid = includeQuickIds ? ReadText(reader, 21) : "",
        Cid = includeQuickIds ? ReadText(reader, 22) : ""
    };

    private bool Execute(string sql, params object?[] values)
    {
        using DbCommand command = CreateCommand(sql, values);
        command.ExecuteNonQuery();
        TouchRequest();
        return true;
    }

    private DbCommand CreateCommand(string sql, object?[] values, DbTransaction? transaction = null)
    {
        DbCommand command = Connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;
        for (int i = 0; i < values.Length; i++)
            AddParameter(command, "@p" + i.ToString(CultureInfo.InvariantCulture), values[i]);
        return command;
    }

    private static void AddParameter(DbCommand command, string name, object? value)
    {
        DbParameter parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }

    private static string ReadText(DbDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? "" : Convert.ToString(reader.GetValue(ordinal), CultureInfo.InvariantCulture) ?? "";

    private static int ReadInt32(DbDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? 0 : Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private static long ReadInt64(DbDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? 0 : Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private static void EnsureFieldCount(DbDataReader reader, int expected, string operation)
    {
        if (reader.FieldCount != expected)
            throw new DataException($"{operation} column count error: expected {expected}, got {reader.FieldCount}.");
    }

    private static int EncodeDate(DateTime date) => date.Year * 10000 + date.Month * 100 + date.Day;

    private DbConnection Connection => _connection ?? throw new InvalidOperationException("MySQL account store is not initialized.");

    private void EnsureInitialized()
    {
        ThrowIfDisposed();
        if (!_initialized)
            throw new InvalidOperationException("Call Initialize before using the MySQL account store.");
    }

    private void TouchRequest() => _lastRequestTimestamp = Stopwatch.GetTimestamp();

    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(MySqlAccountDatabase));
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
                return;
            _connection?.Dispose();
            _connection = null;
            _initialized = false;
            _disposed = true;
        }
    }

    // The provider factory receives the legacy connection settings and builds a
    // provider-specific connection string without baking a MySQL package into this unit.
    public MySqlAccountDbConfig Configuration => _config;
}
