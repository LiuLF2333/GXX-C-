using System.Net;
using System.Reflection;
using System.Text.Json;
using GameOfGeeM2.CSharp.LoginGate;
using GameOfGeeM2.CSharp.SelGate;

CheckManifestAssignment();
CheckDelphiAnchors();
CheckCandidateCoverage();
CheckIocpTypeDeclarations();
CheckIpFilter();
CheckMemoryPool();
CheckLogManager();

Console.WriteLine("Wave13 manifest task 085 Release checks passed; LoginGate.IOCPTypeDef.cs is an alternate-family attribution mismatch for SelGate's no-ErrCode send API.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void CheckManifestAssignment()
{
    using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
    var task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "085");
    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        [@"SelGate\IOCPManager.pas"] = [@"CSharpPort\staged\LoginGate\IOCPManager.cs", @"CSharpPort\staged\SelGate\IOCPManager.cs"],
        [@"SelGate\IOCPTypeDef.pas"] = [@"CSharpPort\staged\LoginGate\IOCPTypeDef.cs", @"CSharpPort\staged\SelGate\IOCPTypeDef.cs"],
        [@"SelGate\IPAddrFilter.pas"] = [@"CSharpPort\staged\SelGate\IPAddrFilter.cs"],
        [@"SelGate\LogManager.pas"] = [@"CSharpPort\staged\LoginGate\LogManager.cs"],
        [@"SelGate\MemPool.pas"] = [@"CSharpPort\staged\SelGate\MemPool.cs"]
    };
    var rows = task.GetProperty("files").EnumerateArray().ToArray();
    Check(rows.Length == expected.Count, "task 085 assigns exactly five Delphi units");
    var sources = new HashSet<string>(StringComparer.Ordinal);
    foreach (var row in rows)
    {
        string source = row.GetProperty("source").GetString()!;
        string[] candidates = row.GetProperty("stagedCandidates").EnumerateArray().Select(item => item.GetString()!).ToArray();
        Check(sources.Add(source), $"source is assigned once: {source}");
        Check(expected.TryGetValue(source, out string[]? expectedCandidates) &&
              candidates.SequenceEqual(expectedCandidates!, StringComparer.Ordinal),
            $"candidate mapping exactly matches audit assignment for {source}");
        Check(File.Exists(RepositoryPath(source)), $"assigned Delphi source exists: {source}");
        foreach (string candidate in candidates)
            Check(File.Exists(RepositoryPath(candidate)), $"assigned candidate exists: {candidate}");
    }
    Check(sources.SetEquals(expected.Keys), "task 085 source set matches its five assigned units");

    string wave12 = Path.Combine(RepositoryRoot(), "GameOfGeeM2", "CSharpPort", "validation", "wave12");
    Check(File.Exists(Path.Combine(wave12, "015", "Program.cs")), "wave12/015 carries SelGate IP-filter acceptance checks");
    string wave13 = Path.Combine(RepositoryRoot(), "GameOfGeeM2", "CSharpPort", "validation", "wave13");
    Check(File.Exists(Path.Combine(wave13, "manifest_032", "Program.cs")) &&
          File.Exists(Path.Combine(wave13, "manifest_035", "Program.cs")),
        "wave13 manifest_032 and manifest_035 validators cover LoginGate IOCP/log and shared pool/filter families");
}

static void CheckDelphiAnchors()
{
    string manager = Delphi("SelGate.IOCPManager.pas");
    string io = Delphi("SelGate.IOCPTypeDef.pas");
    string filter = Delphi("SelGate.IPAddrFilter.pas");
    string log = Delphi("SelGate.LogManager.pas");
    string pool = Delphi("SelGate.MemPool.pas");

    Check(manager.Contains("SystemInfo.dwNumberOfProcessors * 2 + 2", StringComparison.Ordinal) &&
          manager.Contains("if FThreadCount > MAX_WORK_THREAD", StringComparison.Ordinal) &&
          manager.Contains("if FCount >= MAX_SERVER_COUNT", StringComparison.Ordinal) &&
          manager.Contains("FAcceptExSocket.Active := False", StringComparison.Ordinal),
        "SelGate manager source anchors worker-count cap, server-count cap, and stop lifecycle");
    Check(io.Contains("function PostIOCPSend(const PIOCPData: PIOCPCommObj): Boolean", StringComparison.Ordinal) &&
          !io.Contains("var ErrCode", StringComparison.Ordinal) &&
          io.Contains("iRc <> WSA_IO_PENDING", StringComparison.Ordinal),
        "SelGate IOCP source returns send success without the LoginGate ErrCode output");
    Check(filter.Contains("if PerIPAddr.Count + 1 > g_pConfig.m_nMaxConnectOfIP", StringComparison.Ordinal) &&
          filter.Contains("GetTickCount - NewIDAddr.dwIDCountTick < 4 * 1000", StringComparison.Ordinal) &&
          filter.Contains("dwIPLow > dwIPHigh", StringComparison.Ordinal),
        "SelGate filter source anchors connection cap, four-second ID window, and normalized ranges");
    Check(log.Contains("FormatStr = '[%s] %s'#13#10", StringComparison.Ordinal) &&
          log.Contains("EM_REPLACESEL", StringComparison.Ordinal) &&
          log.Contains("WM_VSCROLL, SB_LINEDOWN", StringComparison.Ordinal),
        "SelGate log source appends timestamped CRLF text and scrolls the RichEdit");
    Check(pool.Contains("SPACE_MEM_BLOCK_COUNT = 32", StringComparison.Ordinal) &&
          pool.Contains("if FInUseBlock >= FBlockCount", StringComparison.Ordinal) &&
          pool.Contains("InterlockedDecrement(FInUseBlock)", StringComparison.Ordinal),
        "SelGate pool source anchors reserve count, logical allocation limit, and free count update");
}

static void CheckCandidateCoverage()
{
    string selManager = Candidate("SelGate.IOCPManager.candidate.cs");
    string loginManager = Candidate("LoginGate.IOCPManager.candidate.cs");
    string selIo = Candidate("SelGate.IOCPTypeDef.candidate.cs");
    string loginIo = Candidate("LoginGate.IOCPTypeDef.candidate.cs");
    string filter = Candidate("SelGate.IPAddrFilter.candidate.cs");
    string log = Candidate("LoginGate.LogManager.candidate.cs");
    string pool = Candidate("SelGate.MemPool.candidate.cs");

    foreach (string manager in new[] { selManager, loginManager })
        Check(manager.Contains("* 2 + 2", StringComparison.Ordinal) &&
              manager.Contains("MAX_WORK_THREAD", StringComparison.Ordinal) &&
              manager.Contains("MAX_SERVER_COUNT", StringComparison.Ordinal) &&
              manager.Contains("StopService", StringComparison.Ordinal),
            "both assigned IOCP manager candidates retain Delphi lifecycle and limits");
    Check(selIo.Contains("PostIOCPSend(ref TIOCPCommObj data)", StringComparison.Ordinal) &&
          !selIo.Contains("out int errCode", StringComparison.Ordinal),
        "SelGate IOCP candidate retains its no-ErrCode send signature");
    Check(loginIo.Contains("PostIOCPSend(ref TIOCPCommObj data, out int errCode)", StringComparison.Ordinal) &&
          loginIo.Contains("errCode = WSAGetLastError()", StringComparison.Ordinal),
        "LoginGate IOCP alternate retains its distinct ErrCode behavior and is attributed separately");
    Check(filter.Contains("entry.Count + 1 > _settings.MaxConnectOfIp", StringComparison.Ordinal) &&
          filter.Contains("NewIdWindowMilliseconds = 4_000", StringComparison.Ordinal) &&
          filter.Contains("if (low > high)", StringComparison.Ordinal),
        "assigned IP filter candidate preserves limits, timer window, and range normalization");
    Check(log.Contains("message + \"\\r\\n\"", StringComparison.Ordinal) &&
          log.Contains("AppendRichEditText(line)", StringComparison.Ordinal),
        "assigned log candidate appends CRLF through the host RichEdit boundary");
    Check(pool.Contains("SPACE_MEM_BLOCK_COUNT = 32", StringComparison.Ordinal) &&
          pool.Contains("_inUseBlock >= _logicalBlockCount", StringComparison.Ordinal) &&
          pool.Contains("Interlocked", StringComparison.Ordinal) == false,
        "assigned managed pool retains the reserve and logical limit without unsafe pointer operations");
}

static void CheckIocpTypeDeclarations()
{
    MethodInfo selSend = typeof(GameOfGeeM2.CSharp.SelGate.IOCPTypeDef).GetMethod("PostIOCPSend")
        ?? throw new InvalidOperationException("SelGate PostIOCPSend missing");
    MethodInfo loginSend = typeof(GameOfGeeM2.CSharp.LoginGate.IOCPTypeDef).GetMethod("PostIOCPSend")
        ?? throw new InvalidOperationException("LoginGate PostIOCPSend missing");
    Check(selSend.GetParameters().Length == 1 && loginSend.GetParameters().Length == 2,
        "compiled candidate APIs distinguish the Delphi SelGate and LoginGate send signatures");
    Check(typeof(GameOfGeeM2.CSharp.SelGate.TIOCPCommObj).GetField("Socket")!.FieldType == typeof(uint) &&
          typeof(GameOfGeeM2.CSharp.SelGate.TIOCPCommObj).GetField("PTRIOKey") is not null,
        "SelGate IOCP record exposes the source's 32-bit socket and overlapped context fields");
}

static void CheckIpFilter()
{
    var storage = new TestFilterStorage();
    storage["block"] = ["127.0.0.1", "bad"];
    storage["areas"] = ["10.0.0.3-10.0.0.1", "bad-range"];
    var settings = new TestFilterSettings { CheckNullSession = true, MaxConnectOfIp = 2, CheckNewIdOfIp = true, CheckNewIdOfIpThreshold = 2 };
    uint tick = 100;
    var filter = new IpAddrFilter(settings, storage, () => tick, "block", "areas");
    filter.LoadBlockIpList();
    filter.LoadBlockIpAreaList();
    int loopback = NativeIp("127.0.0.1");
    Check(filter.IsBlockIp(loopback) && filter.BlockIpList.SequenceEqual(["127.0.0.1"]),
        "filter loads valid permanent IP entries and skips malformed input");
    Check(filter.IsBlockIpArea(NativeIp("10.0.0.2")) && !filter.IsBlockIpArea(NativeIp("10.0.0.4")),
        "filter normalizes reversed endpoints and tests inclusive range bounds");
    Check(!filter.OverConnectOfIp(loopback) && !filter.OverConnectOfIp(loopback) && filter.OverConnectOfIp(loopback),
        "filter applies the configured per-IP connection cap");
    filter.DeleteConnectOfIp(loopback);
    Check(!filter.OverConnectOfIp(loopback), "filter releases one per-IP connection slot");
    Check(!filter.CheckNewIdOfIp(loopback) && !filter.CheckNewIdOfIp(loopback) && filter.CheckNewIdOfIp(loopback),
        "filter checks new-ID attempts within the source four-second window");
    tick += 4_000;
    Check(!filter.CheckNewIdOfIp(loopback), "filter decays its new-ID count after the time window");
    filter.SaveBlockIpList();
    Check(storage["block"].SequenceEqual(["127.0.0.1"]), "filter persists only the permanent list");
}

static void CheckMemoryPool()
{
    using var pool = new TMemPool(2, 8);
    Check(pool.RealBlockCount == 34 && pool.FreeBlock == 2, "pool reserves 32 descriptors beyond logical capacity");
    byte[]? first = pool.GetMemory(out uint firstId);
    byte[]? second = pool.GetMemory(out uint secondId);
    Check(first is { Length: 8 } && second is { Length: 8 } && firstId != secondId &&
          pool.GetMemory(out uint fullId) is null && fullId == 0,
        "pool allocates within capacity and reports full capacity without pointer exposure");
    var destroyed = new List<uint>();
    pool.OnDestroyEvent = (id, _) => destroyed.Add(id);
    Check(pool.FreeMemory(firstId) && !pool.FreeMemory(firstId), "pool accepts one valid free and rejects a duplicate");
    pool.ClearMemPool();
    Check(destroyed.SequenceEqual([secondId]) && pool.InUseBlock == 0 && pool.FreeBlock == 2,
        "pool notifies remaining live blocks and resets after ClearMemPool");
}

static void CheckLogManager()
{
    var host = new TestLogHost { ShowLogLevel = 3 };
    var logger = new TLogMgr(host, _ => "12:34:56");
    Check(logger.CheckLevel(3) && !logger.CheckLevel(4), "log manager compares the configured level");
    logger.Add("ready");
    Check(host.Lines.SequenceEqual(["[12:34:56] ready\r\n"]), "log manager emits the Delphi timestamp and CRLF format");
}

static string Delphi(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));
static string Candidate(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));
static int NativeIp(string ip) => BitConverter.ToInt32(IPAddress.Parse(ip).GetAddressBytes(), 0);
static string RepositoryRoot()
{
    DirectoryInfo? current = new(AppContext.BaseDirectory);
    while (current is not null)
    {
        if (File.Exists(Path.Combine(current.FullName, "GameOfGeeM2", "SelGate", "IOCPManager.pas"))) return current.FullName;
        current = current.Parent;
    }
    throw new DirectoryNotFoundException("Could not locate the SelGate Delphi source tree.");
}
static string RepositoryPath(string path) => Path.Combine(RepositoryRoot(), "GameOfGeeM2", path.Replace('\\', Path.DirectorySeparatorChar));

sealed class TestFilterSettings : IIpAddrFilterSettings
{
    public bool CheckNullSession { get; init; }
    public int MaxConnectOfIp { get; init; }
    public bool CheckNewIdOfIp { get; init; }
    public int CheckNewIdOfIpThreshold { get; init; }
}

sealed class TestFilterStorage : IIpAddrFilterStorage
{
    private readonly Dictionary<string, string[]> _files = new(StringComparer.Ordinal);
    public string[] this[string name] { get => _files[name]; set => _files[name] = value; }
    public bool Exists(string fileName) => _files.ContainsKey(fileName);
    public IReadOnlyList<string> ReadLines(string fileName) => _files[fileName];
    public void WriteLines(string fileName, IReadOnlyList<string> lines) => _files[fileName] = lines.ToArray();
}

sealed class TestLogHost : ILoginGateLogHost
{
    public int ShowLogLevel { get; init; }
    public List<string> Lines { get; } = [];
    public void AppendRichEditText(string text) => Lines.Add(text);
}
