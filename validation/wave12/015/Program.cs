using System.Net;
using System.Net.Sockets;
using GameOfGeeM2.CSharp.SelGate;

await VerifyDefaultManagerLoadsAndBlocks();
var exactFilter = CreateFilter(["127.0.0.1"], [], maxConnect: 1);
await VerifyManagerPathRejectsBlock(exactFilter, "exact IP list blocks before user registration");
var rangeFilter = CreateFilter([], ["127.0.0.1-127.0.0.2"], maxConnect: 1);
await VerifyManagerPathRejectsBlock(rangeFilter, "IP range blocks before user registration");
var capFilter = CreateFilter([], [], maxConnect: 1);
await VerifyManagerPathRejectsConnectionCap(capFilter);
VerifyReleaseOnDelete(capFilter);
Console.WriteLine("Wave12/015 SelGate accepted IP filter checks passed.");

static async Task VerifyDefaultManagerLoadsAndBlocks()
{
    var originalDirectory = Environment.CurrentDirectory;
    var temporaryDirectory = Path.Combine(Path.GetTempPath(), "SelGateIpFilter-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(temporaryDirectory);
    try
    {
        Environment.CurrentDirectory = temporaryDirectory;
        File.WriteAllLines(IpAddrFilter.DefaultBlockIpFile, ["127.0.0.1"]);
        File.WriteAllLines(IpAddrFilter.DefaultBlockIpAreaFile, []);
        using var manager = new TIOCPManager();
        Check(manager.IOCPServer.AcceptExSocket.AddressFilter is not null, "default manager creates the production filter");
        using var clientThread = new TClientThread { Active = true };
        var port = GetFreePort();
        manager.InitServer(port, clientThread);
        manager.IOCPServer.Reader.OnReadEvent = (object? _, byte[] _, ref int consumed) => { consumed = 0; return true; };
        manager.IOCPServer.StartService();
        try
        {
            using var client = await ConnectAsync(port);
            await WaitUntilAsync(() => client.Client.Poll(100_000, SelectMode.SelectRead) && client.Client.Available == 0);
            Check(manager.IOCPServer.UserManager.InUseBlock == 0, "default manager loads and applies its block list in the accepted path");
        }
        finally
        {
            manager.IOCPServer.StopService();
        }
    }
    finally
    {
        Environment.CurrentDirectory = originalDirectory;
        var fullRoot = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var fullTarget = Path.GetFullPath(temporaryDirectory);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!fullTarget.StartsWith(fullRoot, comparison)) throw new InvalidOperationException("Temporary test directory escaped the system temp root.");
        Directory.Delete(fullTarget, recursive: true);
    }
}

static IpAddrFilter CreateFilter(string[] blockLines, string[] rangeLines, int maxConnect)
{
    var storage = new MemoryStorage();
    storage.Files["block"] = blockLines;
    storage.Files["ranges"] = rangeLines;
    var filter = new IpAddrFilter(new FilterSettings { CheckNullSession = true, MaxConnectOfIp = maxConnect },
        storage, blockIpFile: "block", blockIpAreaFile: "ranges");
    filter.LoadBlockIpList();
    filter.LoadBlockIpAreaList();
    return filter;
}

static async Task VerifyManagerPathRejectsBlock(IpAddrFilter filter, string message)
{
    using var manager = new TIOCPManager(addressFilter: filter);
    Check(ReferenceEquals(manager.IOCPServer.AcceptExSocket.AddressFilter, filter), "manager injects filter into default server/accepter");
    using var clientThread = new TClientThread { Active = true };
    var port = GetFreePort();
    manager.InitServer(port, clientThread);
    manager.IOCPServer.Reader.OnReadEvent = (object? _, byte[] _, ref int consumed) => { consumed = 0; return true; };
    manager.IOCPServer.StartService();
    try
    {
        using var client = await ConnectAsync(port);
        await WaitUntilAsync(() => client.Client.Poll(100_000, SelectMode.SelectRead) && client.Client.Available == 0);
        Check(manager.IOCPServer.UserManager.InUseBlock == 0, message);
    }
    finally
    {
        manager.IOCPServer.StopService();
    }
}

static async Task VerifyManagerPathRejectsConnectionCap(IpAddrFilter filter)
{
    using var manager = new TIOCPManager(addressFilter: filter);
    using var clientThread = new TClientThread { Active = true };
    var port = GetFreePort();
    manager.InitServer(port, clientThread);
    manager.IOCPServer.Reader.OnReadEvent = (object? _, byte[] _, ref int consumed) => { consumed = 0; return true; };
    manager.IOCPServer.StartService();
    try
    {
        using var first = await ConnectAsync(port);
        await WaitUntilAsync(() => manager.IOCPServer.UserManager.InUseBlock == 1);
        using var second = await ConnectAsync(port);
        await WaitUntilAsync(() => second.Client.Poll(100_000, SelectMode.SelectRead) && second.Client.Available == 0);
        Check(manager.IOCPServer.UserManager.InUseBlock == 1, "configured per-IP maximum rejects second connection in accepted path");
        first.Dispose();
        await WaitUntilAsync(() => manager.IOCPServer.UserManager.InUseBlock == 0);
        using var third = await ConnectAsync(port);
        await WaitUntilAsync(() => manager.IOCPServer.UserManager.InUseBlock == 1);
        Check(manager.IOCPServer.UserManager.InUseBlock == 1, "accepted disconnect releases the per-IP slot");
    }
    finally
    {
        manager.IOCPServer.StopService();
    }
}

static void VerifyReleaseOnDelete(IpAddrFilter filter)
{
    var ip = IPAddress.Parse("192.0.2.44");
    Check(filter.TryAcquireConnection(ip, out int? nativeIp) && nativeIp is not null, "first per-IP slot acquired");
    Check(!filter.TryAcquireConnection(ip, out _), "second per-IP slot exceeds cap");
    filter.ReleaseAcceptedConnection(nativeIp ?? throw new InvalidOperationException("Expected an acquired IP key."));
    Check(filter.TryAcquireConnection(ip, out _), "disconnect release admits a new slot");
}

static async Task<TcpClient> ConnectAsync(int port)
{
    var client = new TcpClient(AddressFamily.InterNetwork);
    await client.ConnectAsync(IPAddress.Loopback, port);
    return client;
}

static int GetFreePort()
{
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    return ((IPEndPoint)listener.LocalEndpoint).Port;
}

static async Task WaitUntilAsync(Func<bool> predicate)
{
    var limit = DateTime.UtcNow.AddSeconds(3);
    while (!predicate())
    {
        if (DateTime.UtcNow >= limit) throw new TimeoutException("Accepted socket outcome did not occur.");
        await Task.Delay(10);
    }
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

public sealed class TClientThread : IDisposable
{
    public bool Active { get; set; }
    public string ServerIP { get; set; } = string.Empty;
    public int ServerPort { get; set; }
    public bool DisconnectReConnect { get; set; } = true;
    public TNotifyEvent? OnCloseEvent { get; set; }
    public void Dispose() { }
}

sealed class FilterSettings : IIpAddrFilterSettings
{
    public bool CheckNullSession { get; init; }
    public int MaxConnectOfIp { get; init; }
    public bool CheckNewIdOfIp => false;
    public int CheckNewIdOfIpThreshold => 5;
}

sealed class MemoryStorage : IIpAddrFilterStorage
{
    public Dictionary<string, string[]> Files { get; } = new(StringComparer.Ordinal);
    public bool Exists(string fileName) => Files.ContainsKey(fileName);
    public IReadOnlyList<string> ReadLines(string fileName) => Files[fileName];
    public void WriteLines(string fileName, IReadOnlyList<string> lines) => Files[fileName] = lines.ToArray();
}
