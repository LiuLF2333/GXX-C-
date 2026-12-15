// Port of the shared LoginSrv/AccountDB.pas contract.
// SQL statements and provider connections live in MySqlAccountDB.cs and
// SqliteAccountDB.cs. This layer keeps their common serialized API and models
// the legacy TAccountList/TStrings result containers without choosing a provider.

using System;
using System.Collections.Generic;
using System.Linq;

namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>Copy-owning account result list, matching Delphi TAccountList.Add(record).</summary>
public sealed class AccountList<TAccount>
{
    private readonly List<TAccount> _items = new();
    private readonly Func<TAccount, TAccount> _copy;

    public AccountList(Func<TAccount, TAccount> copy)
    {
        _copy = copy ?? throw new ArgumentNullException(nameof(copy));
    }

    public int Count => _items.Count;

    /// <summary>Returns the stored account reference, or default for an invalid index.</summary>
    public TAccount? this[int index] => index >= 0 && index < _items.Count ? _items[index] : default;

    /// <summary>Adds a value copy and returns the stored value.</summary>
    public TAccount Add(TAccount account)
    {
        TAccount stored = _copy(account);
        _items.Add(stored);
        return stored;
    }

    public void Clear() => _items.Clear();

    public void SetCapacity(int value)
    {
        if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
        if (_items.Capacity != value) _items.Capacity = value;
    }

    public IReadOnlyList<TAccount> Snapshot() => _items.ToArray();
}

/// <summary>Account name and raw Disable value from TStrings.AddObject.</summary>
public readonly record struct AccountNameStatus(string AccountName, int DisableValue);

/// <summary>Managed TStrings equivalent for GetAllAccount/EnabledAccounts.</summary>
public sealed class AccountNameStatusList
{
    private readonly List<AccountNameStatus> _items = new();
    public int Count => _items.Count;
    public AccountNameStatus this[int index] => _items[index];
    public IReadOnlyList<AccountNameStatus> Entries => _items;
    public IReadOnlyList<string> AccountNames => _items.Select(item => item.AccountName).ToArray();
    public void Clear() => _items.Clear();
    public void AddObject(string accountName, int disableValue) =>
        _items.Add(new AccountNameStatus(accountName ?? string.Empty, disableValue));
}

/// <summary>
/// Provider boundary for the abstract Delphi TAccountDB operations. Concrete ADO.NET
/// stores own SQL and connection setup; callers inject the chosen backend here.
/// </summary>
public interface IAccountDatabaseBackend<TAccount>
{
    void Init();
    void Final();
    bool GetAccountByQuick(string uid, string id, out TAccount account);
    bool GetAccountByPhone(string phone, out TAccount account);
    bool GetAccount(string accountName, out TAccount account);
    int FindAccount(string accountName, AccountList<TAccount> accountList);
    bool UpdateAccount(TAccount account, AccountUpdateField updateField);
    void GetAllAccount(AccountNameStatusList accountList);
    bool EnabledAccounts(AccountNameStatusList accountList, bool enabled);
    bool CheckAccountExists(string accountName);
    bool AddAccount(TAccount account);
    bool UnlockAccount(string accountName);
    void Run();
}

/// <summary>Adapter that exposes the existing ADO.NET SQLite implementation through this contract.</summary>
public sealed class SqliteAccountDatabaseBackend : IAccountDatabaseBackend<AccountInfo>
{
    private readonly SqliteAccountDB _store;
    public SqliteAccountDatabaseBackend(SqliteAccountDB store) =>
        _store = store ?? throw new ArgumentNullException(nameof(store));
    public void Init() => _store.Init();
    public void Final() => _store.Final();
    public bool GetAccountByQuick(string uid, string id, out AccountInfo account) => _store.GetAccountByQuick(uid, id, out account);
    public bool GetAccountByPhone(string phone, out AccountInfo account) => _store.GetAccountByPhone(phone, out account);
    public bool GetAccount(string accountName, out AccountInfo account) => _store.GetAccount(accountName, out account);
    public int FindAccount(string accountName, AccountList<AccountInfo> accountList)
    {
        accountList.Clear();
        foreach (AccountInfo account in _store.FindAccount(accountName)) accountList.Add(account);
        return accountList.Count;
    }
    public bool UpdateAccount(AccountInfo account, AccountUpdateField updateField) => _store.UpdateAccount(account, updateField);
    public void GetAllAccount(AccountNameStatusList accountList)
    {
        accountList.Clear();
        foreach (AccountStatus account in _store.GetAllAccount())
            accountList.AddObject(account.AccountName, account.DisableValue);
    }
    public bool EnabledAccounts(AccountNameStatusList accountList, bool enabled) =>
        _store.EnabledAccounts(accountList.AccountNames, enabled);
    public bool CheckAccountExists(string accountName) => _store.CheckAccountExists(accountName);
    public bool AddAccount(AccountInfo account) => _store.AddAccount(account);
    public bool UnlockAccount(string accountName) => _store.UnlockAccount(accountName);
    public void Run() { }
}

/// <summary>Adapter that exposes the existing ADO.NET MySQL implementation through this contract.</summary>
public sealed class MySqlAccountDatabaseBackend : IAccountDatabaseBackend<MySqlAccountInfo>
{
    private readonly MySqlAccountDatabase _store;
    public MySqlAccountDatabaseBackend(MySqlAccountDatabase store) =>
        _store = store ?? throw new ArgumentNullException(nameof(store));
    public void Init() => _store.Initialize();
    public void Final() => _store.FinalizeStore();
    public bool GetAccountByQuick(string uid, string id, out MySqlAccountInfo account) => _store.GetAccountByQuick(uid, id, out account);
    public bool GetAccountByPhone(string phone, out MySqlAccountInfo account) => _store.GetAccountByPhone(phone, out account);
    public bool GetAccount(string accountName, out MySqlAccountInfo account) => _store.GetAccount(accountName, out account);
    public int FindAccount(string accountName, AccountList<MySqlAccountInfo> accountList)
    {
        accountList.Clear();
        foreach (MySqlAccountInfo account in _store.FindAccounts(accountName)) accountList.Add(account);
        return accountList.Count;
    }
    public bool UpdateAccount(MySqlAccountInfo account, AccountUpdateField updateField) =>
        _store.UpdateAccount(account, updateField == AccountUpdateField.PartField);
    public void GetAllAccount(AccountNameStatusList accountList)
    {
        accountList.Clear();
        foreach (MySqlAccountStatus account in _store.GetAllAccounts())
            accountList.AddObject(account.AccountName, account.Disable);
    }
    public bool EnabledAccounts(AccountNameStatusList accountList, bool enabled) =>
        _store.SetAccountsEnabled(accountList.AccountNames, enabled);
    public bool CheckAccountExists(string accountName) => _store.CheckAccountExists(accountName);
    public bool AddAccount(MySqlAccountInfo account) => _store.AddAccount(account);
    public bool UnlockAccount(string accountName) => _store.UnlockAccount(accountName);
    public void Run() => _store.Run();
}

/// <summary>
/// Serialized facade corresponding to Delphi TAccountDB. Database operations are guarded
/// by one re-entrant monitor, and provider exceptions are sent to ErrorSink, as the source
/// sends exception messages to MainOutMessage. A failed bool/int call has deterministic
/// false/zero output because C# cannot expose Delphi's uninitialized function Result.
/// </summary>
public sealed class AccountDatabase<TAccount> : IDisposable
{
    private readonly object _gate = new();
    private readonly IAccountDatabaseBackend<TAccount> _backend;
    private bool _disposed;

    public AccountDatabase(string fileName, IAccountDatabaseBackend<TAccount> backend)
    {
        FileName = fileName ?? throw new ArgumentNullException(nameof(fileName));
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
    }

    public string FileName { get; }
    public Action<string>? ErrorSink { get; set; }

    private delegate bool AccountLookup(out TAccount account);

    public void Init() => _backend.Init();

    // Retains the source API's historical misspelling.
    public void Fainal() => _backend.Final();

    public bool GetAccountByQuick(string uid, string id, out TAccount account) =>
        RunLookup((out TAccount value) => _backend.GetAccountByQuick(uid, id, out value), out account);

    public bool GetAccountByPhone(string phone, out TAccount account) =>
        RunLookup((out TAccount value) => _backend.GetAccountByPhone(phone, out value), out account);

    public bool GetAccount(string accountName, out TAccount account) =>
        RunLookup((out TAccount value) => _backend.GetAccount(accountName, out value), out account);

    /// <summary>Delphi var-output equivalent: a lookup miss preserves the caller's account.</summary>
    public bool TryGetAccountByQuick(string uid, string id, ref TAccount account) =>
        RunLookupPreservingOutput((out TAccount value) => _backend.GetAccountByQuick(uid, id, out value), ref account);

    /// <summary>Delphi var-output equivalent: a lookup miss preserves the caller's account.</summary>
    public bool TryGetAccountByPhone(string phone, ref TAccount account) =>
        RunLookupPreservingOutput((out TAccount value) => _backend.GetAccountByPhone(phone, out value), ref account);

    /// <summary>Delphi var-output equivalent: a lookup miss preserves the caller's account.</summary>
    public bool TryGetAccount(string accountName, ref TAccount account) =>
        RunLookupPreservingOutput((out TAccount value) => _backend.GetAccount(accountName, out value), ref account);

    public int FindAccount(string accountName, AccountList<TAccount> accountList) =>
        Run(0, () => _backend.FindAccount(accountName, accountList));

    public bool UpdateAccount(TAccount account, AccountUpdateField updateField) =>
        Run(false, () => _backend.UpdateAccount(account, updateField));

    public void GetAllAccount(AccountNameStatusList accountList) =>
        Run(() => _backend.GetAllAccount(accountList));

    public bool EnabledAccounts(AccountNameStatusList accountList, bool enabled) =>
        Run(false, () => _backend.EnabledAccounts(accountList, enabled));

    public bool CheckAccountExists(string accountName) =>
        Run(false, () => _backend.CheckAccountExists(accountName));

    public bool AddAccount(TAccount account) => Run(false, () => _backend.AddAccount(account));

    public bool UnLockAccount(string accountName) => Run(false, () => _backend.UnlockAccount(accountName));

    public bool UnlockAccount(string accountName) => UnLockAccount(accountName);

    public void Run() => _backend.Run();

    public void RunStoreMaintenance() => Run();

    /// <summary>Uses the existing LSShare port of Delphi's legacy byte/code-page check.</summary>
    public static bool CheckAccountName(string accountName) => LSShare.CheckAccountName(accountName);

    private TResult Run<TResult>(TResult fallback, Func<TResult> operation)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            try { return operation(); }
            catch (Exception exception)
            {
                Report(exception);
                return fallback;
            }
        }
    }

    private bool RunLookup(AccountLookup lookup, out TAccount account)
    {
        bool found;
        lock (_gate)
        {
            ThrowIfDisposed();
            try { found = lookup(out account); }
            catch (Exception exception)
            {
                account = default!;
                Report(exception);
                return false;
            }
        }
        return found;
    }

    private bool RunLookupPreservingOutput(AccountLookup lookup, ref TAccount account)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            try
            {
                if (!lookup(out TAccount mapped)) return false;
                account = mapped;
                return true;
            }
            catch (Exception exception)
            {
                Report(exception);
                return false;
            }
        }
    }

    private void Run(Action operation)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            try { operation(); }
            catch (Exception exception) { Report(exception); }
        }
    }

    private void Report(Exception exception)
    {
        try { ErrorSink?.Invoke(exception.Message); }
        catch { /* Logging must not escape the guarded database facade. */ }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(AccountDatabase<TAccount>));
    }

    /// <summary>Delphi BeforeDestruction calls DoFinal before destroying its lock.</summary>
    public void BeforeDestruction() => _backend.Final();

    public void Dispose()
    {
        if (_disposed) return;
        BeforeDestruction();
        _disposed = true;
    }
}
