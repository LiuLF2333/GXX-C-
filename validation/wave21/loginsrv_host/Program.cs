using GameOfGeeM2.CSharp.LoginSrv;

var timeline = new List<string>();
var config = new ProbeConfig(timeline);
var parser = new ProbeParser(timeline);
var sockets = new ProbeSockets(timeline);
var ui = new ProbeUi(timeline);
var databaseFactory = new LoginSrvAccountDatabaseFactory(
    _ => throw new InvalidOperationException("SQLite connection is opened only during Initialize."),
    _ => throw new InvalidOperationException("MySQL connection is opened only during Initialize."));
var host = new LoginSrvMainHostComposition(config, parser, sockets, ui, databaseFactory);

// Provider selection happens at the Delphi StartTimerTimer boundary: zero is
// SQLite and every non-zero value is MySQL.  Creation must not open a provider
// connection prematurely; initialization owns that side effect.
using (var sqliteStore = databaseFactory.Create(new LoginSrvDatabaseOptions(0, "accounts.db", "", 0, "", "", "")))
using (var mysqlStore = databaseFactory.Create(new LoginSrvDatabaseOptions(2, "", "db-host", 3306, "user", "secret", "game")))
{
    Check(sqliteStore is SqliteLoginSrvAccountDatabase, "zero provider selects SQLite");
    Check(mysqlStore is MySqlLoginSrvAccountDatabase, "non-zero provider selects MySQL");
}

Check(host.ServerName == "Gate-A" && host.GateAddress == "10.0.0.2" && host.GatePort == 7000 && host.ControlPort == 7100,
    "configuration values are forwarded");
host.DisableStartTimer();
host.InitializeConfig(); host.LoadConfig(); host.StartParseWorker(); host.StartMonitorService(); host.StartMasService();
Check(host.CheckReadyServers(), "ready state is forwarded");
host.SetLoginListenerActive(false); host.SetLoginListenerEndpoint(host.GateAddress, host.GatePort);
host.SetLoginListenerActive(true); host.SetControlListenerActive(false); host.SetControlListenerEndpoint("0.0.0.0", host.ControlPort);
host.SetControlListenerActive(true); host.ClearControlSessions(); host.EnableExecutionTimer();
Check(timeline.SequenceEqual(new[] { "disable", "init", "load", "parse", "monitor", "mas", "login:0", "login-endpoint:10.0.0.2:7000", "login:1", "control:0", "control-endpoint:0.0.0.0:7100", "control:1", "clear", "exec" }), "UI/socket calls preserve explicit listener ordering");
Check(parser.Started && sockets.MonitorStarted && sockets.MasStarted, "parser and services are forwarded");
host.UninitializeConfig();
Console.WriteLine("LoginSrv host composition checks passed.");

static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

sealed class ProbeConfig(List<string> timeline) : ILoginSrvConfigHost
{
    public string ServerName => "Gate-A"; public string GateAddress => "10.0.0.2"; public int GatePort => 7000; public int ControlPort => 7100;
    public LoginSrvDatabaseOptions DatabaseOptions => new(0, "accounts.db", "", 0, "", "", "");
    public void InitializeConfig() => timeline.Add("init"); public void LoadConfig() => timeline.Add("load"); public void UninitializeConfig() { }
}
sealed class ProbeParser(List<string> timeline) : ILoginSrvParserHost { public bool Started; public void StartParseWorker() { Started = true; timeline.Add("parse"); } }
sealed class ProbeSockets : ILoginSrvSocketHost
{
    private readonly List<string> _timeline; public ProbeSockets(List<string> timeline) => _timeline = timeline;
    public bool MonitorStarted; public bool MasStarted;
    public void StartMonitorService() { MonitorStarted = true; _timeline.Add("monitor"); } public void StartMasService() { MasStarted = true; _timeline.Add("mas"); }
    public bool CheckReadyServers() => true;
    public void SetLoginListenerActive(bool active) => _timeline.Add($"login:{(active ? 1 : 0)}");
    public void SetLoginListenerEndpoint(string address, int port) => _timeline.Add($"login-endpoint:{address}:{port}");
    public void SetControlListenerActive(bool active) => _timeline.Add($"control:{(active ? 1 : 0)}");
    public void SetControlListenerEndpoint(string address, int port) => _timeline.Add($"control-endpoint:{address}:{port}");
    public void ClearControlSessions() => _timeline.Add("clear");
}
sealed class ProbeUi : ILoginSrvUiHost
{
    private readonly List<string> _timeline; public ProbeUi(List<string> timeline) => _timeline = timeline;
    public bool ApplicationTerminated => false;
    public void DisableStartTimer() => _timeline.Add("disable"); public nint GetMainWindowHandle() => 0;
    public void SendGameCenterNotice(LoginSrvStartupNotice notice, string text) { }
    public void ProcessUiMessages() { } public void SleepOneMillisecond() { }
    public void SetCaption(string caption) { } public void AppendLog(string line) { } public void EnableExecutionTimer() => _timeline.Add("exec");
}
