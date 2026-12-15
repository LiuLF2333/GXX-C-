using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using EStrToInt = GameOfGeeM2.CSharp.LoginGate.EStrToInt;
using ILoginGateSendQueueTransport = GameOfGeeM2.CSharp.LoginGate.ILoginGateSendQueueTransport;
using SendQueueNode = GameOfGeeM2.CSharp.LoginGate.SendQueueNode;
using SimpleNumberConversions = GameOfGeeM2.CSharp.LoginGate.SimpleNumberConversions;
using TList = GameOfGeeM2.CSharp.LoginGate.TList;
using TListIterator = GameOfGeeM2.CSharp.LoginGate.TListIterator;
using TQueue = GameOfGeeM2.CSharp.LoginGate.TQueue;
using TSendQueue = GameOfGeeM2.CSharp.LoginGate.TSendQueue;
using TStack = GameOfGeeM2.CSharp.LoginGate.TStack;
using TSyncObj = GameOfGeeM2.CSharp.LoginGate.TSyncObj;
using TVector = GameOfGeeM2.CSharp.LoginGate.TVector;
using GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;
using GameOfGeeM2.CSharp.SelGate;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

CheckManifest();
CheckProtocol();
CheckSendQueue();
CheckSocketHelpers();
CheckSimpleClass();
CheckAlternateSimpleClassCandidate();
await CheckSyncObjectAsync();
await CheckAlternateSyncObjectCandidateAsync();

Console.WriteLine("Wave13 manifest 036 checks passed.");

static void CheckManifest()
{
    using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
    var task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "036");
    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["LoginGate\\Protocol.pas"] = ["CSharpPort\\staged\\SelGate\\Protocol.cs"],
        ["LoginGate\\SendQueue.pas"] = ["CSharpPort\\staged\\LoginGate\\SendQueue.cs"],
        ["LoginGate\\SHSocket.pas"] = ["CSharpPort\\staged\\SelGate\\SHSocket.cs"],
        ["LoginGate\\SimpleClass.pas"] = ["CSharpPort\\staged\\LoginGate\\SimpleClass.cs", "CSharpPort\\staged\\SelGate\\SimpleClass.cs"],
        ["LoginGate\\SyncObj.pas"] = ["CSharpPort\\staged\\LoginGate\\SyncObj.cs", "CSharpPort\\staged\\SelGate\\SyncObj.cs"]
    };
    var files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 036 contains exactly five Pascal units");
    foreach (var file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray().Select(item => item.GetString()!).ToArray();
        Check(expected.TryGetValue(source, out string[]? expectedCandidates) && candidates.SequenceEqual(expectedCandidates),
            $"task 036 has the exact candidate mapping for {source}");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(source))),
            $"assigned Delphi source is present for {source}");
        foreach (string candidate in candidates)
        {
            string candidatePath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "..", candidate.Replace('\\', Path.DirectorySeparatorChar)));
            Check(File.Exists(candidatePath), $"staged candidate exists for {source}: {candidate}");
        }
    }
}

static void CheckProtocol()
{
    string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Protocol.pas"));
    Check(source.Contains("_STR_NOW_START = '正在启动登陆网关...'", StringComparison.Ordinal) &&
          source.Contains("_STR_STARTED = '登陆网关启动完成...'", StringComparison.Ordinal),
        "LoginGate Delphi protocol carries the login-specific captions");
    Check(!source.Contains("g_boNetComGate", StringComparison.Ordinal),
        "LoginGate source does not acquire SelGate-only g_boNetComGate state");

    Check(Wave8_035_LoginGateProtocol._STR_NOW_START == "正在启动登陆网关..." &&
          Wave8_035_LoginGateProtocol._STR_STARTED == "登陆网关启动完成...",
        "LoginGate-specific recovered protocol preserves its Delphi captions");
    Check(Protocol._STR_NOW_START == "正在启动角色网关..." &&
          Protocol._STR_STARTED == "角色网关启动完成...",
        "manifest candidate remains the separately scoped SelGate protocol");
    Check(Wave8_035_LoginGateProtocol._IDM_SERVERSOCK_MSG == 0x0400 + 1000 &&
          Wave8_035_LoginGateProtocol._IDM_TIMER_THREAD_INFO == 0x0400 + 1004,
        "LoginGate message constants preserve WM_USER offsets");
    Check((byte)GameOfGeeM2.CSharp.SelGate.TBlockIPMethod.mBlockList == 2 &&
          (byte)GameOfGeeM2.CSharp.SelGate.TSockThreadStutas.stTimeOut == 2,
        "Delphi one-byte enum ordinal values");
    Wave8_035_LoginGateProtocolLayout.Validate();
    ProtocolLayout.Validate();
    Check(Marshal.SizeOf<GameOfGeeM2.CSharp.SelGate.TSvrCmdPack>() == 20 &&
          Marshal.OffsetOf<GameOfGeeM2.CSharp.SelGate.TSvrCmdPack>(nameof(GameOfGeeM2.CSharp.SelGate.TSvrCmdPack.GGSock)).ToInt32() == 12,
        "shared SelGate candidate retains packed server packet layout");
}

static void CheckSendQueue()
{
    var transport = new QueueTransport();
    using var sendQueue = new TSendQueue(1, transport);
    SendQueueNode node = sendQueue.GetSendQueue("socket") ?? throw new InvalidOperationException("FAILED: first queue allocation");
    Check(sendQueue.GetSendQueue() is null, "queue pool enforces its configured user bound");
    Check(sendQueue.AddBuffer(node, []) == TSendQueue.ADD_BUFFER_TO_QUEUE_OK && transport.Posts.Count == 0,
        "zero-length packet is silently ignored as in Delphi");
    Check(sendQueue.AddBuffer(node, new byte[TSendQueue.SEND_BUFFER_LEN + 1]) == TSendQueue.ADD_BUFFER_TO_QUEUE_OK && transport.Posts.Count == 0,
        "oversized packet is silently ignored as in Delphi");

    byte[] first = Enumerable.Repeat((byte)0x11, TSendQueue.SEND_BUFFER_LEN).ToArray();
    byte[] second = [0x22, 0x23, 0x24];
    Check(sendQueue.AddBuffer(node, first) == TSendQueue.ADD_BUFFER_TO_QUEUE_OK, "first buffer starts a send");
    Check(node.CurrentSendBuffer.Length == TSendQueue.SEND_BLOCK_LEN, "send is split into 1 KiB blocks");
    Check(sendQueue.AddBuffer(node, second) == TSendQueue.ADD_BUFFER_TO_QUEUE_OK && node.DynamicPacketCount == 1,
        "full fixed buffer defers the next packet to the FIFO dynamic list");
    int completions = 0;
    while (node.IsSending && completions++ < 16)
        Check(sendQueue.GetBuffer(node), "send completion posts the next block or drains the queue");
    Check(completions < 16 && !node.IsSending, "send queue drains after completion callbacks");
    byte[] sent = transport.Posts.SelectMany(static packet => packet).ToArray();
    Check(sent.SequenceEqual(first.Concat(second)), "fixed-buffer chunks and deferred packets preserve byte order");
    Check(transport.Posts.Take(8).All(static packet => packet.Length == TSendQueue.SEND_BLOCK_LEN) &&
          transport.Posts.Last().SequenceEqual(second), "completion posts eight fixed blocks before the queued packet");

    Check(sendQueue.FreeSendQueue(node) && transport.FreedSockets.SequenceEqual(["socket"]),
        "freeing a queue releases its associated socket");
    Check(sendQueue.GetSendQueue() is not null, "freeing a queue returns capacity to the pool");
}

static void CheckSocketHelpers()
{
    var runtime = new FakeSocketRuntime();
    var socketApi = new SHSocket(runtime);
    Check(socketApi.SetKeepALive(runtime.Socket, 10, 20), "keepalive option call succeeds");
    Check(runtime.KeepAliveValues is { OnOff: 1, KeepAliveTime: 0, KeepAliveInterval: 0 },
        "Delphi initializes only the TCP_KEEPALIVE OnOff field");

    runtime.SendResults.Enqueue(2);
    runtime.SendResults.Enqueue(-1);
    runtime.Errors.Enqueue((int)SocketError.WouldBlock);
    runtime.SendResults.Enqueue(3);
    Check(socketApi.SafeSend(runtime.Socket, [1, 2, 3, 4, 5], 5), "partial send retries the unsent suffix");
    Check(runtime.SendCalls.SequenceEqual([(0, 5), (2, 3), (2, 3)]) &&
          runtime.Sleeps.SequenceEqual([SHSocketConstants.WRITE_BUF_LOCK_TIMEOUT]),
        "SafeSend keeps exact offsets, remaining sizes, and would-block delay");

    runtime.SendCalls.Clear();
    runtime.SendResults.Clear();
    runtime.Errors.Clear();
    runtime.Sleeps.Clear();
    for (int attempt = 0; attempt < SHSocketConstants.BUFFER_FULL_COUNT; attempt++)
    {
        runtime.SendResults.Enqueue(-1);
        runtime.Errors.Enqueue((int)SocketError.WouldBlock);
    }
    Check(!socketApi.SafeSend(runtime.Socket, [9], 1) && runtime.SendCalls.Count == 128 && runtime.Sleeps.Count == 128,
        "SafeSend stops after Delphi's 128 attempts");

    Check(SHSocket.CheckSum([0x01, 0x02, 0x03]) == 0xFDFB,
        "checksum adds an odd trailing byte as the low byte");
    runtime.Addresses = [IPAddress.IPv6Loopback, IPAddress.Parse("192.0.2.9"), IPAddress.Parse("192.0.2.10")];
    Check(socketApi.GetIPFromName("example") == "192.0.2.9", "host lookup returns the first IPv4 address");

    runtime.Options.Clear();
    Socket? server = socketApi.InitTCPServer(7000);
    Check(server is not null && runtime.BoundPorts.Last() == 7000 &&
          runtime.Options.Contains((SocketOptionLevel.Socket, SocketOptionName.ExclusiveAddressUse, true)) &&
          runtime.ListenBacklogs.Last() == SHSocketConstants.LISTEN_MAX_USER_COUNT,
        "server setup preserves exclusive bind and listen backlog");
    socketApi.FreeSocket(ref server);
    Check(server is null && runtime.ClosedSockets.Count == 1 &&
          runtime.Options.Any(option => option.Name == SocketOptionName.Linger && option.Value is LingerOption { Enabled: true, LingerTime: 0 }),
        "FreeSocket clears, abortively closes, then disposes the handle");

    runtime.PendingMessage = false;
    int sleepCount = runtime.Sleeps.Count;
    socketApi.SafeSleep(1000);
    Check(runtime.Sleeps.Count == sleepCount, "legacy SafeSleep exits when the message queue is empty");
}

static void CheckSimpleClass()
{
    using (var queue = new TQueue(2))
    {
        Check(queue.Push("a") && queue.Push("b") && !queue.Push("c"), "fixed circular queue capacity");
        Check(!ReferenceEquals(queue.Peek(), queue.Last()) && Equals(queue[0], "a"),
            "queue Peek and Last expose distinct node handles while indexed access exposes data");
        Check(Equals(queue.Pop(), "a") && Equals(queue.Pop(), "b") && queue.Pop() is null,
            "queue pops FIFO values and reports empty as null");
    }

    using (var stack = new TStack(2))
    {
        Check(stack.Push("bottom") && stack.Push("top") && !stack.Push("overflow"), "fixed stack capacity");
        Check(Equals(stack.Peek(), "top") && Equals(stack.Last(), "bottom") && Equals(stack.Pop(), "top"),
            "stack peek, last, and pop preserve Delphi order");
    }

    using (var list = new TList(6))
    {
        TListIterator first = list.push_back("first")!;
        TListIterator middle = list.push_back("middle")!;
        TListIterator last = list.push_back("last")!;
        TListIterator inserted = list.insert(middle, "after-middle")!;
        Check(Equals(middle.Next?.Value, "after-middle") && ReferenceEquals(inserted.Next, last),
            "list inserts after a non-begin position");
        TListIterator pushedBack = list.insert(list.Ibegin, "begin-position-routes-to-back")!;
        Check(ReferenceEquals(list.Iend?.Prior, pushedBack), "source insert at FBegin follows push_back branch");
        Check(list.erase(inserted) && ReferenceEquals(middle.Next, last), "list erase relinks active neighbors");
    }

    using var vector = new TVector(2);
    Check(vector.push_back("a") == 0 && vector.push_back("b") == 1, "vector push_back returns the prior count");
    vector.insert(1, "middle");
    vector.Move(2, 0);
    Check(vector.List.SequenceEqual(new object?[] { "b", "a", "middle" }), "vector insert and move order");
    Check(vector.Remove("a") == 1 && vector.IndexOf("missing") == -1, "vector removal returns its old index");
    Check(SimpleNumberConversions.StrToIntEx("18") == 18, "legacy integer parser accepts digits below '9'");
    bool rejectsNine = false;
    try { _ = SimpleNumberConversions.StrToIntEx("9"); }
    catch (EStrToInt) { rejectsNine = true; }
    Check(rejectsNine, "legacy parser's strict less-than-'9' comparison is retained");
    Check(SimpleNumberConversions.IntToStrEx(123, nint.Zero) == nint.Zero &&
          SimpleNumberConversions.IntToStrLEx(123, nint.Zero) == 0,
        "source no-op integer formatting helpers remain no-ops");
}

static void CheckAlternateSimpleClassCandidate()
{
    using var queue = new GameOfGeeM2.CSharp.SelGate.TQueue(2);
    Check(queue.Push((nint)11) && queue.Push((nint)12) && !queue.Push((nint)13),
        "alternate SelGate candidate queue preserves Delphi fixed capacity");
    Check(queue.Pop() == (nint)11 && queue.Pop() == (nint)12,
        "alternate SelGate candidate queue preserves FIFO order");

    var vector = new GameOfGeeM2.CSharp.SelGate.TVector(2);
    vector.push_back((nint)1);
    vector.push_back((nint)2);
    vector.insert(1, (nint)3);
    Check(vector[0] == (nint)1 && vector[1] == (nint)3 && vector[2] == (nint)2,
        "alternate SelGate candidate vector preserves insertion order");
}

static async Task CheckSyncObjectAsync()
{
    using var sync = new TSyncObj();
    sync.Lock();
    sync.Lock();
    sync.Unlock();

    using var attempting = new ManualResetEventSlim();
    using var entered = new ManualResetEventSlim();
    Task waiter = Task.Run(() =>
    {
        attempting.Set();
        sync.Lock();
        try { entered.Set(); }
        finally { sync.Unlock(); }
    });
    Check(attempting.Wait(TimeSpan.FromSeconds(2)), "second thread reaches the lock attempt");
    Check(!entered.Wait(TimeSpan.FromMilliseconds(40)), "critical section excludes another thread");
    sync.Unlock();
    await waiter.WaitAsync(TimeSpan.FromSeconds(2));
    Check(entered.IsSet, "waiting thread enters after the owner releases the recursive lock");
}

static async Task CheckAlternateSyncObjectCandidateAsync()
{
    var sync = new GameOfGeeM2.CSharp.SelGate.TSyncObj();
    sync.Lock();
    sync.Lock();
    sync.Unlock();
    using var entered = new ManualResetEventSlim();
    Task waiter = Task.Run(() =>
    {
        sync.Lock();
        try { entered.Set(); }
        finally { sync.Unlock(); }
    });
    Check(!entered.Wait(TimeSpan.FromMilliseconds(40)),
        "alternate SelGate candidate synchronization wrapper excludes competing thread");
    sync.Unlock();
    await waiter.WaitAsync(TimeSpan.FromSeconds(2));
    Check(entered.IsSet, "alternate SelGate candidate releases the waiting owner");
    sync.Dispose();
}

sealed class QueueTransport : ILoginGateSendQueueTransport
{
    public List<byte[]> Posts { get; } = [];
    public List<object?> FreedSockets { get; } = [];
    public bool PostSend(SendQueueNode queue, ReadOnlyMemory<byte> bytes, out int errorCode)
    {
        Posts.Add(bytes.ToArray());
        errorCode = 0;
        return true;
    }
    public void FreeSocket(object? socket) => FreedSockets.Add(socket);
}

sealed class FakeSocketRuntime : IShSocketRuntime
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
    public TCP_KEEPALIVE? KeepAliveValues { get; private set; }
    public bool PendingMessage { get; set; }
    private int _lastError;
    public int LastError => _lastError;
    public uint TickCount => 1;
    public bool HasPendingMessage => PendingMessage;
    public Socket CreateSocket(AddressFamily family, SocketType type, ProtocolType protocol) =>
        new(family, type, protocol);
    public bool Bind(Socket socket, IPEndPoint endpoint) { BoundPorts.Add(endpoint.Port); return true; }
    public bool Listen(Socket socket, int backlog) { ListenBacklogs.Add(backlog); return true; }
    public bool SetSocketOption(Socket socket, SocketOptionLevel level, SocketOptionName name, object value)
    {
        Options.Add((level, name, value));
        return true;
    }
    public int GetSocketOption(Socket socket, SocketOptionLevel level, SocketOptionName name) => 4096;
    public bool SetKeepAliveValues(Socket socket, TCP_KEEPALIVE values) { KeepAliveValues = values; return true; }
    public void Close(Socket socket) { ClosedSockets.Add(socket); socket.Dispose(); }
    public int Send(Socket socket, byte[] buffer, int offset, int count)
    {
        SendCalls.Add((offset, count));
        if (SendResults.Count == 0) return count;
        int result = SendResults.Dequeue();
        if (result < 0 && Errors.Count != 0) _lastError = Errors.Dequeue();
        return result;
    }
    public IPAddress[] Resolve(string hostName) => Addresses;
    public void Sleep(int milliseconds) => Sleeps.Add(milliseconds);
}
