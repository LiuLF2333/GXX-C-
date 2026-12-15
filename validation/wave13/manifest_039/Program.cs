using System.Reflection;
using System.Text;
using System.Text.Json;
using GameOfGeeM2.CSharp.LoginSrv;

var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
    "..", "..", "..", "..", "..", "..", "..", ".."));
var sourceRoot = Path.Combine(repoRoot, "GameOfGeeM2", "LoginSrv");
var portRoot = Path.Combine(repoRoot, "GameOfGeeM2", "CSharpPort");
CheckManifest(sourceRoot, portRoot);
CheckDelphiContracts(sourceRoot);
CheckMySqlCandidate(sourceRoot, portRoot);
CheckSessionIdInitialization();
CheckMyDateConversion(sourceRoot);
CheckAccountDatabaseTick();
CheckMonitorFormatting();
await CheckMasSockDefaults();
Console.WriteLine("Wave13 manifest task 039 checks passed.");

static void CheckManifest(string sourceRoot, string portRoot)
{
    using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
    JsonElement task = manifest.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "039");
    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["LoginSrv\\LMain.pas"] = ["CSharpPort\\staged\\LoginSrv\\LMain.cs"],
        ["LoginSrv\\LSShare.pas"] = ["CSharpPort\\staged\\LoginSrv\\LSShare.cs"],
        ["LoginSrv\\MasSock.pas"] = ["CSharpPort\\staged\\LoginSrv\\MasSock.cs"],
        ["LoginSrv\\MonSoc.pas"] = ["CSharpPort\\staged\\LoginSrv\\MonSoc.cs"],
        ["LoginSrv\\MySqlAccountDB.pas"] = ["CSharpPort\\staged\\LoginSrv\\MySqlAccountDB.cs"]
    };
    var actual = new Dictionary<string, string[]>(StringComparer.Ordinal);
    foreach (JsonElement file in task.GetProperty("files").EnumerateArray())
    {
        string source = file.GetProperty("source").GetString()!;
        actual.Add(source, file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(path => path.GetString()!).ToArray());
    }
    Check(actual.Count == expected.Count && expected.All(pair =>
            actual.TryGetValue(pair.Key, out string[]? candidates) && pair.Value.SequenceEqual(candidates)),
        "task 039 assignment must match the five reviewed source/candidate pairs");

    foreach ((string source, string[] candidates) in expected)
    {
        Check(File.Exists(Path.Combine(sourceRoot, Path.GetFileName(source))), $"Delphi source exists: {source}");
        foreach (string candidate in candidates)
        {
            string relative = candidate.Replace("CSharpPort\\", "", StringComparison.Ordinal)
                .Replace('\\', Path.DirectorySeparatorChar);
            Check(File.Exists(Path.Combine(portRoot, relative)), $"staged candidate exists: {candidate}");
        }
    }
}

static void CheckDelphiContracts(string sourceRoot)
{
    string lmain = File.ReadAllText(Path.Combine(sourceRoot, "LMain.pas"));
    string share = File.ReadAllText(Path.Combine(sourceRoot, "LSShare.pas"));
    string mas = File.ReadAllText(Path.Combine(sourceRoot, "MasSock.pas"));
    string monitor = File.ReadAllText(Path.Combine(sourceRoot, "MonSoc.pas"));
    string mysql = File.ReadAllText(Path.Combine(sourceRoot, "MySqlAccountDB.pas"));
    string timer1 = Section(lmain, "procedure TFrmMain.Timer1Timer(Sender: TObject);", "procedure TFrmMain.StartTimerTimer(Sender: TObject);");
    string execTimer = Section(lmain, "procedure TFrmMain.ExecTimerTimer(Sender: TObject);", "procedure TFrmMain.Memo1DblClick(Sender: TObject);");

    Contains(lmain, "nSessionIdx := 1;", "FormCreate initializes the session counter to one");
    Contains(share, "Inc(nSessionIdx);", "GetSessionID increments before returning");
    Contains(share, "if nSessionIdx >= High(Integer)", "GetSessionID wraps at High(Integer)");
    Contains(lmain, "if bo470D20 and not g_boDataDBReady then", "ExecTimer only gates re-entry when data DB is unavailable");
    Contains(timer1, "if g_AccountDB <> nil", "Timer1 checks for an account database");
    Contains(timer1, "g_AccountDB.Run;", "Timer1 runs the account database after maintenance");
    Check(!execTimer.Contains("g_AccountDB.Run;", StringComparison.Ordinal), "ExecTimer only performs ProcessGate re-entry protection");
    Contains(mas, "if UserLimit[I].nLimitCountMin > UserLimit[I].nLimitCountMax", "user limit checks the refreshed count against its maximum");
    Contains(mas, "if (GetDecodeSize(Length(sMsg)) = SizeOf(TAccountInfo2))", "account-update message requires the packed source record size");
    Contains(monitor, "if (GetTickCount - MsgServer.dwKeepAliveTick) < 30000 then", "monitor status uses a strict 30-second keepalive threshold");
    Contains(monitor, "exit;\r\n  Config := @g_Config;", "monitor StartService exits before enabling the listener");
    Contains(mysql, "FDB.CharacterSetName := 'utf8';", "MySQL initialization selects utf8");
    Contains(mysql, "from Account where Account LIKE ?", "MySQL account search is prefix-matched by the caller value");
    Contains(mysql, "FDB.StartTransaction;", "bulk account enablement starts a transaction");
    Contains(mysql, "FDB.Commit;", "bulk account enablement commits after statements");
    Contains(mysql, "FDB.Rollback;", "bulk account enablement rolls back on errors");
}

static void CheckSessionIdInitialization()
{
    Equal(2, LSShare.GetSessionID(), "first session id follows FormCreate's initial value of one");
    Equal(3, LSShare.GetSessionID(), "session id increments for the next request");
    FieldInfo counter = typeof(LSShare).GetField("_sessionIdx", BindingFlags.Static | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("LSShare session counter field missing");
    counter.SetValue(null, int.MaxValue - 1);
    Equal(2, LSShare.GetSessionID(), "session counter resets to two at High(Integer)");
}

static void CheckMyDateConversion(string sourceRoot)
{
    string share = File.ReadAllText(Path.Combine(sourceRoot, "LSShare.pas"));
    string sourceFunction = Section(share, "function MyDate2Date(dt: Integer): TDateTime;", "function GetCodeMsgSize(X: Double): Integer;");
    Contains(sourceFunction, "Result := 0;", "Delphi date conversion initializes to TDateTime zero");
    Contains(sourceFunction, "TryEncodeDate(Y, M, D, Result);", "Delphi leaves the initialized date result on invalid input");

    DateTime zeroDate = new(1899, 12, 30);
    Equal(zeroDate, LSShare.MyDate2Date(0), "zero date sentinel matches Delphi TDateTime zero");
    Equal(zeroDate, LSShare.MyDate2Date(10000000), "threshold date sentinel matches Delphi TDateTime zero");
    Equal(zeroDate, LSShare.MyDate2Date(20240230), "invalid day preserves Delphi TDateTime zero");
    Equal(zeroDate, LSShare.MyDate2Date(20241301), "invalid month preserves Delphi TDateTime zero");
    Equal(zeroDate, LSShare.MyDate2Date(int.MaxValue), "out-of-range year preserves Delphi TDateTime zero");
    Equal(new DateTime(2024, 2, 29), LSShare.MyDate2Date(20240229), "valid leap day converts as Delphi date");
}

static void CheckMySqlCandidate(string sourceRoot, string portRoot)
{
    string source = File.ReadAllText(Path.Combine(sourceRoot, "MySqlAccountDB.pas"));
    string candidate = File.ReadAllText(Path.Combine(portRoot, "staged", "LoginSrv", "MySqlAccountDB.cs"));
    Contains(source, "from Account where MobilePhone = ?", "Delphi phone lookup uses MobilePhone");
    Contains(candidate, "from Account where MobilePhone = @p0", "managed phone lookup uses MobilePhone");
    Contains(source, "from Account where UID = ? and CID = ?", "Delphi quick lookup uses UID and CID");
    Contains(candidate, "from Account where UID = @p0 and CID = @p1", "managed quick lookup uses UID and CID");
    Contains(source, "BindParamText(0, AccountName + '%');", "Delphi prefix search appends a LIKE wildcard");
    Contains(candidate, "prefix + \"%\"", "managed prefix search appends a LIKE wildcard");
    Contains(source, "FDB.CharacterSetName := 'utf8';", "Delphi initializes the connection character set");
    Contains(candidate, "command.CommandText = \"SET NAMES utf8\"", "managed initialization selects the same character set");
    Contains(candidate, "LastActionTick = 0, ErrorCount = 0", "managed unlock resets the same lock fields");
    Contains(source, "LastActionTick = 0, '", "Delphi unlock clears the last-action tick");
    Contains(source, "ErrorCount = 0 '", "Delphi unlock clears the error count");
    Contains(candidate, "transaction.Commit();", "managed bulk-enable commits after updates");
    Contains(candidate, "transaction.Rollback();", "managed bulk-enable rolls back on exceptions");
    Contains(candidate, "Stopwatch.GetElapsedTime(_lastRequestTimestamp) < TimeSpan.FromMinutes(10)",
        "managed keepalive waits for ten idle minutes");
    Contains(source, "GetTickCount - FLastRequestTick >= 10 * 60000", "Delphi keepalive waits for ten idle minutes");
}

static void CheckAccountDatabaseTick()
{
    var host = new MainHost();
    using var lifecycle = new LoginSrvMainLifecycle(host);
    Equal(LoginSrvStartupResult.Started, lifecycle.Start(), "LMain starts after the host reports ready");
    lifecycle.RunAccountDatabaseTick(dataDatabaseReady: false);
    Equal(1, host.Database.Runs, "ExecTimer runs the account DB when ready flag is false and no tick is re-entering");
    lifecycle.RunAccountDatabaseTick(dataDatabaseReady: true);
    Equal(2, host.Database.Runs, "ExecTimer continues account DB maintenance when ready flag is true");
}

static void CheckMonitorFormatting()
{
    var host = new MonitorHost
    {
        Tick = 50,
        Servers =
        [
            new MonitoredServerStatus("Realm", 2, 17, unchecked(50u - 29_999u)),
            new MonitoredServerStatus("Old", 3, 8, unchecked(50u - 30_000u)),
            new MonitoredServerStatus("", 0, 0, 0)
        ]
    };
    var monitor = new TFrmMonSoc(host);
    monitor.FormCreate();
    Check(!monitor.MonSocketActive, "FormCreate leaves the monitor socket inactive");
    monitor.StartService();
    Check(!monitor.MonSocketActive, "Delphi StartService is an immediate no-op");
    string payload = monitor.MonTimerTimer();
    // Delphi assigns (rather than appends) the empty-slot marker, so a trailing
    // blank server replaces the accumulated status text for this timer tick.
    Equal("3;-/-/-/-;", payload, "monitor timer formats status and strict timeout boundary");
    Equal(payload, host.Connection.LastSent, "monitor timer broadcasts the same payload");
}

static async Task CheckMasSockDefaults()
{
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    var options = new MasSockOptions
    {
        TextEncoding = Encoding.GetEncoding(936),
        UpdateCodec = new Win32AccountInfoUpdateCodec(Encoding.GetEncoding(936))
    };
    await using var service = new MasSockService(options, new MasHost());
    Check(service.CheckReadyServers(), "zero configured ready-server threshold is ready with an empty list");
    Equal(0, service.GetOnlineHumCount(), "empty game-center server list has zero online users");
    Check(service.IsNotUserFull("unconfigured"), "unconfigured user limit permits the server");
    Equal(0, service.ServerStatus("unconfigured"), "offline server status is zero");
}

static void Contains(string text, string value, string message) =>
    Check(text.Contains(value, StringComparison.Ordinal), message);

static string Section(string text, string start, string end)
{
    int startIndex = text.IndexOf(start, StringComparison.Ordinal);
    if (startIndex < 0) throw new InvalidOperationException("Missing Delphi section: " + start);
    int endIndex = text.IndexOf(end, startIndex + start.Length, StringComparison.Ordinal);
    if (endIndex < 0) throw new InvalidOperationException("Missing Delphi section boundary: " + end);
    return text[startIndex..endIndex];
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"FAILED: {message}; expected {expected}, got {actual}");
}

sealed class MainDatabase : ILoginSrvAccountDatabase
{
    public int Runs { get; private set; }
    public void Initialize() { }
    public void Run() => Runs++;
    public void Dispose() { }
}

sealed class MainHost : ILoginSrvMainHost
{
    public MainDatabase Database { get; } = new();
    public string ServerName => "Realm";
    public string GateAddress => "127.0.0.1";
    public int GatePort => 5500;
    public int ControlPort => 0;
    public LoginSrvDatabaseOptions DatabaseOptions => new(0, "accounts.db", "", 0, "", "", "");
    public bool ApplicationTerminated => false;
    public void DisableStartTimer() { }
    public nint GetMainWindowHandle() => 123;
    public void SendGameCenterNotice(LoginSrvStartupNotice notice, string text) { }
    public void InitializeConfig() { }
    public void LoadConfig() { }
    public void UninitializeConfig() { }
    public ILoginSrvAccountDatabase CreateSqliteAccountDatabase(string databaseFile) => Database;
    public ILoginSrvAccountDatabase CreateMySqlAccountDatabase(LoginSrvDatabaseOptions options) => Database;
    public void StartParseWorker() { }
    public void StartMonitorService() { }
    public void StartMasService() { }
    public bool CheckReadyServers() => true;
    public void ProcessUiMessages() { }
    public void SleepOneMillisecond() { }
    public void SetCaption(string caption) { }
    public void AppendLog(string line) { }
    public void SetLoginListenerActive(bool active) { }
    public void SetLoginListenerEndpoint(string address, int port) { }
    public void SetControlListenerActive(bool active) { }
    public void SetControlListenerEndpoint(string address, int port) { }
    public void ClearControlSessions() { }
    public void EnableExecutionTimer() { }
}

sealed class MonitorConnection : IMonSocConnection
{
    public string LastSent { get; private set; } = "";
    public void SendText(string text) => LastSent = text;
    public void Close() { }
}

sealed class MonitorHost : IMonSocHost
{
    public uint Tick { get; init; }
    public IReadOnlyList<MonitoredServerStatus> Servers { get; init; } = Array.Empty<MonitoredServerStatus>();
    public MonitorConnection Connection { get; } = new();
    public uint GetTickCount() => Tick;
    public IReadOnlyList<MonitoredServerStatus> SnapshotServerList() => Servers;
    public IReadOnlyList<IMonSocConnection> SnapshotMonitorConnections() => [Connection];
}

sealed class MasHost : IMasSockHost
{
    public IMasSockAccountDatabase AccountDatabase { get; } = new EmptyAccountDatabase();
    public bool DisableIdSamePassword => false;
    public bool DisableQuizSameAnswer => false;
    public bool DisableIdSameL2Password => false;
    public bool DisableL2SamePassword => false;
    public bool DisablePasswordSameCharacter => false;
    public bool DisablePasswordAllNumbers => false;
    public bool DisablePasswordAllLetters => false;
    public IReadOnlyList<string> DisabledPasswordFragments => Array.Empty<string>();
    public void CloseUser(string serverName, string accountName, int sessionId) { }
    public void Log(string message) { }
}

sealed class EmptyAccountDatabase : IMasSockAccountDatabase
{
    public bool GetAccount(string accountName, out AccountInfo accountInfo)
    { accountInfo = new AccountInfo(); return false; }
    public bool UpdateAccount(AccountInfo accountInfo, AccountUpdateField updateField) => false;
}
