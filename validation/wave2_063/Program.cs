using GameOfGeeM2.CSharp.LoginSrv;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var source = new AccountInfo { AccountName = "source", Password = "old" };
var accountList = new AccountList<AccountInfo>(value => new AccountInfo
{
    AccountName = value.AccountName,
    Password = value.Password
});
AccountInfo stored = accountList.Add(source);
source.Password = "changed outside list";
Require(accountList.Count == 1 && accountList[0]?.Password == "old", "Add stores a value copy");
stored.Password = "mutable stored value";
Require(accountList[0]?.Password == "mutable stored value", "index returns stored entry");
Require(accountList[-1] is null && accountList[1] is null, "bad item indexes return null");
accountList.SetCapacity(8);
Require(accountList.Snapshot().Count == 1, "snapshot count");
accountList.Clear();
Require(accountList.Count == 0, "clear releases entries");

Require(AccountDatabase<AccountInfo>.CheckAccountName("abc_9"), "legacy account characters");
Require(AccountDatabase<AccountInfo>.CheckAccountName("啊"), "legacy GBK byte-pair account character");
Require(!AccountDatabase<AccountInfo>.CheckAccountName("bad/name"), "invalid account punctuation");
Require(!AccountDatabase<AccountInfo>.CheckAccountName(string.Empty), "empty account rejected");

var backend = new FakeBackend();
var db = new AccountDatabase<AccountInfo>("accounts.db", backend);
var messages = new List<string>();
db.ErrorSink = messages.Add;
Require(db.FileName == "accounts.db", "filename pass-through");
db.Init();
Require(backend.Initialized, "Init forwards to backend");
Require(db.GetAccount("demo", out var found) && found.AccountName == "demo", "get forwards result");
Require(!db.GetAccount("missing", out var missing) && missing.AccountName == "", "not-found output defaults");
var existing = new AccountInfo { AccountName = "existing", Password = "keep" };
Require(!db.TryGetAccount("missing", ref existing) && existing.AccountName == "existing" && existing.Password == "keep",
    "var-style facade miss preserves the existing account");
Require(db.GetAccountByPhone("123", out _) && db.GetAccountByQuick("u", "c", out _), "alternate lookups");
Require(db.FindAccount("d", accountList) == 1 && accountList[0]?.AccountName == "demo", "find fills account list");
Require(db.UpdateAccount(found, AccountUpdateField.PartField), "update mode forwards");
var statuses = new AccountNameStatusList();
statuses.AddObject("stale", -9);
db.GetAllAccount(statuses);
Require(statuses.Count == 2 && statuses[0].AccountName == "one" && statuses[1].DisableValue == 1,
    "get all clears and returns raw disable values");
Require(db.EnabledAccounts(statuses, true), "enabled accounts forwards");
Require(db.CheckAccountExists("demo") && db.AddAccount(found) && db.UnlockAccount("demo"), "mutation methods forward");
db.RunStoreMaintenance();
Require(backend.RunCount == 1, "Run virtual forwarding");

backend.ThrowOnGet = true;
Require(!db.GetAccount("throw", out var afterError) && afterError is null, "provider exception fallback");
Require(!db.TryGetAccount("throw", ref existing) && existing.AccountName == "existing" && existing.Password == "keep",
    "var-style facade query failure preserves the existing account");
Require(messages.SequenceEqual(new[] { "db failure", "db failure" }), "provider exception forwarded to MainOutMessage seam");
backend.ThrowOnGet = false;

backend.ThrowOnFacadeCall = true;
int errorsBeforeFacadeFailures = messages.Count;
Require(db.FindAccount("failure", accountList) == 0, "find provider exception returns source-compatible zero fallback");
Require(db.UpdateAccount(found, AccountUpdateField.AllField) is false, "update provider exception returns false");
var statusesAfterFailure = new AccountNameStatusList();
statusesAfterFailure.AddObject("stale", 99);
db.GetAllAccount(statusesAfterFailure);
Require(statusesAfterFailure.Count is >= 0,
    "void list query suppresses provider exceptions; output contents remain backend-defined on failure");
Require(!db.EnabledAccounts(statuses, true), "enable provider exception returns false");
Require(!db.CheckAccountExists("failure"), "exists provider exception returns false");
Require(!db.AddAccount(found), "insert provider exception returns false");
Require(!db.UnLockAccount("failure"), "unlock provider exception returns false");
Require(messages.Count == errorsBeforeFacadeFailures + 7 && messages.Skip(errorsBeforeFacadeFailures).All(x => x == "db failure"),
    "each guarded Delphi facade operation reports the provider exception to MainOutMessage seam");
backend.ThrowOnFacadeCall = false;

backend.DelayCalls = true;
var calls = Enumerable.Range(0, 12).Select(i => Task.Run(() => db.CheckAccountExists(i.ToString()))).ToArray();
Task.WaitAll(calls);
Require(backend.MaxConcurrentCalls == 1, "database operations serialized");
db.Fainal();
Require(!backend.Initialized && backend.FinalCount == 1, "Fainal forwards");
db.Dispose();
Require(backend.FinalCount == 2, "BeforeDestruction finalizes provider again");

Console.WriteLine("AccountDB facade, account list, validation and locking checks passed.");

sealed class FakeBackend : IAccountDatabaseBackend<AccountInfo>
{
    private int _active;
    public bool Initialized { get; private set; }
    public int FinalCount { get; private set; }
    public int RunCount { get; private set; }
    public int MaxConcurrentCalls { get; private set; }
    public bool ThrowOnGet { get; set; }
    public bool ThrowOnFacadeCall { get; set; }
    public bool DelayCalls { get; set; }
    public void Init() => Initialized = true;
    public void Final() { Initialized = false; FinalCount++; }
    public bool GetAccountByQuick(string uid, string id, out AccountInfo account) => GetAccount(uid + id, out account);
    public bool GetAccountByPhone(string phone, out AccountInfo account) => GetAccount(phone, out account);
    public bool GetAccount(string accountName, out AccountInfo account)
    {
        Enter();
        try
        {
            if (ThrowOnGet) throw new InvalidOperationException("db failure");
            account = accountName == "missing" ? new AccountInfo() : new AccountInfo { AccountName = "demo" };
            return accountName != "missing";
        }
        finally { Exit(); }
    }
    public int FindAccount(string accountName, AccountList<AccountInfo> accountList)
    {
        FailIfRequested();
        accountList.Clear();
        accountList.Add(new AccountInfo { AccountName = "demo" });
        return accountList.Count;
    }
    public bool UpdateAccount(AccountInfo account, AccountUpdateField updateField)
    {
        FailIfRequested();
        return updateField == AccountUpdateField.PartField;
    }
    public void GetAllAccount(AccountNameStatusList accountList)
    {
        FailIfRequested();
        accountList.Clear(); accountList.AddObject("one", 0); accountList.AddObject("two", 1);
    }
    public bool EnabledAccounts(AccountNameStatusList accountList, bool enabled) { FailIfRequested(); return enabled && accountList.Count == 2; }
    public bool CheckAccountExists(string accountName) { FailIfRequested(); Enter(); try { return true; } finally { Exit(); } }
    public bool AddAccount(AccountInfo account) { FailIfRequested(); return true; }
    public bool UnlockAccount(string accountName) { FailIfRequested(); return true; }
    public void Run() => RunCount++;
    private void Enter()
    {
        int active = Interlocked.Increment(ref _active);
        MaxConcurrentCalls = Math.Max(MaxConcurrentCalls, active);
        if (DelayCalls) Thread.Sleep(4);
    }
    private void Exit() => Interlocked.Decrement(ref _active);
    private void FailIfRequested()
    {
        if (ThrowOnFacadeCall) throw new InvalidOperationException("db failure");
    }
}
