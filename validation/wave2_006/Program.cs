using GameOfGeeM2.CSharp.DBServer;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new FakeHost();
uint tick = 10;
int tickReads = 0;
uint ReadTick()
{
    tickReads++;
    return tick++;
}
var now = new DateTime(2026, 12, 12, 1, 2, 3, DateTimeKind.Local);
using var client = new TFrmIDSoc(host, ReadTick, () => now);
Require(!host.ReconnectTimer && !host.KeepAliveTimer, "FormCreate should disable both timers");
Require(client.CheckServerTimeMin == 10 && client.CheckReceiveTick == 11 && client.CheckServerTimeMax == 0 && tickReads == 3,
    "constructor retains its three independent tick samples");

client.OpenConnect();
Require(host.ReconnectTimer && host.Endpoint == ("id.example", 5600), "OpenConnect timer/endpoint");
Require(host.ActiveTransitions.SequenceEqual(new[] { false, true }), "OpenConnect deactivates then activates socket");
client.Timer1Timer();
Require(host.ActiveTransitions.Count == 2, "retry timer does not reactivate an already-active connecting socket");

client.OnSocketRead("(1000/Acc");
Require(client.GlobalSessionSnapshot().Count == 0 && client.SocketMessages == "(1000/Acc", "fragment retained");
client.OnSocketRead("t/42/7/extra/10.0.0.1)(1000/acc/42/8/x/10.0.0.2)");
var sessions = client.GlobalSessionSnapshot();
Require(sessions.Count == 2, "both coalesced messages should append, preserving duplicate sessions");
Require(sessions[0].Account == "Acct" && sessions[0].SessionId == 42 && sessions[0].Value24 == 7 && sessions[0].IpAddress == "10.0.0.1", "first session fields");
Require(sessions[0].AddTick == 13 && sessions[0].AddDate == now, "session timestamp fields");
Require(client.SocketMessages.Length == 0, "complete messages consumed");

Require(client.CheckSession("ACCT", "ignored.ip", 42), "account/session lookup is case-insensitive and intentionally ignores IP");
Require(client.GetSession("acc", "10.0.0.2"), "account lookup and IP match");
Require(client.CheckSessionLoadRcd("Acct", "", 42, out bool found) && found, "first load-record check");
Require(!client.CheckSessionLoadRcd("Acct", "", 42, out found) && found, "repeat load-record check reports found but not newly loaded");
Require(client.CheckSessionHeroLoadRcd("Acct", "", 42, out found) && found, "hero load-record check");
Require(client.SetSessionSaveRcd("acct"), "save clears load-record flag across all matching sessions");
Require(client.CheckSessionLoadRcd("Acct", "", 42, out found) && found, "load-record can be claimed after save");

client.SetGlobaSessionPlay(42);
Require(client.GetGlobaSessionStatus(42), "play state set");
client.SetGlobaSessionNoPlay(42);
Require(!client.GetGlobaSessionStatus(42), "play state cleared");

host.Connected = true;
client.SendSocketMsg(1020, "Acct/42");
Require(host.Sent[^1] == "(1020/Acct/42)", "outgoing message format");
tick = 3013;
host.SelectedChars = 6;
int readsBeforeKeepAlive = tickReads;
client.SendKeepAlivePacket();
Require(host.Sent[^1] == "(1030/GeeM2/99/6)", "keepalive uses server name and selected character count");
Require(tickReads - readsBeforeKeepAlive == 2, "keepalive check and refresh use separate tick samples");
tick = 6014;
client.SendKeepAlivePacket();
Require(host.Sent.Count == 2, "exactly 3000 ms is not enough to send the next keepalive");
tick++;
client.SendKeepAlivePacket();
Require(host.Sent.Count == 3, "keepalive sends after more than 3000 ms");

client.OnSocketConnect("203.0.113.8", 5601, 5600);
Require(host.KeepAliveTimer && host.Module is not null, "connect publishes module and enables keepalive timer");
Require(host.ModuleInfo?.Address == "203.0.113.8:5601 → 203.0.113.8:5600", "connect address display format");
Require(client.CheckServerTimeMin == 6018 && client.CheckReceiveTick == 6019,
    "connect records separate server and receive tick samples");
tick = 6056;
int readsBeforeOnlineCount = tickReads;
client.ProcessGetOnlineCount("ignored");
Require(host.ModuleBuffer == "37/37" && client.CheckReceiveTick == 6057,
    "keepalive response measures elapsed time and records a separate receive tick sample");
Require(tickReads - readsBeforeOnlineCount == 2, "keepalive response uses separate elapsed and refresh samples");
client.OnSocketDisconnect();
Require(!host.KeepAliveTimer && host.RemovedModule == client, "disconnect disables timer and unregisters form");

client.OnSocketRead("(1010/acct/42)(1040/ok)");
Require(client.GlobalSessionSnapshot().Count == 1, "close message removes only the first account/session match; keepalive updates heartbeat");
int errorCode = 10054;
client.OnSocketError(ref errorCode);
Require(errorCode == 0 && host.SocketClosed, "socket error is suppressed and closes socket");
client.Timer1Timer();
Require(host.ActiveTransitions[^1], "reconnect timer activates an inactive socket");
client.CloseConnect();
Require(!host.ReconnectTimer && host.ActiveTransitions[^1] == false && client.Module is null, "CloseConnect disables retry and clears module pointer");

Console.WriteLine("IDSocCli checks passed.");

sealed class FakeHost : IIdServerClientHost
{
    public string IdServerAddress => "id.example";
    public int IdServerPort => 5600;
    public string ServerName => "GeeM2";
    public int SelectedChars { get; set; } = 3;
    public int GetSelectCharCount() => SelectedChars;
    public bool IsIdServerConnected => Connected;
    public bool Connected { get; set; }
    public bool IsIdServerActive { get; private set; }
    public bool ReconnectTimer { get; private set; }
    public bool KeepAliveTimer { get; private set; }
    public bool SocketClosed { get; private set; }
    public (string Address, int Port) Endpoint { get; private set; }
    public List<bool> ActiveTransitions { get; } = new();
    public List<string> Sent { get; } = new();
    public object? Module { get; private set; }
    public object? RemovedModule { get; private set; }
    public IdServerModuleInfo? ModuleInfo { get; private set; }
    public string? ModuleBuffer { get; private set; }
    public void SetIdServerEndpoint(string address, int port) => Endpoint = (address, port);
    public void SetIdServerActive(bool active) { ActiveTransitions.Add(active); IsIdServerActive = active; if (!active) Connected = false; }
    public void SendIdServerText(string text) => Sent.Add(text);
    public void CloseIdServerSocket() { SocketClosed = true; Connected = false; }
    public void SetReconnectTimerEnabled(bool enabled) => ReconnectTimer = enabled;
    public void SetKeepAliveTimerEnabled(bool enabled) => KeepAliveTimer = enabled;
    public object AddModule(IdServerModuleInfo moduleInfo) { ModuleInfo = moduleInfo; return Module = new object(); }
    public void UpdateModuleBuffer(object moduleInfo, string buffer) { ModuleBuffer = buffer; }
    public void RemoveModule(object module) { RemovedModule = module; Module = null; }
}
