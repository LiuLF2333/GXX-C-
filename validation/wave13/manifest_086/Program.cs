using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using GameOfGeeM2.CSharp.LoginGate;
using GameOfGeeM2.CSharp.SelGate;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        CheckManifest();
        CheckMisc();
        CheckProtocol();
        CheckSendQueue();
        CheckSocketHelpers();
        CheckPacketRules();
        Console.WriteLine("Wave13 manifest 086 Release checks passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + message);
    }

    private static void CheckManifest()
    {
        string baseDirectory = AppContext.BaseDirectory;
        string root = FindRepositoryRoot(baseDirectory);
        string assignmentPath = Path.Combine(baseDirectory, "audit-assignments.json");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(assignmentPath));
        JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
            .Single(item => item.GetProperty("id").GetString() == "086");

        var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["SelGate\\Misc.pas"] = ["CSharpPort\\staged\\SelGate\\Misc.cs"],
            ["SelGate\\PacketRuleConfig.pas"] =
            [
                "CSharpPort\\staged\\LoginGate\\PacketRuleConfig.cs",
                "CSharpPort\\staged\\SelGate\\PacketRuleConfig.cs"
            ],
            ["SelGate\\Protocol.pas"] = ["CSharpPort\\staged\\SelGate\\Protocol.cs"],
            ["SelGate\\SendQueue.pas"] = ["CSharpPort\\staged\\LoginGate\\SendQueue.cs"],
            ["SelGate\\SHSocket.pas"] = ["CSharpPort\\staged\\SelGate\\SHSocket.cs"]
        };
        JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
        Check(files.Length == expected.Count, "task 086 has exactly its five assigned Pascal sources");
        var actualSources = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonElement file in files)
        {
            string source = file.GetProperty("source").GetString()!;
            string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
                .Select(candidate => candidate.GetString()!).ToArray();
            Check(actualSources.Add(source), $"source {source} is assigned once");
            Check(expected.TryGetValue(source, out string[]? expectedCandidates) &&
                  candidates.SequenceEqual(expectedCandidates, StringComparer.Ordinal),
                $"task 086 exact candidate mapping for {source}");
            Check(File.Exists(Path.Combine(baseDirectory, Path.GetFileName(source))),
                $"Delphi source is staged for {source}");
            foreach (string candidate in candidates)
                Check(File.Exists(Path.Combine(root, candidate.Replace('\\', Path.DirectorySeparatorChar))),
                    $"listed candidate exists for {source}: {candidate}");
        }
        Check(actualSources.SetEquals(expected.Keys), "task 086 source inventory matches the exact five sources");
        Check(!Directory.Exists(Path.Combine(root, "CSharpPort", "validation", "wave12", "086")),
            "there is no wave12 task 086 validator");
    }

    private static void CheckMisc()
    {
        string source = ReadSource("Misc");
        Check(source.Contains("function ReverseIP", StringComparison.Ordinal) &&
              source.Contains("while ((c >= '0') and (c <= '9'))", StringComparison.Ordinal) &&
              source.Contains("MakeLong(Word(tSelGate), wIdent)", StringComparison.Ordinal) &&
              source.Contains("MakeLong(Word(tSelGate1), wIdent)", StringComparison.Ordinal) &&
              source.Contains("sName[I] >= #$B0", StringComparison.Ordinal),
            "SelGate Misc source anchors its IP, digit, message, and account-name helpers");

        Check(SelGateMiscConstants.SG_FORMHANDLE == 1000 &&
              SelGateMiscConstants.SG_STARTNOW == 1001 &&
              SelGateMiscConstants.SG_STARTOK == 1002 &&
              SelGateMiscConstants.SG_ACTIVE == 1003 &&
              SelGateMiscConstants.GS_QUIT == 2000,
            "SelGate Misc message identifiers retain their Delphi values");
        Check(SelGateMiscConstants.tDBServer == 0 && SelGateMiscConstants.tLoginGate == 4 &&
              SelGateMiscConstants.tLoginGate1 == 5 && SelGateMiscConstants.tSelGate == 6 &&
              SelGateMiscConstants.tSelGate1 == 7 && SelGateMiscConstants.tRunGate7 == 15,
            "SelGate program enum ordinals retain the Delphi values");
        Check(SelGateMisc.ReverseIP(0x01020304) == 0x04030201,
            "ReverseIP reverses the four address bytes");
        int consumed = -1;
        Check(SelGateMisc.AnsiStrToVal([49, 50, 51, 120, 0], ref consumed) == 123 && consumed == 3,
            "AnsiStrToVal parses digits up to the first non-digit and reports consumed bytes");
        Check(SelGateMisc.AnsiStrToVal([120, 0], ref consumed) == 0 && consumed == 0,
            "AnsiStrToVal reports no digits for a non-digit prefix");
        Check(SelGateMisc.CheckAccountName("abc123z") &&
              SelGateMisc.CheckAccountName("\u00B0\u00A1") &&
              !SelGateMisc.CheckAccountName("\u00B0") &&
              !SelGateMisc.CheckAccountName(string.Empty),
            "account-name predicate preserves the source character ranges and pair requirement");

        var runtime = new MiscRuntime { NetComGate = false, LegacyEncoding = Encoding.ASCII };
        SelGateMisc.SendGameCenterMsg(runtime, 0x1234, "ABC");
        Check(runtime.WParam == unchecked((int)0x12340006) &&
              runtime.TargetHandle == runtime.GameCenterHandle &&
              runtime.Payload.SequenceEqual(new byte[] { 65, 66, 67, 0 }),
            "normal SelGate sends program ordinal 6 and a NUL-terminated legacy payload");
        runtime.NetComGate = true;
        SelGateMisc.SendGameCenterMsg(runtime, 0xABCD, "");
        Check(runtime.WParam == unchecked((int)0xABCD0007) && runtime.Payload.SequenceEqual(new byte[] { 0 }),
            "NetComGate selects SelGate ordinal 7 and empty messages still include the NUL");

        var session = new MiscSession { NativeIpAddress = 0x01020304, LoginHandleState = 2, ServerObjectId = 17 };
        runtime.ServiceStarted = true;
        runtime.Users = [session];
        SelGateMisc.CloseIPConnect(runtime, session.NativeIpAddress);
        Check(session.SentServerObjectIds.SequenceEqual([17]) && session.KickPending,
            "CloseIPConnect sends the source out-of-connection action for an established session");
        session.KickPending = false;
        session.LoginHandleState = 1;
        SelGateMisc.CloseIPConnect(runtime, session.NativeIpAddress);
        Check(runtime.FreedSessions.SequenceEqual([session]),
            "CloseIPConnect frees the socket for a session below login handle state 2");
        Check(SelGateMisc.KickUser(runtime, session.NativeIpAddress),
            "packet-size policy allows traffic when the configured guard is disabled");
        runtime.KickOverPacketSize = true;
        runtime.BlockMethod = GameOfGeeM2.CSharp.SelGate.BlockIpMethod.Disconnect;
        Check(!SelGateMisc.KickUser(runtime, session.NativeIpAddress),
            "disconnect policy refuses an oversized packet without adding a block rule");
        runtime.BlockMethod = GameOfGeeM2.CSharp.SelGate.BlockIpMethod.TemporaryBlock;
        Check(!SelGateMisc.KickUser(runtime, session.NativeIpAddress) &&
              runtime.TemporaryBlocks.SequenceEqual([session.NativeIpAddress]),
            "temporary policy records the address and refuses the oversized packet");
    }

    private static void CheckProtocol()
    {
        string source = ReadSource("Protocol");
        Check(source.Contains("_STR_NOW_START = '正在启动角色网关...'", StringComparison.Ordinal) &&
              source.Contains("_IDM_TIMER_THREAD_INFO = _IDM_SERVERSOCK_MSG + 4", StringComparison.Ordinal) &&
              source.Contains("TSvrCmdPack = packed record", StringComparison.Ordinal) &&
              source.Contains("TBlockIPMethod = (mDisconnect, mBlock, mBlockList)", StringComparison.Ordinal) &&
              source.Contains("g_boNetComGate: Boolean", StringComparison.Ordinal),
            "SelGate protocol source anchors its caption, message offsets, packed record, enum, and gate flag");
        Check(Protocol._STR_NOW_START == "正在启动角色网关..." &&
              Protocol._STR_STARTED == "角色网关启动完成..." &&
              Protocol._IDM_SERVERSOCK_MSG == 0x0400 + 1000 &&
              Protocol._IDM_TIMER_THREAD_INFO == 0x0400 + 1004,
            "SelGate protocol captions and WM_USER message offsets match Delphi");
        Check((byte)TBlockIPMethod.mDisconnect == 0 && (byte)TBlockIPMethod.mBlock == 1 &&
              (byte)TBlockIPMethod.mBlockList == 2 && (byte)TSockThreadStutas.stTimeOut == 2,
            "one-byte Delphi protocol enums preserve their ordinals");
        ProtocolLayout.Validate();
        Check(Marshal.SizeOf<TSvrCmdPack>() == 20 && Marshal.OffsetOf<TSvrCmdPack>(nameof(TSvrCmdPack.GGSock)).ToInt32() == 12,
            "server packet layout preserves its Delphi size and GGSock offset");
    }

    private static void CheckSendQueue()
    {
        string source = ReadSource("SendQueue");
        Check(source.Contains("SEND_BUFFER_LEN = 08 * 1024", StringComparison.Ordinal) &&
              source.Contains("SEND_BLOCK_LEN = 01 * 1024", StringComparison.Ordinal) &&
              source.Contains("function TSendQueue.AddBuffer2", StringComparison.Ordinal) &&
              source.Contains("function TSendQueue.GetBuffer", StringComparison.Ordinal),
            "SelGate SendQueue source anchors the 8 KiB buffer, 1 KiB chunks and queue operations");

        var transport = new QueueTransport();
        using var queue = new TSendQueue(1, transport);
        SendQueueNode node = queue.GetSendQueue("socket") ?? throw new InvalidOperationException("FAILED: first queue allocation");
        Check(queue.GetSendQueue() is null, "send queue pool enforces its configured session bound");
        Check(queue.AddBuffer(node, []) == TSendQueue.ADD_BUFFER_TO_QUEUE_OK && transport.Posts.Count == 0,
            "zero-byte input is ignored with the source success result");
        Check(queue.AddBuffer(node, new byte[TSendQueue.SEND_BUFFER_LEN + 1]) == TSendQueue.ADD_BUFFER_TO_QUEUE_OK && transport.Posts.Count == 0,
            "packets larger than the 8 KiB source limit are ignored");

        byte[] first = Enumerable.Repeat((byte)0x11, TSendQueue.SEND_BUFFER_LEN).ToArray();
        byte[] second = [0x22, 0x23, 0x24];
        Check(queue.AddBuffer(node, first) == TSendQueue.ADD_BUFFER_TO_QUEUE_OK &&
              node.CurrentSendBuffer.Length == TSendQueue.SEND_BLOCK_LEN,
            "the fixed buffer starts transmission in 1 KiB blocks");
        Check(queue.AddBuffer(node, second) == TSendQueue.ADD_BUFFER_TO_QUEUE_OK && node.DynamicPacketCount == 1,
            "a packet behind a full fixed buffer is deferred in FIFO order");
        int completions = 0;
        while (node.IsSending && completions++ < 16)
            Check(queue.GetBuffer(node), "send completion advances or drains the queued packet");
        Check(completions < 16 && !node.IsSending, "send queue eventually drains");
        byte[] sent = transport.Posts.SelectMany(static packet => packet).ToArray();
        Check(sent.SequenceEqual(first.Concat(second)) &&
              transport.Posts.Take(8).All(static packet => packet.Length == TSendQueue.SEND_BLOCK_LEN) &&
              transport.Posts.Last().SequenceEqual(second),
            "fixed-buffer chunks and deferred packets preserve source byte order");
        Check(queue.FreeSendQueue(node) && transport.FreedSockets.SequenceEqual(["socket"]) &&
              queue.GetSendQueue() is not null,
            "freeing a queue releases its socket and returns its bounded capacity");
    }

    private static void CheckSocketHelpers()
    {
        string source = ReadSource("SHSocket");
        Check(source.Contains("BUFFER_FULL_COUNT = 128", StringComparison.Ordinal) &&
              source.Contains("WRITE_BUF_LOCK_TIMEOUT = 20", StringComparison.Ordinal) &&
              source.Contains("LISTEN_MAX_USER_COUNT = 200", StringComparison.Ordinal) &&
              source.Contains("function CheckSum(Buffer: PWord; size: Integer): Word", StringComparison.Ordinal) &&
              source.Contains("function SetKeepALive(Socket: TSocket; timeout, TimePos: DWORD)", StringComparison.Ordinal),
            "SelGate socket source anchors retry, listen, checksum, and keepalive helpers");

        var runtime = new FakeSocketRuntime();
        var socketApi = new SHSocket(runtime);
        Check(socketApi.SetKeepALive(runtime.Socket, 10, 20) &&
              runtime.KeepAliveValues is { OnOff: SHSocketConstants.RCVALL_ON },
            "keepalive request sets the initialized Delphi OnOff field");
        runtime.SendResults.Enqueue(2);
        runtime.SendResults.Enqueue(-1);
        runtime.Errors.Enqueue((int)SocketError.WouldBlock);
        runtime.SendResults.Enqueue(3);
        Check(socketApi.SafeSend(runtime.Socket, [1, 2, 3, 4, 5], 5) &&
              runtime.SendCalls.SequenceEqual([(0, 5), (2, 3), (2, 3)]) &&
              runtime.Sleeps.SequenceEqual([SHSocketConstants.WRITE_BUF_LOCK_TIMEOUT]),
            "SafeSend retries partial data and would-block with source offsets and delay");
        runtime.SendCalls.Clear();
        runtime.SendResults.Clear();
        runtime.Errors.Clear();
        runtime.Sleeps.Clear();
        for (int i = 0; i < SHSocketConstants.BUFFER_FULL_COUNT; i++)
        {
            runtime.SendResults.Enqueue(-1);
            runtime.Errors.Enqueue((int)SocketError.WouldBlock);
        }
        Check(!socketApi.SafeSend(runtime.Socket, [9], 1) &&
              runtime.SendCalls.Count == SHSocketConstants.BUFFER_FULL_COUNT &&
              runtime.Sleeps.Count == SHSocketConstants.BUFFER_FULL_COUNT,
            "SafeSend stops after the source's 128 would-block attempts");

        Check(SHSocket.CheckSum([0x01, 0x02, 0x03]) == 0xFDFB,
            "checksum covers full words and the trailing byte in low-byte order");
        runtime.Addresses = [IPAddress.IPv6Loopback, IPAddress.Parse("192.0.2.9")];
        Check(socketApi.GetIPFromName("example") == "192.0.2.9",
            "hostname lookup chooses the first IPv4 address");
        runtime.Options.Clear();
        Socket? server = socketApi.InitTCPServer(7000);
        Check(server is not null && runtime.BoundPorts.Last() == 7000 &&
              runtime.Options.Contains((SocketOptionLevel.Socket, SocketOptionName.ExclusiveAddressUse, true)) &&
              runtime.ListenBacklogs.Last() == SHSocketConstants.LISTEN_MAX_USER_COUNT,
            "server initialization keeps exclusive bind and source listen backlog");
        socketApi.FreeSocket(ref server);
        Check(server is null && runtime.ClosedSockets.Count == 1 &&
              runtime.Options.Any(option => option.Name == SocketOptionName.Linger &&
                  option.Value is LingerOption { Enabled: true, LingerTime: 0 }),
            "FreeSocket clears and abortively closes its owned socket");
        int sleepCount = runtime.Sleeps.Count;
        runtime.PendingMessage = false;
        socketApi.SafeSleep(1000);
        Check(runtime.Sleeps.Count == sleepCount, "SafeSleep exits when no queued message remains");
    }

    private static void CheckPacketRules()
    {
        string source = ReadSource("PacketRuleConfig");
        Check(source.Contains("TBlockIPMethod", StringComparison.Ordinal) &&
              source.Contains("Value * 1000", StringComparison.Ordinal) &&
              source.Contains("dwIPLow > dwIPHigh", StringComparison.Ordinal) &&
              source.Contains("Misc.CloseIPConnect", StringComparison.Ordinal) &&
              source.Contains("SaveBlockIPAreaList()", StringComparison.Ordinal),
            "SelGate packet-rule source anchors timeout units, normalized ranges, connection closing and persistence");

        var host = new PacketRuleHost();
        host.Settings.MaxConnectOfIp = 31;
        host.Settings.ClientTimeoutMilliseconds = 123_000;
        host.Settings.NormalClientPacketSize = 900;
        host.Settings.MaxClientPacketCount = 27;
        var session = new PacketRuleSession("192.0.2.15", NativeIp("192.0.2.15"), true, false, 2, 15);
        host.Sessions.Add(session);
        var form = new PacketRuleConfigForm(host);
        Check(form.ShowOpen && form.ActiveList.Items.Count == 1 && form.SaveEnabled == false,
            "form load projects live sessions and clears the initial dirty flag");
        form.AddTemporary("192.0.2.20");
        form.AddTemporary("192.0.2.20");
        Check(host.TemporaryBlockList.Count == 1 && form.TemporaryList.Items.Count == 1,
            "adding an existing temporary address preserves the single source list entry");
        Check(form.AddIpRange("10.0.0.3-10.0.0.1") &&
              host.BlockedIpRanges.Single() is { Low: 0x0A000001, High: 0x0A000003 } &&
              !form.AddIpRange("10.0.0.1-10.0.0.3"),
            "range addition normalizes endpoint order and rejects duplicate bounds");
        Check(form.SaveEnabled, "adding a range marks configuration dirty");
        form.Save();
        Check(host.SavedConfigSections.SequenceEqual([1]) && host.BlockListSaves == 1 && host.RangeListSaves == 1 &&
              !form.SaveEnabled,
            "save persists configuration and both source block lists");

        form.RefreshActive();
        Check(form.ActiveList.SelectedIndex == -1, "unselected active-list actions remain inert");
        form.ActiveList.SelectedIndex = 0;
        Check(form.ConfirmAndKickSelectedActive() && session.OutOfConnectionSent && session.KickPending,
            "confirmed kick sends the source server message and marks its session pending");
        form.Dispose();

        Check(Enum.GetValues<GameOfGeeM2.CSharp.LoginGate.BlockIpMethod>().Length == 3,
            "the listed LoginGate packet-rule alternative is compiled with its three policies");
    }

    private static string ReadSource(string unit) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, unit + ".pas"));

    private static string FindRepositoryRoot(string directory)
    {
        DirectoryInfo? current = new(directory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "CSharpPort", "validation", "wave11", "audit-assignments.json")))
                return current.FullName;
            current = current.Parent;
        }
        throw new DirectoryNotFoundException("Workspace root containing GameOfGeeM2 was not found.");
    }

    private static int NativeIp(string value) => BitConverter.ToInt32(IPAddress.Parse(value).GetAddressBytes(), 0);

    private sealed class MiscRuntime : ISelGateMiscRuntime
    {
        public bool ServiceStarted { get; set; }
        public bool KickOverPacketSize { get; set; }
        public GameOfGeeM2.CSharp.SelGate.BlockIpMethod BlockMethod { get; set; }
        public bool NetComGate { get; set; }
        public IReadOnlyList<ISelGateMiscSession?> Users { get; set; } = [];
        public Encoding LegacyEncoding { get; set; } = Encoding.ASCII;
        public nint GameCenterHandle => (nint)0x5678;
        public nint TargetHandle { get; private set; }
        public int WParam { get; private set; }
        public byte[] Payload { get; private set; } = [];
        public List<int> TemporaryBlocks { get; } = [];
        public List<int> PermanentBlocks { get; } = [];
        public List<ISelGateMiscSession> FreedSessions { get; } = [];
        public void AddToTemporaryBlockList(int nativeIpAddress) => TemporaryBlocks.Add(nativeIpAddress);
        public void AddToPermanentBlockList(int nativeIpAddress) => PermanentBlocks.Add(nativeIpAddress);
        public void FreeSendSocket(ISelGateMiscSession session) => FreedSessions.Add(session);
        public void SendCopyDataMessage(nint targetHandle, int wParam, ReadOnlyMemory<byte> payload)
        {
            TargetHandle = targetHandle;
            WParam = wParam;
            Payload = payload.ToArray();
        }
    }

    private sealed class MiscSession : ISelGateMiscSession
    {
        public bool HasGameServer { get; set; } = true;
        public bool GameServerActive { get; set; } = true;
        public int NativeIpAddress { get; set; }
        public int LoginHandleState { get; set; }
        public int ServerObjectId { get; set; }
        public bool KickPending { get; set; }
        public List<int> SentServerObjectIds { get; } = [];
        public void SendOutOfConnection(int serverObjectId) => SentServerObjectIds.Add(serverObjectId);
        public void CloseClientSocket() { }
    }

    private sealed class PacketRuleHost : GameOfGeeM2.CSharp.SelGate.IPacketRuleConfigHost
    {
        public PacketRuleSettings Settings { get; } = new();
        public bool ServiceStarted => true;
        public IList<IPacketRuleSession?> Sessions { get; } = new List<IPacketRuleSession?>();
        public IList<PacketRuleEntry> TemporaryBlockList { get; } = new List<PacketRuleEntry>();
        public IList<PacketRuleEntry> PermanentBlockList { get; } = new List<PacketRuleEntry>();
        public IList<IpAddressRange> BlockedIpRanges { get; } = new List<IpAddressRange>();
        public List<int> SavedConfigSections { get; } = [];
        public int BlockListSaves { get; private set; }
        public int RangeListSaves { get; private set; }
        public void SaveConfig(int section) => SavedConfigSections.Add(section);
        public void SaveBlockIpList() => BlockListSaves++;
        public void SaveBlockIpAreaList() => RangeListSaves++;
        public void CloseConnectionsFromIp(int nativeIpAddress) { }
        public bool Confirm(string message, string caption) => true;
        public void ShowMessage(string message, string caption, MessageBoxIcon icon) { }
        public bool TryPrompt(string caption, string prompt, string initialValue, out string value)
        {
            value = initialValue;
            return false;
        }
    }

    private sealed class PacketRuleSession(string ip, int nativeIp, bool active, bool kickPending,
        int loginHandle, int serverObjectId) : IPacketRuleSession
    {
        public string IpAddress { get; } = ip;
        public string? CharacterName => null;
        public bool GameServerActive { get; set; } = active;
        public bool KickPending { get; set; } = kickPending;
        public int LoginHandleState { get; } = loginHandle;
        public int ServerObjectId { get; } = serverObjectId;
        public int NativeIpAddress { get; } = nativeIp;
        public bool OutOfConnectionSent { get; private set; }
        public void SendOutOfConnection() => OutOfConnectionSent = true;
        public void CloseClientSocket() { }
    }

    private sealed class QueueTransport : ILoginGateSendQueueTransport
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

    private sealed class FakeSocketRuntime : IShSocketRuntime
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
}
