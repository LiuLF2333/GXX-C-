using GameOfGeeM2.CSharp.LoginSrv;

CheckAccountDatabaseFactory();

var host = new FakeHost { ReadyAfter = 3, ControlPort = 7777 };
var lifecycle = new LoginSrvMainLifecycle(host);
if (lifecycle.Start() != LoginSrvStartupResult.Started) throw new Exception("expected started result");
if (!lifecycle.IsStarted || lifecycle.AccountDatabase is null) throw new Exception("startup state and DB lifetime");
if (host.Caption != "LoginSrv - [Realm-A]") throw new Exception("caption from configured server name");
if (host.SqlitePath != @"D:\db\Account.DB" || host.MySqlFactoryCalls != 0) throw new Exception("sqlite path/factory selection");
if (host.ReadyChecks != 3 || host.PumpCount != 3 || host.Sleeps != 2) throw new Exception("readiness pump and wait ordering");
AssertExactEvents(host.Events,
    "disable-start", "window-handle", "gamecenter:FormHandle", "initialize-config", "load-config",
    "server-name", "server-name", "caption:LoginSrv - [Realm-A]", "gamecenter:Starting", "log:1) 正在启动服务器...",
    "database-options", "db-create", "db-init", "parse-start", "log:2) 正在等待服务器连接...",
    "monitor-start", "mas-start",
    "pump", "termination-check:False", "ready-check:1", "sleep",
    "pump", "termination-check:False", "ready-check:2", "sleep",
    "pump", "termination-check:False", "ready-check:3",
    "login-active:False", "gate-address", "gate-port", "login-endpoint:0.0.0.0:5500", "login-active:True",
    "log:3) 服务器启动完成...", "control-port", "control-active:False", "control-port",
    "control-endpoint:0.0.0.0:7777", "control-active:True", "clear-control", "control-port",
    "log:4) 远程控制端口[7777]监视成功...", "exec-timer", "gamecenter:Started");
int runBefore = host.Database.Runs;
lifecycle.RunAccountDatabaseTick(dataDatabaseReady: false);
if (host.Database.Runs != runBefore + 1) throw new Exception("account DB maintenance must run independently of data DB readiness");
lifecycle.RunAccountDatabaseTick(dataDatabaseReady: true);
if (host.Database.Runs != runBefore + 2) throw new Exception("DB tick");
lifecycle.Dispose();
lifecycle.Dispose();
if (host.Events.Count(e => e == "config-uninit") != 1 || host.Database.DisposeCount != 1) throw new Exception("shutdown is idempotent");
if (lifecycle.AccountDatabase is not null || lifecycle.IsStarted) throw new Exception("shutdown state");

var mysqlHost = new FakeHost { DbType = 1, ControlPort = 0 };
using (var mysqlLifecycle = new LoginSrvMainLifecycle(mysqlHost))
{
    if (mysqlLifecycle.Start() != LoginSrvStartupResult.Started) throw new Exception("mysql startup");
    if (mysqlHost.MySqlFactoryCalls != 1 || mysqlHost.SqlitePath is not null || mysqlHost.Options is not { Server: "mysql.local", Port: 3307, Database: "acct" }) throw new Exception("mysql factory/connection details");
}

var cancelledHost = new FakeHost { TerminateOnPump = 2, ReadyAfter = 99, ControlPort = 0 };
using var cancelledLifecycle = new LoginSrvMainLifecycle(cancelledHost);
if (cancelledLifecycle.Start() != LoginSrvStartupResult.TerminatedWhileWaitingForServers) throw new Exception("termination during readiness wait");
if (cancelledHost.Events.Contains("login-active:True") || cancelledHost.Events.Contains("exec-timer") || cancelledHost.Events.Contains("gamecenter:Started")) throw new Exception("cancelled startup must not open listeners or report ready");
if (cancelledHost.Events.Contains("control-active:True")) throw new Exception("disabled control listener");
Console.WriteLine("LMain startup lifecycle checks passed.");

static void CheckAccountDatabaseFactory()
{
    var factory = new LoginSrvAccountDatabaseFactory(
        _ => throw new InvalidOperationException("SQLite connection is opened only during Initialize."),
        _ => throw new InvalidOperationException("MySQL connection is opened only during Initialize."));

    using ILoginSrvAccountDatabase sqlite = factory.Create(
        new LoginSrvDatabaseOptions(0, "accounts.db", "unused", 0, "", "", ""));
    if (sqlite is not SqliteLoginSrvAccountDatabase sqliteAdapter || sqliteAdapter.Store.FileName != "accounts.db")
        throw new Exception("SQLite account store adapter selection/configuration");

    using ILoginSrvAccountDatabase mysql = factory.Create(
        new LoginSrvDatabaseOptions(1, "unused", "db.example", 3307, "login", "secret", "accounts"));
    if (mysql is not MySqlLoginSrvAccountDatabase mysqlAdapter ||
        mysqlAdapter.Store.Configuration != new MySqlAccountDbConfig("db.example", 3307, "login", "secret", "accounts"))
        throw new Exception("MySQL account store adapter selection/configuration");
}

static void AssertExactEvents(List<string> events, params string[] expected)
{
    if (!events.SequenceEqual(expected))
        throw new Exception("Startup event ordering differed.\nExpected: " + string.Join(" | ", expected) +
            "\nActual:   " + string.Join(" | ", events));
}

sealed class FakeDatabase : ILoginSrvAccountDatabase
{
    public int Runs { get; private set; }
    public int DisposeCount { get; private set; }
    public FakeHost? Owner { get; init; }
    public void Initialize() => Owner!.Events.Add("db-init");
    public void Run() => Runs++;
    public void Dispose() { DisposeCount++; Owner!.Events.Add("db-dispose"); }
}

sealed class FakeHost : ILoginSrvMainHost
{
    public List<string> Events { get; } = new();
    public int ReadyAfter { get; init; } = 1;
    public int? TerminateOnPump { get; init; }
    private int _controlPort = 7777;
    public int ControlPort { get { Events.Add("control-port"); return _controlPort; } init => _controlPort = value; }
    public int DbType { get; init; }
    public string ServerName { get { Events.Add("server-name"); return "Realm-A"; } }
    public string GateAddress { get { Events.Add("gate-address"); return "0.0.0.0"; } }
    public int GatePort { get { Events.Add("gate-port"); return 5500; } }
    public LoginSrvDatabaseOptions DatabaseOptions { get { Events.Add("database-options"); return new(DbType, @"D:\db\Account.DB", "mysql.local", 3307, "user", "pw", "acct"); } }
    public FakeDatabase Database { get; private set; } = null!;
    public LoginSrvDatabaseOptions? Options { get; private set; }
    public string? SqlitePath { get; private set; }
    public int MySqlFactoryCalls { get; private set; }
    public string? Caption { get; private set; }
    public int ReadyChecks { get; private set; }
    public int PumpCount { get; private set; }
    public int Sleeps { get; private set; }
    public void DisableStartTimer() => Events.Add("disable-start");
    public nint GetMainWindowHandle() { Events.Add("window-handle"); return (nint)1234; }
    public void SendGameCenterNotice(LoginSrvStartupNotice notice, string text) => Events.Add("gamecenter:" + notice);
    public void InitializeConfig() => Events.Add("initialize-config");
    public void LoadConfig() => Events.Add("load-config");
    public void UninitializeConfig() => Events.Add("config-uninit");
    private ILoginSrvAccountDatabase CreateFakeDatabase()
    {
        Events.Add("db-create");
        Database = new FakeDatabase { Owner = this };
        return Database;
    }
    public ILoginSrvAccountDatabase CreateSqliteAccountDatabase(string databaseFile)
    {
        SqlitePath = databaseFile;
        return CreateFakeDatabase();
    }
    public ILoginSrvAccountDatabase CreateMySqlAccountDatabase(LoginSrvDatabaseOptions options)
    {
        MySqlFactoryCalls++;
        Options = options;
        return CreateFakeDatabase();
    }
    public void StartParseWorker() => Events.Add("parse-start");
    public void StartMonitorService() => Events.Add("monitor-start");
    public void StartMasService() => Events.Add("mas-start");
    public bool CheckReadyServers() { ReadyChecks++; Events.Add("ready-check:" + ReadyChecks); return ReadyChecks >= ReadyAfter; }
    public void ProcessUiMessages() { PumpCount++; Events.Add("pump"); }
    public bool ApplicationTerminated { get { bool value = TerminateOnPump == PumpCount; Events.Add("termination-check:" + value); return value; } }
    public void SleepOneMillisecond() { Sleeps++; Events.Add("sleep"); }
    public void SetCaption(string caption) { Caption = caption; Events.Add("caption:" + caption); }
    public void AppendLog(string line) => Events.Add("log:" + line);
    public void SetLoginListenerActive(bool active) => Events.Add("login-active:" + active);
    public void SetLoginListenerEndpoint(string address, int port) => Events.Add($"login-endpoint:{address}:{port}");
    public void SetControlListenerActive(bool active) => Events.Add("control-active:" + active);
    public void SetControlListenerEndpoint(string address, int port) => Events.Add($"control-endpoint:{address}:{port}");
    public void ClearControlSessions() => Events.Add("clear-control");
    public void EnableExecutionTimer() => Events.Add("exec-timer");
}
