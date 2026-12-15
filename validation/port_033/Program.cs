using System.Net;
using System.Net.Sockets;
using GameOfGeeM2.CSharp.LoginGate;

await VerifyManagerServiceLifecycle();
VerifyListenerCapacity();
VerifyGameServerManager();
Console.WriteLine("LoginGate IOCPManager checks passed.");

static async Task VerifyManagerServiceLifecycle()
{
    using var host = new ClientHost();
    using var client = new TClientThread(host);
    using var manager = new TIOCPManager();
    using var reserved = new TcpListener(IPAddress.Loopback, 0);
    reserved.Start();
    var port = ((IPEndPoint)reserved.LocalEndpoint).Port;
    reserved.Stop();

    var server = manager.InitServer(port, client);
    Check(ReferenceEquals(server, manager.IOCPServer), "InitServer returns owned listener server");
    Check(manager.IOCPPortCount == 1, "port count increments after successful registration");
    Check(manager.IOCPServer.AcceptExSocket.ServerInfo.Single().Port == port, "port is forwarded to LoginGate accepter");

    var started = 0;
    var stopped = 0;
    manager.IOCPServer.OnStartEvent += _ => Interlocked.Increment(ref started);
    manager.IOCPServer.OnStopEvent += _ => Interlocked.Increment(ref stopped);
    manager.IOCPServer.StartService();
    Check(manager.IOCPServer.IsStarted, "service marks started");
    Check(manager.IOCPServer.ThreadCount == Math.Min(Environment.ProcessorCount * 2 + 2, AcceptExSettings.MAX_WORK_THREAD),
        "completion initialization computes Delphi worker cap");
    Check(started == 1, "start callback fires once");

    manager.IOCPServer.StopService();
    Check(!manager.IOCPServer.IsStarted, "stop clears started state");
    Check(stopped == 1, "stop callback fires once");
    Check(manager.IOCPServer.ThreadCount == 0, "stop clears worker count");
    await Task.Delay(20);
}

static void VerifyListenerCapacity()
{
    using var host = new ClientHost();
    using var client = new TClientThread(host);
    using var manager = new TIOCPManager();
    for (var i = 0; i < AcceptExSettings.MAX_SERVER_COUNT; i++)
        Check(manager.InitServer(10000 + i, client) is not null, $"listener slot {i}");
    Check(manager.InitServer(20000, client) is null, "listener cap returns null");
    Check(manager.IOCPPortCount == AcceptExSettings.MAX_SERVER_COUNT, "listener count remains capped");
}

static void VerifyGameServerManager()
{
    var hosts = new List<ClientHost>();
    var manager = new TGameServerManager(() =>
    {
        var host = new ClientHost();
        hosts.Add(host);
        return new TClientThread(host);
    }, _ => { });

    var first = manager.InitGameServer(7000, "127.0.0.1")!;
    Check(first.ServerPort == 7000 && first.ServerIP == "127.0.0.1", "upstream endpoint is initialized");
    Check(ReferenceEquals(first, manager.FindGameServer(7000)), "find uses port equality");
    Check(manager.FindGameServer(7001) is null, "find missing port returns null");
    for (var i = 1; i < AcceptExSettings.MAX_SERVER_COUNT; i++)
        Check(manager.InitGameServer(7000 + i, "127.0.0.1") is not null, "game server slot accepted");
    Check(manager.InitGameServer(9000, "127.0.0.1") is null, "game server cap returns null");
    Check(manager.GameServerCount == AcceptExSettings.MAX_SERVER_COUNT, "game server count cap");
    manager.CloseAllGameServer();
    Check(manager.GameList.All(g => !g.ClientThread.DisconnectReConnect && g.ClientThread.OnCloseEvent is null && !g.ClientThread.Active),
        "close disables reconnect, close event and active state");
    manager.Dispose();
    foreach (var host in hosts) host.Dispose();
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class ClientHost : ILoginGateClientThreadHost, IDisposable
{
    public System.Text.Encoding LegacyEncoding => System.Text.Encoding.Latin1;
    public bool IsLogEnabled(int level) => false;
    public void Log(int level, string message) { }
    public void ClientConnected(TClientThread client, bool connected) { }
    public void ClientClosed(TClientThread client) { }
    public void SetSocketStatus(TClientThread client, ClientSocketThreadStatus status) { }
    public void Dispose() { }
}
