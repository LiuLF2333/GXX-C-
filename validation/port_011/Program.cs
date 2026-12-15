using GameOfGeeM2.CSharp.SelGate;

var filter = CreateFilter();
filter.AddToBlockIpList("0xC0.0x0.0x2.0x1");
filter.AddToBlockIpList("0xc0.0x0.0x2.0x1");
Check(filter.BlockIpList.SequenceEqual(new[] { "0xC0.0x0.0x2.0x1" }),
    "persistent TStringList.IndexOf deduplicates hexadecimal IP text without regard to letter case");
filter.AddToBlockIpList("192.0.2.1");
filter.AddToBlockIpList("192.0.2.2");
Check(filter.BlockIpList.Count == 3 && filter.BlockIpList[1] == "192.0.2.1" && filter.BlockIpList[2] == "192.0.2.2",
    "normal distinct IPv4 entries retain insertion order");
filter.AddToTempBlockIpList("0xC0.0x0.0x2.0x1");
filter.AddToTempBlockIpList("0xc0.0x0.0x2.0x1");
Check(filter.TemporaryBlockIpList.SequenceEqual(new[] { "0xC0.0x0.0x2.0x1" }),
    "temporary TStringList.IndexOf deduplicates hexadecimal IP text without regard to letter case");

var platform = new FakePlatform(processors: 100);
var workerFactory = new FakeWorkerFactory();
var server = new TIOCPServer(platform, workerFactory, CreateFilter());
Check(server.AcceptExSocket.AddressFilter is not null, "default server constructs and injects an IP filter");
var started = 0;
var stopped = 0;
server.OnStartEvent += _ => started++;
server.OnStopEvent += _ => stopped++;
server.GameServerCount = 4;
server.StartService();
server.StartService();
Check(server.IsStarted && server.ThreadCount == 32, "start state and MAX_WORK_THREAD cap");
Check(workerFactory.Created == 32 && started == 1, "one worker set and start callback");
server.GameServerCount = 9;
Check(server.GameServerCount == 4, "game count is immutable while started");
server.StopService();
Check(!server.IsStarted && server.ThreadCount == 0 && stopped == 1, "stop state and callback");
Check(workerFactory.Disposed == 32 && platform.Delays.SequenceEqual(new[] { 1 }), "worker cleanup and completion-port delay");
server.Dispose();

var failServer = new TIOCPServer(new FakePlatform(1), new FakeWorkerFactory(), CreateFilter());
failServer.OnStartEvent += _ => throw new InvalidOperationException("host-start");
try { failServer.StartService(); throw new Exception("expected EIOCPServer"); }
catch (EIOCPServer ex) { Check(ex.Message.Contains("host-start", StringComparison.Ordinal), "wrapped start exception"); }
Check(failServer.IsStarted, "started flag remains set when post-activation callback fails");
failServer.StopService();
failServer.Dispose();

var madeClients = new List<TClientThread>();
var delays = new List<int>();
using (var games = new TGameServerManager(() => { var item = new TClientThread(); madeClients.Add(item); return item; }, delays.Add))
{
    for (var i = 0; i < 32; i++) Check(games.InitGameServer(7000 + i, "127.0.0.1") is not null, "game slot accepted");
    Check(games.InitGameServer(7999, "127.0.0.1") is null, "game slot limit");
    Check(games.GameServerCount == 32 && ReferenceEquals(games.FindGameServer(7007), games[7]), "game count, index, and port lookup");
    games[0].OnCloseEvent = _ => { };
    games.CloseAllGameServer();
    Check(madeClients.All(x => !x.Active && !x.DisconnectReConnect && x.OnCloseEvent is null), "close disables reconnect and callbacks");
    Check(delays.Count == 32 && delays.All(x => x == 50), "legacy 50ms per-game close spacing");
}
Check(madeClients.All(x => x.IsDisposed), "manager disposes all game connections");

using (var manager = new TIOCPManager())
{
    Check(manager.IOCPServer.AcceptExSocket.AddressFilter is not null, "default manager retains the server's IP filter");
    for (var i = 0; i < 32; i++)
        Check(manager.InitServer(8000 + i, new TClientThread()) is not null, "listener slot accepted");
    Check(manager.IOCPPortCount == 32 && manager.InitServer(9000, new TClientThread()) is null, "IOCP port count cap");
}

Console.WriteLine("port_011 lifecycle, limits, callbacks, and teardown checks passed");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException($"check failed: {message}");
}

static IpAddrFilter CreateFilter() => new(new FilterSettings(), new MemoryStorage(), blockIpFile: "block", blockIpAreaFile: "ranges");

sealed class FakePlatform(int processors) : IIOCPServerPlatform
{
    public int ProcessorCount { get; } = processors;
    public List<int> Delays { get; } = new();
    public void CleanupDelay(int milliseconds) => Delays.Add(milliseconds);
}

sealed class FakeWorkerFactory : IIOCPWorkerFactory
{
    public int Created { get; private set; }
    public int Disposed { get; private set; }
    public IIOCPWorkerHandle Create(TIOCPWriter writer, TIOCPReader reader, TIOCPAccepter accepter, IntPtr completionPort)
    {
        Created++;
        return new Handle(() => Disposed++);
    }
    private sealed class Handle(Action dispose) : IIOCPWorkerHandle
    {
        private Action? _dispose = dispose;
        public void Dispose() => Interlocked.Exchange(ref _dispose, null)?.Invoke();
    }
}

sealed class FilterSettings : IIpAddrFilterSettings
{
    public bool CheckNullSession => false;
    public int MaxConnectOfIp => 0;
    public bool CheckNewIdOfIp => false;
    public int CheckNewIdOfIpThreshold => 0;
}

sealed class MemoryStorage : IIpAddrFilterStorage
{
    public bool Exists(string fileName) => true;
    public IReadOnlyList<string> ReadLines(string fileName) => [];
    public void WriteLines(string fileName, IReadOnlyList<string> lines) { }
}
