using System.Net;
using System.Net.Sockets;
using GameOfGeeM2.CSharp.SelGate;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var runtime = new FakeRuntime();
var api = new SHSocket(runtime);

Check(api.SetKeepALive(runtime.Socket, 10, 20), "legacy keepalive option");
Check(runtime.KeepAliveValues is { OnOff: 1, KeepAliveTime: 0, KeepAliveInterval: 0 }, "Delphi source only initializes OnOff");

// SafeSend retains partial-send advancement and the would-block retry delay.
runtime.SendResults.Enqueue(2);
runtime.SendResults.Enqueue(-1);
runtime.Errors.Enqueue((int)SocketError.WouldBlock);
runtime.SendResults.Enqueue(3);
Check(api.SafeSend(runtime.Socket, [1, 2, 3, 4, 5], 5), "partial send and would-block retry");
Check(runtime.SendCalls.Select(call => call.Count).SequenceEqual([5, 3, 3]), "remaining byte counts");
Check(runtime.Sleeps.SequenceEqual([SHSocketConstants.WRITE_BUF_LOCK_TIMEOUT]), "would-block delay");

// Retry limit remains exactly 128 attempts.
runtime.SendCalls.Clear();
runtime.SendResults.Clear(); runtime.Errors.Clear(); runtime.Sleeps.Clear();
for (var i = 0; i < SHSocketConstants.BUFFER_FULL_COUNT; i++)
{
    runtime.SendResults.Enqueue(-1);
    runtime.Errors.Enqueue((int)SocketError.WouldBlock);
}
Check(!api.SafeSend(runtime.Socket, [9], 1), "bounded retry should fail");
Check(runtime.SendCalls.Count == 128 && runtime.Sleeps.Count == 128, "retry count and delay count");

// Checksum uses little-endian 16-bit words and adds an odd trailing byte as low byte.
Check(SHSocket.CheckSum([0x01, 0x02, 0x03]) == 0xFDFB, "odd checksum semantics");

// Server setup, exclusive bind semantics, and listen backlog.
runtime.Options.Clear();
var server = api.InitTCPServer(7000);
Check(server is not null && runtime.BoundPorts.Last() == 7000, "server bind");
Check(runtime.Options.Contains((SocketOptionLevel.Socket, SocketOptionName.ExclusiveAddressUse, true)), "exclusive address use");
Check(runtime.ListenBacklogs.Last() == SHSocketConstants.LISTEN_MAX_USER_COUNT, "listen backlog");

// FreeSocket atomically clears the reference, applies abortive close, then closes.
api.FreeSocket(ref server);
Check(server is null, "free clears socket reference");
Check(runtime.Options.Any(option => option.Name == SocketOptionName.Linger && option.Value is LingerOption { Enabled: true, LingerTime: 0 }), "legacy SetNoDelay linger behavior");
Check(runtime.ClosedSockets.Count == 1, "socket closed once");

// IPv4 resolver behavior skips IPv6 entries.
runtime.Addresses = [IPAddress.IPv6Loopback, IPAddress.Parse("192.0.2.9")];
Check(api.GetIPFromName("example") == "192.0.2.9", "first IPv4 result");

// SafeSleep preserves legacy early return when the message queue is empty.
runtime.SleepCountBefore = runtime.Sleeps.Count;
api.SafeSleep(1000);
Check(runtime.Sleeps.Count == runtime.SleepCountBefore, "SafeSleep must not sleep when message queue is empty");
runtime.PendingMessage = true;
runtime.Tick = 200;
api.SafeSleep(3);
Check(runtime.Tick >= 203, "pending-message spin must continue until the legacy tick expression expires");
runtime.PendingMessage = false;

Console.WriteLine("SHSocket compatibility checks passed.");

sealed class FakeRuntime : IShSocketRuntime
{
    public Socket Socket { get; } = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
    public Queue<int> SendResults { get; } = new();
    public Queue<int> Errors { get; } = new();
    public List<(int Offset, int Count)> SendCalls { get; } = [];
    public List<int> Sleeps { get; } = [];
    public List<(SocketOptionLevel Level, SocketOptionName Name, object Value)> Options { get; } = [];
    public List<int> BoundPorts { get; } = [];
    public List<int> ListenBacklogs { get; } = [];
    public List<Socket> ClosedSockets { get; } = [];
    public IPAddress[] Addresses { get; set; } = [];
    public int SleepCountBefore { get; set; }
    private int _lastError;
    public int LastError => _lastError;
    public uint Tick { get; set; } = 100;
    public uint TickCount => Tick++;
    public bool PendingMessage { get; set; }
    public bool HasPendingMessage => PendingMessage;

    public Socket CreateSocket(AddressFamily family, SocketType type, ProtocolType protocol) => new(family, type, protocol);
    public bool Bind(Socket socket, IPEndPoint endpoint) { BoundPorts.Add(endpoint.Port); return true; }
    public bool Listen(Socket socket, int backlog) { ListenBacklogs.Add(backlog); return true; }
    public bool SetSocketOption(Socket socket, SocketOptionLevel level, SocketOptionName name, object value) { Options.Add((level, name, value)); return true; }
    public int GetSocketOption(Socket socket, SocketOptionLevel level, SocketOptionName name) => 4096;
    public TCP_KEEPALIVE? KeepAliveValues { get; private set; }
    public bool SetKeepAliveValues(Socket socket, TCP_KEEPALIVE values) { KeepAliveValues = values; return true; }
    public void Close(Socket socket) { ClosedSockets.Add(socket); socket.Dispose(); }
    public int Send(Socket socket, byte[] buffer, int offset, int count)
    {
        SendCalls.Add((offset, count));
        if (SendResults.Count == 0) return count;
        var result = SendResults.Dequeue();
        if (result < 0 && Errors.Count > 0) _lastError = Errors.Dequeue();
        return result;
    }
    public IPAddress[] Resolve(string hostName) => Addresses;
    public void Sleep(int milliseconds) => Sleeps.Add(milliseconds);
}
