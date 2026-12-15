using System.Text.Json;
using GameOfGeeM2.CSharp.LoginGate;
using GameOfGeeM2.CSharp.LoginSrv;
using System.Windows.Forms;
using SelGate = GameOfGeeM2.CSharp.SelGate;
using LoginWinSock = GameOfGeeM2.CSharp.LoginGate.WinSock2;
using SelWinSock = GameOfGeeM2.CSharp.SelGate.WinSock2;
using ClientWinSock = GameOfGeeM2.CSharp.ClientHge.WinSock2;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static string ReadSource(string name) =>
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

static string ProjectRoot()
{
    DirectoryInfo? directory = new(AppContext.BaseDirectory);
    while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "staged")))
        directory = directory.Parent;
    return directory?.FullName ?? throw new DirectoryNotFoundException("Could not locate CSharpPort project root.");
}

static void CheckAssignedFiles()
{
    using JsonDocument manifest = JsonDocument.Parse(ReadSource("audit-assignments.json"));
    JsonElement task = manifest.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "037");
    var expected = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["LoginGate\\ThreadPool.pas"] = ["CSharpPort\\staged\\LoginGate\\ThreadPool.cs", "CSharpPort\\staged\\SelGate\\ThreadPool.cs"],
        ["LoginGate\\uDep.pas"] = ["CSharpPort\\staged\\LoginGate\\uDep.cs"],
        ["LoginGate\\WinSock2.pas"] = ["CSharpPort\\staged\\Client-HGE\\WinSock2.cs", "CSharpPort\\staged\\LoginGate\\WinSock2.cs", "CSharpPort\\staged\\SelGate\\WinSock2.cs"],
        ["LoginSrv\\AccountDB.pas"] = ["CSharpPort\\staged\\LoginSrv\\AccountDB.cs"],
        ["LoginSrv\\BasicSet.pas"] = ["CSharpPort\\staged\\LoginSrv\\BasicSet.cs"]
    };

    var actual = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
    foreach (JsonElement file in task.GetProperty("files").EnumerateArray())
    {
        string source = file.GetProperty("source").GetString()!;
        actual[source] = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(path => path.GetString()!).ToArray();
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, "Delphi" + source.Replace('\\', '_'))),
            $"Delphi source is included: {source}");
    }

    Check(actual.Count == expected.Count, "task 037 has exactly its five assigned Delphi sources");
    foreach ((string source, string[] candidates) in expected)
    {
        Check(actual.TryGetValue(source, out string[]? listed) && listed!.SequenceEqual(candidates, StringComparer.OrdinalIgnoreCase),
            $"audit assignment lists the expected staged candidates for {source}");
        foreach (string candidate in candidates)
        {
            string relative = candidate.Replace("CSharpPort\\", "").Replace('\\', Path.DirectorySeparatorChar);
            string staged = Path.Combine(ProjectRoot(), relative);
            Check(File.Exists(staged), $"staged candidate exists: {candidate}");
        }
    }
}

static void CheckSourceContracts()
{
    string threadPool = ReadSource("DelphiLoginGate_ThreadPool.pas");
    string dep = ReadSource("DelphiLoginGate_uDep.pas");
    string winsock = ReadSource("DelphiLoginGate_WinSock2.pas");
    string selWinsock = ReadSource("DelphiSelGate_WinSock2.pas");
    string account = ReadSource("DelphiLoginSrv_AccountDB.pas");
    string settings = ReadSource("DelphiLoginSrv_BasicSet.pas");
    string settingsDfm = ReadSource("DelphiLoginSrv_BasicSet.dfm");
    string loginMain = ReadSource("DelphiLoginSrv_LMain.pas");

    Check(threadPool.Contains("CREATE_SUSPENDED", StringComparison.Ordinal) &&
          threadPool.Contains("procedure TBaseThread.AfterConstruction", StringComparison.Ordinal) &&
          threadPool.Contains("procedure TBaseThread.CleanupThread", StringComparison.Ordinal),
        "active Delphi TBaseThread creates suspended and starts after construction with cleanup");
        Check(dep.Contains("SetProcessDEPPolicy(dep_flags)", StringComparison.Ordinal) &&
          dep.Contains("NtSetInformationProcess(GetCurrentProcess()", StringComparison.Ordinal) &&
          dep.Contains("SetCurrentProcessDEP(DEP_DISABLED)", StringComparison.Ordinal),
        "Delphi DEP helper tries Kernel32, falls back to ntdll, and initializes disabled");
    foreach (string source in new[] { winsock, selWinsock })
        Check(source.Contains("FD_SETSIZE = 64", StringComparison.Ordinal) &&
              source.Contains("if FDSet.fd_count < FD_SETSIZE then", StringComparison.Ordinal) &&
              source.Contains("FDSet.fd_array[FDSet.fd_count] := Socket", StringComparison.Ordinal),
            "Delphi FD_SET appends duplicates and silently stops at 64 entries");
    Check(account.Contains("InitializeCriticalSection(FCriticalSection)", StringComparison.Ordinal) &&
          account.Contains("EnterCriticalSection(FCriticalSection)", StringComparison.Ordinal) &&
          account.Contains("DoGetAccountByQuick", StringComparison.Ordinal) &&
          account.Contains("DoEnabledAccounts", StringComparison.Ordinal),
        "Delphi account facade owns a critical section around provider operations");
    Check(settings.Contains("g_Config.boEnableGetbackPassword := CheckBoxEnableGetbackPassword.Checked", StringComparison.Ordinal) &&
          settings.Contains("if g_ControlIPList.IndexOf(sIPaddress) < 0 then", StringComparison.Ordinal) &&
          settings.Contains("procedure TFrmBasicSet.ButtonSaveClick", StringComparison.Ordinal) &&
          settingsDfm.Contains("OnCreate = FormCreate", StringComparison.Ordinal) &&
          !settingsDfm.Contains("OnShow =", StringComparison.Ordinal) &&
          loginMain.Contains("FrmBasicSet.OpenBasicSet()", StringComparison.Ordinal),
        "Delphi settings change account-recovery config, de-duplicate control IPs, and persist on Save");

    string accountCandidate = File.ReadAllText(Candidate("LoginSrv", "AccountDB.cs"));
    string settingsCandidate = File.ReadAllText(Candidate("LoginSrv", "BasicSet.cs"));
    Check(accountCandidate.Contains("lock (_gate)", StringComparison.Ordinal) &&
          accountCandidate.Contains("_backend.GetAccountByQuick", StringComparison.Ordinal) &&
          accountCandidate.Contains("ErrorSink?.Invoke(exception.Message)", StringComparison.Ordinal),
        "account candidate serializes operations, delegates to the backend, and reports provider errors");
    Check(settingsCandidate.Contains("_config.boEnableGetbackPassword = v", StringComparison.Ordinal) &&
          settingsCandidate.Contains("addresses.Contains(address, StringComparer.OrdinalIgnoreCase)", StringComparison.Ordinal) &&
          settingsCandidate.Contains("_host.WriteConfig(_config)", StringComparison.Ordinal),
        "settings candidate maps recovery permission, duplicate IP detection, and Save persistence");
    Check(!settingsCandidate.Contains("Load +=", StringComparison.Ordinal) &&
          !settingsCandidate.Contains("Load += (_, _) => OpenBasicSet()", StringComparison.Ordinal),
        "BasicSet does not reopen its modal entry point from the WinForms Load event; the caller owns OpenBasicSet");

    string loginPoolCandidate = File.ReadAllText(Candidate("LoginGate", "ThreadPool.cs"));
    string selPoolCandidate = File.ReadAllText(Candidate("SelGate", "ThreadPool.cs"));
    Check(loginPoolCandidate.Contains("class TBaseThread", StringComparison.Ordinal) &&
          selPoolCandidate.Contains("class TBaseThread", StringComparison.Ordinal),
        "both thread-pool candidates expose the active Delphi base-thread port");
    foreach (string candidate in new[]
    {
        Candidate("LoginGate", "uDep.cs"), Candidate("LoginGate", "WinSock2.cs"),
        Candidate("Client-HGE", "WinSock2.cs"), Candidate("SelGate", "WinSock2.cs"),
        Candidate("LoginSrv", "AccountDB.cs"), Candidate("LoginSrv", "BasicSet.cs")
    })
        Check(new FileInfo(candidate).Length > 0, $"candidate is nonempty: {Path.GetFileName(candidate)}");
}

static string Candidate(string area, string file) => Path.Combine(ProjectRoot(), "staged", area, file);

static void CheckDepPolicy()
{
    var api = new FakeDepApi { PolicyResult = false, NtResult = 0 };
    Check(DepPolicy.SetCurrentProcessDEP(DepEnforcement.DEP_DISABLED, api), "DEP ntdll fallback accepts S_OK");
    Check(api.PolicyFlags == 0 && api.ExecuteFlags == 2 && api.Calls.SequenceEqual(["kernel", "ntdll"]),
        "DEP disabled flag mappings and Kernel32-before-ntdll fallback order");

    api = new FakeDepApi { PolicyResult = true, NtResult = -1 };
    Check(DepPolicy.SetCurrentProcessDEP(DepEnforcement.DEP_ENABLED, api), "successful Kernel32 DEP call returns immediately");
    Check(api.PolicyFlags == 3 && api.ExecuteFlags is null && api.Calls.SequenceEqual(["kernel"]),
        "DEP enabled mapping disables ATL thunk emulation and skips fallback on success");

    api = new FakeDepApi { PolicyResult = null, NtResult = 0 };
    Check(DepPolicy.SetCurrentProcessDEP(DepEnforcement.DEP_ENABLED_ATL7_COMPAT, api), "ATL7 DEP mode supports ntdll fallback");
    Check(api.PolicyFlags == 1 && api.ExecuteFlags == 13, "ATL7 compatibility DEP flag mappings");

    api = new FakeDepApi { PolicyResult = true, NtResult = 0 };
    Check(!DepPolicy.SetCurrentProcessDEP((DepEnforcement)99, api) && api.Calls.Count == 0,
        "unsupported DEP mode exits without invoking either native API");
}

static void CheckFdSets()
{
    var client = ClientWinSock.LegacyFdSet32.Create();
    ClientWinSock.FD_SET(17, ref client);
    ClientWinSock.FD_SET(17, ref client);
    Check(client.Count == 2 && ClientWinSock.FD_ISSET(17, client), "Client-HGE FD_SET preserves duplicate sockets");
    for (uint i = 0; i < 70; i++) ClientWinSock.FD_SET(i, ref client);
    Check(client.Count == 64, "Client-HGE FD_SET silently caps at 64");

    var login = default(GameOfGeeM2.CSharp.LoginGate.TFDSet);
    LoginWinSock.FD_SET(17, ref login);
    LoginWinSock.FD_SET(17, ref login);
    Check(login.fd_array.Length == 64 && login.fd_count == 2 && LoginWinSock.FD_ISSET(17, login),
        "LoginGate FD_SET handles zero-initialized TFDSet and preserves duplicates");
    for (nuint i = 0; i < 70; i++) LoginWinSock.FD_SET(i, ref login);
    Check(login.fd_count == 64, "LoginGate FD_SET silently caps at 64");

    var sel = SelWinSock.TFDSet.Create();
    sel.Add(17);
    sel.Add(17);
    for (uint i = 0; i < 70; i++) sel.Add(i);
    Check(sel.fd_count == 64 && sel.Contains(17), "SelGate FD_SET appends duplicates and silently caps at 64");
    Check(LoginWinSock.htons(0x1234) == 0x3412, "WinSock host-to-network 16-bit conversion");
}

static void CheckThreadCandidates()
{
    var loginCallback = new LoginThreadCallback();
    using (var thread = new TBaseThread(loginCallback, start: true))
    {
        Check(loginCallback.Completed.Wait(TimeSpan.FromSeconds(5)), "LoginGate TBaseThread starts its interface callback");
        Check(SpinWait.SpinUntil(() => thread.Exited, TimeSpan.FromSeconds(5)) && loginCallback.Calls == 1,
            "LoginGate TBaseThread exits after the callback sets its termination flag");
    }

    var selCallback = new SelThreadCallback();
    using (var thread = new SelGate.TBaseThread(selCallback, start: true))
    {
        thread.AfterConstruction();
        Check(selCallback.Completed.Wait(TimeSpan.FromSeconds(5)), "SelGate TBaseThread starts its interface callback");
        Check(SpinWait.SpinUntil(() => thread.Exited, TimeSpan.FromSeconds(5)) && selCallback.Calls == 1,
            "SelGate TBaseThread exits after the callback sets its termination flag");
    }
}

static void CheckAccountContract()
{
    var list = new AccountList<AccountInfo>(account => new AccountInfo
    {
        AccountName = account.AccountName,
        Password = account.Password
    });
    var input = new AccountInfo { AccountName = "alice", Password = "first" };
    AccountInfo stored = list.Add(input);
    input.Password = "changed";
    Check(list.Count == 1 && stored.Password == "first" && list[-1] is null,
        "TAccountList.Add owns a record copy and invalid index returns nil");
    list.SetCapacity(8);
    Check(list.Snapshot().Single().AccountName == "alice", "TAccountList capacity adjustment retains records");

    var statuses = new AccountNameStatusList();
    statuses.AddObject("alice", -2);
    Check(statuses.Count == 1 && statuses[0] == new AccountNameStatus("alice", -2),
        "TStrings result adapter preserves account name and raw status value");

    var backend = new ProbeAccountBackend();
    using var database = new AccountDatabase<AccountInfo>("ignored", backend);
    var reports = new List<string>();
    database.ErrorSink = reports.Add;
    Task.WaitAll(Enumerable.Range(0, 8).Select(index => Task.Run(() =>
    {
        bool found = database.GetAccountByQuick("uid" + index, "id", out _);
        Check(found, "account provider lookup succeeds");
    })).ToArray());
    Check(backend.MaxConcurrentCalls == 1, "TAccountDB serializes provider calls under its critical section");
    backend.ThrowOnLookup = true;
    Check(!database.GetAccountByQuick("uid", "id", out _) && reports.SequenceEqual(["provider failure"]),
        "TAccountDB catches provider errors and reports their message");
    database.Dispose();
    Check(backend.FinalCalls == 1, "TAccountDB finalizes its provider before destruction");
}

static void CheckBasicSettingsContract()
{
    var host = new ProbeSettingsHost();
    host.Config.boEnableGetbackPassword = false;
    using var form = new BasicSetForm(host);
    typeof(BasicSetForm).GetMethod("LoadFromModel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
        .Invoke(form, null);
    var controls = (Dictionary<string, Control>)typeof(BasicSetForm)
        .GetField("_controls", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
        .GetValue(form)!;
    var recovery = (CheckBox)controls["GetbackPassword"];
    recovery.Checked = true;
    Check(host.Config.boEnableGetbackPassword && form.SaveEnabled,
        "BasicSet recovery checkbox updates the corresponding config field");
    typeof(BasicSetForm).GetMethod("SaveSettings", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
        .Invoke(form, null);
    Check(host.Writes == 1 && !form.SaveEnabled, "BasicSet Save persists configuration and disables Save");
}

CheckAssignedFiles();
CheckSourceContracts();
CheckDepPolicy();
CheckFdSets();
CheckAccountContract();
CheckBasicSettingsContract();
CheckThreadCandidates();
Console.WriteLine("Wave13 manifest task 037 checks passed.");

sealed class FakeDepApi : IProcessDepApi
{
    public bool? PolicyResult { get; init; }
    public int? NtResult { get; init; }
    public uint? PolicyFlags { get; private set; }
    public uint? ExecuteFlags { get; private set; }
    public List<string> Calls { get; } = [];
    public bool? SetProcessDepPolicy(uint flags) { Calls.Add("kernel"); PolicyFlags = flags; return PolicyResult; }
    public int? SetCurrentProcessExecuteFlags(uint flags) { Calls.Add("ntdll"); ExecuteFlags = flags; return NtResult; }
}

sealed class LoginThreadCallback : IBaseThread
{
    public int Calls;
    public ManualResetEventSlim Completed { get; } = new();
    public void CloseThread() { }
    public void BaseThreadRun(ref bool terminated) { Interlocked.Increment(ref Calls); terminated = true; Completed.Set(); }
}

sealed class SelThreadCallback : SelGate.IBaseThread
{
    public int Calls;
    public ManualResetEventSlim Completed { get; } = new();
    public void CloseThread() { }
    public void BaseThreadRun(ref bool terminated) { Interlocked.Increment(ref Calls); terminated = true; Completed.Set(); }
}

sealed class ProbeAccountBackend : IAccountDatabaseBackend<AccountInfo>
{
    private int _active;
    private int _maxConcurrent;
    public int MaxConcurrentCalls => Volatile.Read(ref _maxConcurrent);
    public bool ThrowOnLookup { get; set; }
    public int FinalCalls { get; private set; }
    public void Init() { }
    public void Final() => FinalCalls++;
    public bool GetAccountByQuick(string uid, string id, out AccountInfo account)
    {
        int active = Interlocked.Increment(ref _active);
        UpdateMaximum(active);
        try
        {
            Thread.Sleep(10);
            if (ThrowOnLookup) throw new InvalidOperationException("provider failure");
            account = new AccountInfo { AccountName = uid + id };
            return true;
        }
        finally { Interlocked.Decrement(ref _active); }
    }
    public bool GetAccountByPhone(string phone, out AccountInfo account) { account = new(); return false; }
    public bool GetAccount(string accountName, out AccountInfo account) { account = new(); return false; }
    public int FindAccount(string accountName, AccountList<AccountInfo> accountList) => 0;
    public bool UpdateAccount(AccountInfo account, AccountUpdateField updateField) => false;
    public void GetAllAccount(AccountNameStatusList accountList) { }
    public bool EnabledAccounts(AccountNameStatusList accountList, bool enabled) => false;
    public bool CheckAccountExists(string accountName) => false;
    public bool AddAccount(AccountInfo account) => false;
    public bool UnlockAccount(string accountName) => false;
    public void Run() { }
    private void UpdateMaximum(int value)
    {
        int observed;
        do
        {
            observed = Volatile.Read(ref _maxConcurrent);
            if (observed >= value) return;
        } while (Interlocked.CompareExchange(ref _maxConcurrent, value, observed) != observed);
    }
}

sealed class ProbeSettingsHost : IBasicSettingsHost
{
    public LSShare.TConfig Config { get; } = new();
    public int Writes { get; private set; }
    public IReadOnlyList<string> GetControlIpList() => Array.Empty<string>();
    public void WithLockedControlIpList(Action<IList<string>> transaction) => transaction(new List<string>());
    public void SaveControlIpList(IReadOnlyList<string> addresses) { }
    public IReadOnlyList<string> GetDisablePasswordList() => Array.Empty<string>();
    public void SaveDisablePasswordList(IReadOnlyList<string> passwords) { }
    public void WriteConfig(LSShare.TConfig config) => Writes++;
}
