// C# port of GameOfGeeM2/LoginSrv/SqliteAccountDB.pas.
// The original Delphi unit uses TSQLite3Database/TSQLStatement. This port uses
// System.Data.Common and injects a connection factory so the host can supply its
// chosen SQLite provider (for example Microsoft.Data.Sqlite or System.Data.SQLite).
// SQL semantics, account-column order, update-field split, and Disable flag mapping
// follow the Delphi source. Delphi ShortString packing is not part of the DB schema.

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.IO;
using System.Linq;

namespace GameOfGeeM2.CSharp.LoginSrv;

public enum AccountUpdateField
{
    PartField = 0,
    AllField = 1
}

/// <summary>Managed equivalent of Grobal2.TAccountInfo.</summary>
public sealed class AccountInfo
{
    public string AccountName { get; set; } = string.Empty;
    public bool IsDisable { get; set; }
    public string Password { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string IDCard { get; set; } = string.Empty;
    public string BirthDay { get; set; } = string.Empty;
    public string Questions1 { get; set; } = string.Empty;
    public string Answers1 { get; set; } = string.Empty;
    public string Questions2 { get; set; } = string.Empty;
    public string Answers2 { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string MobilePhone { get; set; } = string.Empty;
    public string Mail { get; set; } = string.Empty;
    public string L2Password { get; set; } = string.Empty;
    public int CreateDate { get; set; }
    public int LoginDate { get; set; }
    public string LoginMac { get; set; } = string.Empty;
    public int LoginIP { get; set; }
    public uint LastActionTick { get; set; }
    public int ErrorCount { get; set; }
    public string Memo { get; set; } = string.Empty;
    public string UID { get; set; } = string.Empty;
    public string CID { get; set; } = string.Empty;
}

public sealed record AccountStatus(string AccountName, bool IsDisabled)
{
    /// <summary>
    /// Preserves the raw SQLite Disable value stored in Delphi's TStrings.Objects.
    /// IsDisabled remains available for callers that only need the old bool view.
    /// </summary>
    public int DisableValue { get; init; } = IsDisabled ? 1 : 0;
}

/// <summary>
/// SQLite account store. Calls are serialized, matching TAccountDB's critical section.
/// The supplied factory must return a SQLite connection configured for the given file.
/// </summary>
public sealed class SqliteAccountDB : IDisposable
{
    private const string DbVersion = "20220219";
    private const string SelectFields =
        "Account, Disable, Password, UserName, IDCard, BirthDay, Questions1, Answers1, " +
        "Questions2, Answers2, Phone, MobilePhone, Mail, L2Password, CreateDate, LoginDate, " +
        "LoginMac, LoginIP, LastActionTick, ErrorCount, Memo";
    private const string SelectFieldsWithQuickIds = SelectFields + ", UID, CID";
    private static readonly string[] AccountColumns =
    {
        "Account", "Disable", "Password", "UserName", "IDCard", "BirthDay", "Questions1",
        "Answers1", "Questions2", "Answers2", "Phone", "MobilePhone", "Mail", "L2Password",
        "CreateDate", "LoginDate", "LoginMac", "LoginIP", "LastActionTick", "ErrorCount", "Memo"
    };

    private readonly object _gate = new();
    private readonly string _fileName;
    private readonly Func<string, DbConnection> _connectionFactory;
    private DbConnection? _connection;
    private bool _initialized;
    private bool _disposed;

    public SqliteAccountDB(string fileName, Func<string, DbConnection> connectionFactory)
    {
        _fileName = fileName ?? throw new ArgumentNullException(nameof(fileName));
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public string FileName => _fileName;

    public void Init()
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            if (_initialized) return;

            DbConnection connection = _connectionFactory(_fileName)
                ?? throw new InvalidOperationException("The SQLite connection factory returned null.");
            _connection = connection;
            try
            {
                if (connection.State != ConnectionState.Open)
                    connection.Open();

                EnsureSchema();
                _initialized = true;
            }
            catch
            {
                // Delphi's DoInit either leaves a usable connected store or propagates
                // the initialization failure. Do not retain a half-open connection
                // when schema creation/migration fails; callers must be able to retry
                // with a fresh provider connection and Dispose must remain idempotent.
                _connection = null;
                try { connection.Dispose(); } catch { /* preserve the initialization error */ }
                throw;
            }
        }
    }

    /// <summary>Equivalent of TAccountDB.Fainal; may be called again by Dispose.</summary>
    public void Final()
    {
        lock (_gate)
        {
            if (_connection is null) return;
            _connection.Dispose();
            _connection = null;
            _initialized = false;
        }
    }

    public bool GetAccount(string accountName, out AccountInfo accountInfo) =>
        TryReadAccount("SELECT " + SelectFields + " FROM Account WHERE Account = @p0", out accountInfo, accountName);

    public bool GetAccountByPhone(string phone, out AccountInfo accountInfo) =>
        TryReadAccount("SELECT " + SelectFields + " FROM Account WHERE MobilePhone = @p0", out accountInfo, phone);

    public bool GetAccountByQuick(string uid, string id, out AccountInfo accountInfo) =>
        TryReadAccount("SELECT " + SelectFieldsWithQuickIds + " FROM Account WHERE UID = @p0 AND CID = @p1",
            out accountInfo, uid, id, includeQuickIds: true);

    public IReadOnlyList<AccountInfo> FindAccount(string accountNamePrefix)
    {
        lock (_gate)
        {
            var result = new List<AccountInfo>();
            using var command = CreateCommand("SELECT " + SelectFields + " FROM Account WHERE Account LIKE @p0",
                (accountNamePrefix ?? string.Empty) + "%");
            using var reader = command.ExecuteReader();
            while (reader.Read()) result.Add(ReadAccount(reader, includeQuickIds: false));
            return result;
        }
    }

    public bool UpdateAccount(AccountInfo accountInfo, AccountUpdateField updateField)
    {
        ArgumentNullException.ThrowIfNull(accountInfo);
        lock (_gate)
        {
            if (updateField == AccountUpdateField.PartField)
            {
                using var command = CreateCommand(
                    "UPDATE Account SET L2Password=@p0, LoginDate=@p1, LoginMac=@p2, LoginIP=@p3, " +
                    "LastActionTick=@p4, ErrorCount=@p5 WHERE Account=@p6",
                    accountInfo.L2Password, accountInfo.LoginDate, accountInfo.LoginMac,
                    accountInfo.LoginIP, accountInfo.LastActionTick, accountInfo.ErrorCount, accountInfo.AccountName);
                return command.ExecuteNonQuery() >= 0;
            }

            using (var command = CreateCommand(
                "UPDATE Account SET Password=@p0, UserName=@p1, IDCard=@p2, BirthDay=@p3, " +
                "Questions1=@p4, Answers1=@p5, Questions2=@p6, Answers2=@p7, Phone=@p8, " +
                "MobilePhone=@p9, Mail=@p10, L2Password=@p11, Memo=@p12 WHERE Account=@p13",
                accountInfo.Password, accountInfo.UserName, accountInfo.IDCard, accountInfo.BirthDay,
                accountInfo.Questions1, accountInfo.Answers1, accountInfo.Questions2, accountInfo.Answers2,
                accountInfo.Phone, accountInfo.MobilePhone, accountInfo.Mail, accountInfo.L2Password,
                accountInfo.Memo, accountInfo.AccountName))
                return command.ExecuteNonQuery() >= 0;
        }
    }

    public bool CheckAccountExists(string accountName)
    {
        lock (_gate)
        {
            using var command = CreateCommand("SELECT 1 FROM Account WHERE Account=@p0", accountName);
            return command.ExecuteScalar() is not null and not DBNull;
        }
    }

    public bool AddAccount(AccountInfo accountInfo)
    {
        ArgumentNullException.ThrowIfNull(accountInfo);
        lock (_gate)
        {
            using var command = CreateCommand(
                "INSERT INTO Account (Account, Password, UserName, IDCard, BirthDay, Questions1, Answers1, " +
                "Questions2, Answers2, Phone, MobilePhone, Mail, L2Password, CreateDate, Memo, UID, CID) " +
                "VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,@p13,@p14,@p15,@p16)",
                accountInfo.AccountName, accountInfo.Password, accountInfo.UserName, accountInfo.IDCard,
                accountInfo.BirthDay, accountInfo.Questions1, accountInfo.Answers1, accountInfo.Questions2,
                accountInfo.Answers2, accountInfo.Phone, accountInfo.MobilePhone, accountInfo.Mail,
                accountInfo.L2Password, Date2MyDate(DateTime.Now), accountInfo.Memo, accountInfo.UID, accountInfo.CID);
            return command.ExecuteNonQuery() == 1;
        }
    }

    public bool UnlockAccount(string accountName)
    {
        lock (_gate)
        {
            using var command = CreateCommand(
                "UPDATE Account SET LastActionTick=0, ErrorCount=0 WHERE Account=@p0", accountName);
            return command.ExecuteNonQuery() >= 0;
        }
    }

    public IReadOnlyList<AccountStatus> GetAllAccount()
    {
        lock (_gate)
        {
            var accounts = new List<AccountStatus>();
            using var command = CreateCommand("SELECT Account, Disable FROM Account");
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                int disableValue = ReadInt32(reader, 1);
                accounts.Add(new AccountStatus(ReadString(reader, 0), disableValue != 0)
                {
                    DisableValue = disableValue
                });
            }
            return accounts;
        }
    }

    public bool EnabledAccounts(IEnumerable<string> accountNames, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(accountNames);
        lock (_gate)
        {
            EnsureInitialized();
            using var transaction = _connection!.BeginTransaction();
            try
            {
                foreach (var accountName in accountNames)
                {
                    using var command = CreateCommand(
                        "UPDATE Account SET Disable=@p0 WHERE Account=@p1", enabled ? 0 : 1, accountName);
                    command.Transaction = transaction;
                    command.ExecuteNonQuery();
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

    public static int Date2MyDate(DateTime value) => value.Year * 10000 + value.Month * 100 + value.Day;

    private bool TryReadAccount(string sql, out AccountInfo accountInfo, object? first, object? second = null,
        bool includeQuickIds = false)
    {
        lock (_gate)
        {
            using var command = second is null ? CreateCommand(sql, first) : CreateCommand(sql, first, second);
            using var reader = command.ExecuteReader(CommandBehavior.SingleRow);
            if (!reader.Read())
            {
                accountInfo = new AccountInfo();
                return false;
            }
            accountInfo = ReadAccount(reader, includeQuickIds);
            return true;
        }
    }

    private static AccountInfo ReadAccount(DbDataReader reader, bool includeQuickIds)
    {
        var account = new AccountInfo
        {
            AccountName = ReadString(reader, 0),
            IsDisable = ReadBoolean(reader, 1),
            Password = ReadString(reader, 2),
            UserName = ReadString(reader, 3),
            IDCard = ReadString(reader, 4),
            BirthDay = ReadString(reader, 5),
            Questions1 = ReadString(reader, 6),
            Answers1 = ReadString(reader, 7),
            Questions2 = ReadString(reader, 8),
            Answers2 = ReadString(reader, 9),
            Phone = ReadString(reader, 10),
            MobilePhone = ReadString(reader, 11),
            Mail = ReadString(reader, 12),
            L2Password = ReadString(reader, 13),
            CreateDate = ReadInt32(reader, 14),
            LoginDate = ReadInt32(reader, 15),
            LoginMac = ReadString(reader, 16),
            LoginIP = ReadInt32(reader, 17),
            LastActionTick = unchecked((uint)ReadInt64(reader, 18)),
            ErrorCount = ReadInt32(reader, 19),
            Memo = ReadString(reader, 20)
        };
        if (includeQuickIds)
        {
            account.UID = ReadString(reader, 21);
            account.CID = ReadString(reader, 22);
        }
        return account;
    }

    private void EnsureSchema()
    {
        if (!TableExists("Account"))
        {
            ExecuteNonQuery(
                "CREATE TABLE Account (" +
                "Account TEXT(10) NOT NULL COLLATE NOCASE, Password TEXT(10) NOT NULL, " +
                "UserName TEXT(20) NOT NULL, Disable INTEGER DEFAULT 0, IDCard TEXT(18), " +
                "BirthDay TEXT(10), Questions1 TEXT(20), Answers1 TEXT(12), Questions2 TEXT(20), " +
                "Answers2 TEXT(12), Phone TEXT(14), MobilePhone TEXT(13), Mail TEXT(40), " +
                "L2Password TEXT(20), CreateDate INTEGER, LoginDate INTEGER, LoginMac TEXT(32), " +
                "LoginIP INTEGER, LastActionTick INTEGER, ErrorCount INTEGER, Memo TEXT(20), " +
                "UID TEXT(70), CID TEXT(30), PRIMARY KEY (Account ASC), UNIQUE (Account ASC))");
        }
        else
        {
            // The old Delphi migration rebuilt this table to add UID/CID. Add only absent
            // columns, preserving account rows and avoiding the malformed legacy copy SQL.
            var columns = GetAccountColumnNames();
            if (!columns.Contains("UID", StringComparer.OrdinalIgnoreCase))
                ExecuteNonQuery("ALTER TABLE Account ADD COLUMN UID TEXT(70)");
            if (!columns.Contains("CID", StringComparer.OrdinalIgnoreCase))
                ExecuteNonQuery("ALTER TABLE Account ADD COLUMN CID TEXT(30)");
        }

        ExecuteNonQuery(
            "CREATE TABLE IF NOT EXISTS db_constant (" +
            "ConstName TEXT(30) NOT NULL COLLATE NOCASE PRIMARY KEY, ConstValue INTEGER)");
        using var version = CreateCommand(
            "INSERT OR REPLACE INTO db_constant(ConstName, ConstValue) VALUES (@p0, @p1)",
            "version", int.Parse(DbVersion, System.Globalization.CultureInfo.InvariantCulture));
        version.ExecuteNonQuery();
    }

    private bool TableExists(string tableName)
    {
        using var command = CreateCommand(
            "SELECT 1 FROM sqlite_master WHERE type='table' AND name=@p0", tableName);
        return command.ExecuteScalar() is not null and not DBNull;
    }

    private HashSet<string> GetAccountColumnNames()
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var command = CreateCommand("PRAGMA table_info('Account')");
        using var reader = command.ExecuteReader();
        while (reader.Read()) columns.Add(ReadString(reader, 1));
        return columns;
    }

    private DbCommand CreateCommand(string sql, params object?[] values)
    {
        EnsureInitializedConnection();
        var command = _connection!.CreateCommand();
        command.CommandText = sql;
        for (var i = 0; i < values.Length; i++)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@p" + i;
            parameter.Value = values[i] ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }
        return command;
    }

    private void ExecuteNonQuery(string sql)
    {
        using var command = CreateCommand(sql);
        command.ExecuteNonQuery();
    }

    private void EnsureInitializedConnection()
    {
        if (_connection is null || _connection.State != ConnectionState.Open)
            throw new InvalidOperationException("Account database is not initialized. Call Init first.");
    }

    private void EnsureInitialized()
    {
        ThrowIfDisposed();
        EnsureInitializedConnection();
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(SqliteAccountDB));
    }

    private static string ReadString(DbDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? string.Empty : Convert.ToString(reader.GetValue(ordinal), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;

    private static bool ReadBoolean(DbDataReader reader, int ordinal) =>
        !reader.IsDBNull(ordinal) && Convert.ToInt64(reader.GetValue(ordinal), System.Globalization.CultureInfo.InvariantCulture) != 0;

    private static int ReadInt32(DbDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? 0 : Convert.ToInt32(reader.GetValue(ordinal), System.Globalization.CultureInfo.InvariantCulture);

    private static long ReadInt64(DbDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? 0 : Convert.ToInt64(reader.GetValue(ordinal), System.Globalization.CultureInfo.InvariantCulture);

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _connection?.Dispose();
            _connection = null;
            _initialized = false;
            _disposed = true;
        }
    }
}
