using System.Net;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using LoginThreadPool = GameOfGeeM2.CSharp.LoginGate.TBaseThread;
using LoginThreadInterface = GameOfGeeM2.CSharp.LoginGate.IBaseThread;
using LoginSync = GameOfGeeM2.CSharp.LoginGate.TSyncObj;
using LoginQueue = GameOfGeeM2.CSharp.LoginGate.TQueue;
using LoginStack = GameOfGeeM2.CSharp.LoginGate.TStack;
using LoginVector = GameOfGeeM2.CSharp.LoginGate.TVector;
using SelThreadPool = GameOfGeeM2.CSharp.SelGate.TBaseThread;
using SelThreadInterface = GameOfGeeM2.CSharp.SelGate.IBaseThread;
using SelSync = GameOfGeeM2.CSharp.SelGate.TSyncObj;
using SelQueue = GameOfGeeM2.CSharp.SelGate.TQueue;
using SelStack = GameOfGeeM2.CSharp.SelGate.TStack;
using SelVector = GameOfGeeM2.CSharp.SelGate.TVector;
using SelWinSock = GameOfGeeM2.CSharp.SelGate.WinSock2;
using LoginWinSock = GameOfGeeM2.CSharp.LoginGate.WinSock2;
using ClientWinSock = GameOfGeeM2.CSharp.ClientHge.WinSock2;
using ServerListData = GameOfGeeM2.CSharp.TcpListServer.ServerListData;

CheckManifest();
CheckDelphiAnchors();
CheckSimpleClassCandidates();
CheckSynchronizationCandidates();
await CheckThreadPoolCandidatesAsync();
CheckWinSockCandidates();
CheckServerListDataCandidate();

Console.WriteLine("manifest_087 Release checks passed");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void CheckManifest()
{
    string project = FindProjectRoot();
    using JsonDocument document = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "087");
    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["SelGate\\SimpleClass.pas"] = ["CSharpPort\\staged\\LoginGate\\SimpleClass.cs", "CSharpPort\\staged\\SelGate\\SimpleClass.cs"],
        ["SelGate\\SyncObj.pas"] = ["CSharpPort\\staged\\LoginGate\\SyncObj.cs", "CSharpPort\\staged\\SelGate\\SyncObj.cs"],
        ["SelGate\\ThreadPool.pas"] = ["CSharpPort\\staged\\LoginGate\\ThreadPool.cs", "CSharpPort\\staged\\SelGate\\ThreadPool.cs"],
        ["SelGate\\WinSock2.pas"] = ["CSharpPort\\staged\\Client-HGE\\WinSock2.cs", "CSharpPort\\staged\\LoginGate\\WinSock2.cs", "CSharpPort\\staged\\SelGate\\WinSock2.cs"],
        ["TcpListServer\\DelphiSource\\ServerListData.pas"] = ["CSharpPort\\staged\\TcpListServer\\ServerListData.cs"]
    };
    JsonElement[] actual = task.GetProperty("files").EnumerateArray().ToArray();
    Check(actual.Length == expected.Count, "manifest 087 contains exactly its five assigned sources");
    foreach (JsonElement file in actual)
    {
        string source = file.GetProperty("source").GetString()!;
        string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(candidate => candidate.GetString()!).ToArray();
        Check(expected.TryGetValue(source, out string[]? mapped) && candidates.SequenceEqual(mapped!),
            $"manifest 087 candidate mapping is exact for {source}");
        Check(File.Exists(Path.Combine(project, "..", source.Replace('\\', Path.DirectorySeparatorChar))),
            $"assigned Delphi source exists for {source}");
        foreach (string candidate in candidates)
        {
            string relative = candidate.Replace("CSharpPort\\", "", StringComparison.Ordinal)
                .Replace('\\', Path.DirectorySeparatorChar);
            Check(File.Exists(Path.Combine(project, relative)), $"staged candidate exists: {candidate}");
        }
    }

    string wave12 = Path.Combine(project, "validation", "wave12", "087");
    string wave13 = Path.Combine(project, "validation", "wave13", "manifest_087");
    Check(!Directory.Exists(wave12), "wave12 has no task-087 validator");
    Check(Directory.Exists(wave13), "wave13 manifest-087 validator is present");
}

static void CheckDelphiAnchors()
{
    string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));
    string simple = Read("SimpleClass.pas");
    string sync = Read("SyncObj.pas");
    string thread = Read("ThreadPool.pas");
    string winsock = Read("WinSock2.pas");
    string server = Read("ServerListData.pas");

    Check(simple.Contains("function TQueue.Push(Data: T): Boolean", StringComparison.Ordinal) &&
          simple.Contains("function TQueue.Pop: T", StringComparison.Ordinal) &&
          simple.Contains("function TStack.Push(Data: T): Boolean", StringComparison.Ordinal) &&
          simple.Contains("function TStack.Pop: T", StringComparison.Ordinal) &&
          simple.Contains("PBin^ < 57", StringComparison.Ordinal),
        "SimpleClass source anchors bounded FIFO/LIFO and legacy integer parser behavior");
    Check(sync.Contains("InitializeCriticalSection(FCSAccess)", StringComparison.Ordinal) &&
          sync.Contains("EnterCriticalSection(FCSAccess)", StringComparison.Ordinal) &&
          sync.Contains("LeaveCriticalSection(FCSAccess)", StringComparison.Ordinal) &&
          sync.Contains("DeleteCriticalSection(FCSAccess)", StringComparison.Ordinal),
        "SyncObj source anchors critical-section initialization, entry, exit, and deletion");
    Check(thread.Contains("procedure TBaseThread.AfterConstruction", StringComparison.Ordinal) &&
          thread.Contains("dwFlags := CREATE_SUSPENDED", StringComparison.Ordinal) &&
          thread.Contains("FInterfaceThread.BaseThreadRun(FTerminated)", StringComparison.Ordinal) &&
          thread.Contains("procedure WaitFor(var hThread: THANDLE; WaitTime: DWORD)", StringComparison.Ordinal),
        "ThreadPool source anchors suspended construction, interface run callback, and wait helper");
    Check(winsock.Contains("FD_SETSIZE = 64", StringComparison.Ordinal) &&
          winsock.Contains("TSocket = u_int", StringComparison.Ordinal) &&
          winsock.Contains("procedure FD_CLR(Socket: TSocket; var FDSet: TFDSet)", StringComparison.Ordinal) &&
          winsock.Contains("procedure FD_ZERO(var FDSet: TFDSet)", StringComparison.Ordinal) &&
          winsock.Contains("procedure FD_SET(Socket: TSocket; var FDSet: TFDSet)", StringComparison.Ordinal) &&
          winsock.Contains("function FD_ISSET(Socket: TSocket; var FDSet: TFDSet)", StringComparison.Ordinal) &&
          winsock.Contains("function WSAGetAsyncError", StringComparison.Ordinal) &&
          winsock.Contains("function htonl(hostlong: u_long)", StringComparison.Ordinal),
        "WinSock2 source anchors its 64-entry fd_set, DWORD socket type, helper macros, and byte-order API");
    Check(server.Contains("MIN_FILE_SIZE = 7", StringComparison.Ordinal) &&
          server.Contains("[Server]`(8 B)              ⇒ `712B584835483739676B383D`", StringComparison.Ordinal) &&
          server.Contains("自动刷新=1`(GBK 10 B)       ⇒ `4A3249554F634D36494E437976673D3D`", StringComparison.Ordinal) &&
          server.Contains("function TServerListData.EncryptLine", StringComparison.Ordinal),
        "ServerListData source anchors minimum stream size and documented encryption golden vectors");
}

static void CheckSimpleClassCandidates()
{
    using (var queue = new LoginQueue(2))
    {
        Check(queue.Push("first") && queue.Push("second") && !queue.Push("full"),
            "LoginGate candidate queue honors the fixed capacity");
        Check(Equals(queue.Pop(), "first") && Equals(queue.Pop(), "second") && queue.Pop() is null,
            "LoginGate candidate queue pops in FIFO order");
    }
    using (var stack = new LoginStack(2))
    {
        Check(stack.Push("bottom") && stack.Push("top") && !stack.Push("full"),
            "LoginGate candidate stack honors the fixed capacity");
        Check(Equals(stack.Pop(), "top") && Equals(stack.Pop(), "bottom"),
            "LoginGate candidate stack pops in LIFO order");
    }
    using (var vector = new LoginVector(2))
    {
        vector.push_back("a");
        vector.push_back("b");
        vector.insert(1, "middle");
        vector.Move(2, 0);
        Check(vector.List.SequenceEqual(new object?[] { "b", "a", "middle" }),
            "LoginGate candidate vector insertion and relocation retain order");
    }

    using (var queue = new SelQueue(2))
    {
        Check(queue.Push((nint)11) && queue.Push((nint)12) && !queue.Push((nint)13),
            "SelGate candidate queue honors the fixed capacity");
        Check(queue.Pop() == (nint)11 && queue.Pop() == (nint)12 && queue.Pop() == nint.Zero,
            "SelGate candidate queue pops in FIFO order");
    }
    var selStack = new SelStack(2);
    Check(selStack.Push((nint)21) && selStack.Push((nint)22) && !selStack.Push((nint)23) &&
          selStack.Peek() == (nint)22 && selStack.Pop() == (nint)22 && selStack.Pop() == (nint)21,
        "SelGate candidate stack honors capacity and LIFO order");
    var selVector = new SelVector(2);
    selVector.push_back((nint)31);
    selVector.push_back((nint)32);
    selVector.insert(1, (nint)33);
    selVector.Move(2, 0);
    Check(selVector[0] == (nint)32 && selVector[1] == (nint)31 && selVector[2] == (nint)33,
        "SelGate candidate vector insertion and relocation retain order");
}

static void CheckSynchronizationCandidates()
{
    CheckRecursiveSynchronization(new LoginSync(), "LoginGate");
    CheckRecursiveSynchronization(new SelSync(), "SelGate");
}

static void CheckRecursiveSynchronization(IDisposable syncDisposable, string candidate)
{
    try
    {
        dynamic sync = syncDisposable;
        sync.Lock();
        sync.Lock();
        sync.Unlock();
        sync.Unlock();
    }
    finally
    {
        syncDisposable.Dispose();
    }
    Check(true, $"{candidate} candidate supports recursive critical-section entry and exit");
}

static async Task CheckThreadPoolCandidatesAsync()
{
    var loginCallback = new TerminatingThreadCallback();
    using (var thread = new LoginThreadPool(loginCallback, start: true))
    {
        Check(loginCallback.Ran.Wait(TimeSpan.FromSeconds(5)), "LoginGate candidate starts its interface callback");
        Check(SpinWait.SpinUntil(() => thread.Exited, TimeSpan.FromSeconds(5)),
            "LoginGate candidate exits after the callback sets its termination flag");
    }

    var selCallback = new SelTerminatingThreadCallback();
    using (var thread = new SelThreadPool(selCallback, start: true))
    {
        thread.AfterConstruction();
        Check(selCallback.Ran.Wait(TimeSpan.FromSeconds(5)), "SelGate candidate starts its interface callback");
        Check(SpinWait.SpinUntil(() => thread.Exited, TimeSpan.FromSeconds(5)),
            "SelGate candidate exits after the callback sets its termination flag");
    }

    Check(GameOfGeeM2.CSharp.SelGate.ThreadPoolConstants.WT_EXECUTEINLONGTHREAD == 0x10 &&
          GameOfGeeM2.CSharp.SelGate.ThreadPoolConstants.WT_EXECUTEDELETEWAIT == 0x08 &&
          GameOfGeeM2.CSharp.SelGate.ThreadPoolConstants.THREAD_TIME_OUT == 4000 &&
          GameOfGeeM2.CSharp.SelGate.ThreadPoolConstants.MAX_QUEUE_WORK_COUNT == 1024,
        "SelGate ThreadPool candidate keeps source timeout and queue bounds");
    await Task.CompletedTask;
}

static void CheckWinSockCandidates()
{
    Check(SelWinSock.WINSOCK_VERSION == 0x0202 && LoginWinSock.WINSOCK_VERSION == 0x0202 &&
          ClientWinSock.WINSOCK_VERSION == 0x0202 && SelWinSock.FD_SETSIZE == 64 &&
          LoginWinSock.FD_SETSIZE == 64 && ClientWinSock.FD_SETSIZE == 64,
        "all WinSock2 candidates retain the source version and select-set limit");
    Check(SelWinSock.AF_INET == 2 && LoginWinSock.AF_INET == 2 && ClientWinSock.AF_INET == 2 &&
          SelWinSock.IPPROTO_TCP == 6 && LoginWinSock.IPPROTO_TCP == 6 && ClientWinSock.IPPROTO_TCP == 6,
        "all WinSock2 candidates retain the source IPv4 and TCP identifiers");

    var selSet = SelWinSock.TFDSet.Create();
    selSet.Add(17);
    selSet.Add(17);
    Check(selSet.fd_count == 2 && selSet.Contains(17), "SelGate fd_set appends duplicate handles");
    SelWinSock.FD_CLR(17, ref selSet);
    Check(selSet.fd_count == 1 && SelWinSock.FD_ISSET(17, ref selSet),
        "SelGate FD_CLR removes only the first duplicate and FD_ISSET sees the remaining value");
    SelWinSock.FD_ZERO(ref selSet);
    Check(selSet.fd_count == 0 && !SelWinSock.FD_ISSET(17, ref selSet),
        "SelGate FD_ZERO clears the logical set count");
    SelWinSock.FD_SET(23, ref selSet);
    Check(selSet.fd_count == 1 && SelWinSock.FD_ISSET(23, ref selSet),
        "SelGate FD_SET repopulates a cleared set");

    var loginSet = default(GameOfGeeM2.CSharp.LoginGate.TFDSet);
    LoginWinSock.FD_ZERO(ref loginSet);
    LoginWinSock.FD_SET((nuint)17, ref loginSet);
    LoginWinSock.FD_SET((nuint)17, ref loginSet);
    Check(loginSet.fd_count == 2 && LoginWinSock.FD_ISSET((nuint)17, in loginSet),
        "LoginGate fd_set appends duplicate handles");
    LoginWinSock.FD_CLR((nuint)17, ref loginSet);
    Check(loginSet.fd_count == 1 && LoginWinSock.FD_ISSET((nuint)17, in loginSet),
        "LoginGate fd_set removes one matching handle");

    var clientSet = ClientWinSock.LegacyFdSet32.Create();
    ClientWinSock.FD_SET(17, ref clientSet);
    ClientWinSock.FD_SET(17, ref clientSet);
    Check(clientSet.Count == 2 && ClientWinSock.FD_ISSET(17, in clientSet),
        "Client-HGE fd_set appends duplicate handles");
    ClientWinSock.FD_CLR(17, ref clientSet);
    Check(clientSet.Count == 1 && ClientWinSock.FD_ISSET(17, in clientSet),
        "Client-HGE fd_set removes one matching handle");

    Check(Marshal.SizeOf<SelWinSock.TSockAddrIn>() == 16 && Marshal.SizeOf<ClientWinSock.SockAddrIn32>() == 16,
        "SelGate and Client-HGE IPv4 socket address records retain the Delphi 16-byte packed size");
    Check(SelWinSock.NetworkToHostOrder(SelWinSock.HostToNetworkOrder(0x12345678u)) == 0x12345678u &&
          ClientWinSock.NetworkToHost(ClientWinSock.HostToNetwork(0x12345678u)) == 0x12345678u &&
          LoginWinSock.ntohl(unchecked((uint)LoginWinSock.htonl(0x12345678u))) == 0x12345678u,
        "all WinSock2 candidates round-trip 32-bit byte-order conversion");
    Check(LoginWinSock.WSAMakeSyncReply(0x1234, 0x5678) == 0x56781234 &&
          LoginWinSock.WSAGetAsyncError(0x56781234) == 0x5678,
        "LoginGate reply packing and high-word extraction match the source macros");
    Check(ClientWinSock.WSAMakeSyncReply(0x1234, 0x5678) == 0x56781234 &&
          ClientWinSock.WSAGetAsyncError(0x56781234) == 0x5678,
        "Client-HGE reply packing and high-word extraction match the source macros");
}

static void CheckServerListDataCandidate()
{
    Check(ServerListData.EncryptLine(string.Empty) == string.Empty,
        "empty line encryption preserves the Delphi early return");
    Check(ServerListData.EncryptLine("[Server]") == "712B584835483739676B383D",
        "ASCII server section matches the Delphi encryption golden vector");
    Check(ServerListData.EncryptLine("自动刷新=1") == "4A3249554F634D36494E437976673D3D",
        "GBK settings line matches the Delphi encryption golden vector");
}

static string FindProjectRoot()
{
    DirectoryInfo? current = new(AppContext.BaseDirectory);
    while (current is not null)
    {
        if (File.Exists(Path.Combine(current.FullName, "validation", "wave11", "audit-assignments.json")))
            return current.FullName;
        current = current.Parent;
    }
    throw new DirectoryNotFoundException("Could not locate CSharpPort project root.");
}

sealed class TerminatingThreadCallback : LoginThreadInterface
{
    public ManualResetEventSlim Ran { get; } = new();
    public void CloseThread() { }
    public void BaseThreadRun(ref bool terminated)
    {
        Ran.Set();
        terminated = true;
    }
}

sealed class SelTerminatingThreadCallback : SelThreadInterface
{
    public ManualResetEventSlim Ran { get; } = new();
    public void CloseThread() { }
    public void BaseThreadRun(ref bool terminated)
    {
        Ran.Set();
        terminated = true;
    }
}







