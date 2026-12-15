using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static bool WaitFor(Func<bool> condition)
{
    var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(3);
    while (DateTime.UtcNow < deadline)
    {
        if (condition()) return true;
        Thread.Sleep(10);
    }
    return condition();
}

var clients = new FakeHttpFactory();
var host = new FakeHost(Path.Combine(Path.GetTempPath(), "port015-" + Guid.NewGuid().ToString("N")));

var ips = new FakeIpList();
clients.Text.Enqueue(new DownloadTextResult(DownloadRequestStatus.StreamFinished,
    " 192.0.2.1\r\ninvalid\n\n198.51.100.7\r\n\u00A0203.0.113.4\u00A0\r\n"));
using (var thread = new TIPDownThread(ips, "remote IP", clients, host))
{
    thread.DownUrl = "https://example.invalid/ip";
    thread.TriggerEvent();
    Check(WaitFor(() => ips.Snapshot().Length == 2), $"IP list wasn't replaced with valid entries; run={thread.IsRun}, alive={thread.IsAlive}, logs={string.Join("|", host.Logs.Select(x => x.Message))}, count={ips.Snapshot().Length}");
    Check(ips.Snapshot().SequenceEqual(new[] { "192.0.2.1", "198.51.100.7" }), "IP order/Delphi trim differs");
    Check(host.Logs.Any(x => x.Message == "remote IP成功"), "IP success log missing");
    Check(WaitFor(() => thread.Sleeping), "worker did not return to event wait");
}

var macs = new FakeMacList();
clients.Text.Enqueue(new DownloadTextResult(DownloadRequestStatus.StreamFinished,
    "AA-BB-CC\r\nAA-BB-CC\n 11-22-33 \n\u00A0AA-BB-DD\u00A0\n"));
using (var thread = new TMACDownThread(macs, "remote MAC", clients, host))
{
    thread.DownUrl = "https://example.invalid/mac";
    thread.TriggerEvent();
    Check(WaitFor(() => macs.Snapshot().Length == 3), "MAC duplicates were not filtered and Delphi-preserved NBSP entry was lost");
    Check(macs.Snapshot().SequenceEqual(new[] { "AA-BB-CC", "11-22-33", "\u00A0AA-BB-DD\u00A0" }), "MAC order/Delphi trim differs");
}

var failed = new FakeIpList();
clients.Text.Enqueue(new DownloadTextResult(DownloadRequestStatus.ResponseOk, "203.0.113.3\n"));
using (var thread = new TIPDownThread(failed, "failed list", clients, host))
{
    thread.DownUrl = "https://example.invalid/fail";
    thread.TriggerEvent();
    Check(WaitFor(() => host.Logs.Any(x => x.Message == "failed list失败")), "failed response wasn't logged");
    Check(failed.Snapshot().Length == 0, "failed response unexpectedly modified list");
}

Directory.CreateDirectory(host.ExecutableDirectory);
byte[] clientBytes = Encoding.ASCII.GetBytes("client-module-v2");
byte[] gateBytes = Encoding.ASCII.GetBytes("rungate-module-v2");
string clientMd5 = Convert.ToHexString(MD5.HashData(clientBytes));
string gateMd5 = Convert.ToHexString(MD5.HashData(gateBytes));
string config = $"[file]\r\nmd5={clientMd5}\r\nfile=https://example.invalid/client\r\n[GxxRunGate]\r\nmd5={gateMd5}\r\nfile=https://example.invalid/gate\r\n";
clients.Text.Enqueue(new DownloadTextResult(DownloadRequestStatus.StreamFinished, config));
clients.Bytes["https://example.invalid/client"] = new DownloadBytesResult(DownloadRequestStatus.StreamFinished, clientBytes);
clients.Bytes["https://example.invalid/gate"] = new DownloadBytesResult(DownloadRequestStatus.StreamFinished, gateBytes);
var finished = new ManualResetEventSlim();
string pluginOutput = Path.Combine(host.ExecutableDirectory, "plugin-out.dll");
bool callbackSawPluginBytes = false;
using (var thread = new TAntiPlugDownThread(clients, host)
{
    ConfigUrl = "https://example.invalid/config",
    OnDownloadFinished = (sender, runGate, client) =>
    {
        Check(runGate && client, "update flags wrong");
        sender.SaveGxxRunGateDllStreamToFile(pluginOutput);
        callbackSawPluginBytes = File.ReadAllBytes(pluginOutput).SequenceEqual(gateBytes);
        finished.Set();
    }
})
{
    thread.TriggerEvent();
    Check(finished.Wait(TimeSpan.FromSeconds(3)), "update completion callback not raised");
    Check(callbackSawPluginBytes, "RunGate bytes weren't available during synchronized callback");
}
Check(File.ReadAllBytes(Path.Combine(host.ExecutableDirectory, "rungate.dat")).SequenceEqual(clientBytes),
    "client module wasn't persisted");
Check(host.SynchronizedCalls == 1, "completion callback wasn't synchronized once");

using (var thread = new TIPDownThread(new FakeIpList(), "cancel", clients, host))
{
    thread.Terminate();
    Check(thread.Join(TimeSpan.FromSeconds(2)), "terminate didn't wake the sleeping worker");
    Check(!thread.IsRun, "IsRun remained true after worker exit");
}

Directory.Delete(host.ExecutableDirectory, recursive: true);
Console.WriteLine("Port015 smoke checks passed.");

sealed class FakeHttpFactory : IRemoteDownloadClientFactory
{
    public ConcurrentQueue<DownloadTextResult> Text { get; } = new();
    public ConcurrentDictionary<string, DownloadBytesResult> Bytes { get; } = new();
    public IRemoteDownloadClient Create() => new FakeHttp(this);

    private sealed class FakeHttp(FakeHttpFactory owner) : IRemoteDownloadClient
    {
        public uint TimeoutMilliseconds { get; set; }
        public DownloadTextResult GetText(string url, Func<bool> isCancellationRequested) => owner.Text.TryDequeue(out var item)
            ? item : new(DownloadRequestStatus.ReadyToConnect, "");
        public DownloadBytesResult GetBytes(string url, Func<bool> isCancellationRequested) => owner.Bytes.TryGetValue(url, out var item)
            ? item : new(DownloadRequestStatus.ReadyToConnect, Array.Empty<byte>());
        public void Dispose() { }
    }
}

sealed class FakeHost(string executableDirectory) : IRemoteUpdateHost
{
    public string ExecutableDirectory { get; } = executableDirectory;
    public string RunGatePluginDllName => "rungate-plus.dll";
    public ConcurrentQueue<(string Message, int Level)> LogQueue { get; } = new();
    public IEnumerable<(string Message, int Level)> Logs => LogQueue.ToArray();
    public int SynchronizedCalls;
    public void AddMainLogMessage(string message, int level) => LogQueue.Enqueue((message, level));
    public bool IsIpAddress(string value) => IPAddress.TryParse(value, out _);
    public void Synchronize(Action callback) { Interlocked.Increment(ref SynchronizedCalls); callback(); }
}

sealed class FakeIpList : IRemoteAddressList
{
    private readonly object _sync = new();
    private readonly List<string> _items = new();
    public void Lock() => Monitor.Enter(_sync);
    public void Unlock() => Monitor.Exit(_sync);
    public void Clear() => _items.Clear();
    public void Add(string ipAddress) => _items.Add(ipAddress);
    public string[] Snapshot() { lock (_sync) return _items.ToArray(); }
}

sealed class FakeMacList : IRemoteMacList
{
    private readonly object _sync = new();
    private readonly List<string> _items = new();
    public void Lock() => Monitor.Enter(_sync);
    public void Unlock() => Monitor.Exit(_sync);
    public void Clear() => _items.Clear();
    public int IndexOf(string value) => _items.IndexOf(value);
    public void Add(string value) => _items.Add(value);
    public string[] Snapshot() { lock (_sync) return _items.ToArray(); }
}

