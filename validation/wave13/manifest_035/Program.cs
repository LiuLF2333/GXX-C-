using System.Net;
using System.Text;
using System.Text.Json;
using LoginGateLog = GameOfGeeM2.CSharp.LoginGate.TLogMgr;
using LoginGatePacketRules = GameOfGeeM2.CSharp.LoginGate.PacketRuleConfig;
using LoginGateMisc = GameOfGeeM2.CSharp.LoginGate.Misc;
using SelGateMisc = GameOfGeeM2.CSharp.SelGate.SelGateMisc;
using GameOfGeeM2.CSharp.LoginGate;
using GameOfGeeM2.CSharp.SelGate;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string baseDirectory = AppContext.BaseDirectory;
using var assignments = JsonDocument.Parse(File.ReadAllText(Path.Combine(baseDirectory, "audit-assignments.json")));
var task = assignments.RootElement.GetProperty("tasks").EnumerateArray()
    .Single(item => item.GetProperty("id").GetString() == "035");
var expectedMappings = new Dictionary<string, string[]>(StringComparer.Ordinal)
{
    ["LoginGate\\IPAddrFilter.pas"] = ["CSharpPort\\staged\\SelGate\\IPAddrFilter.cs"],
    ["LoginGate\\LogManager.pas"] = ["CSharpPort\\staged\\LoginGate\\LogManager.cs"],
    ["LoginGate\\MemPool.pas"] = ["CSharpPort\\staged\\SelGate\\MemPool.cs"],
    ["LoginGate\\Misc.pas"] = ["CSharpPort\\staged\\SelGate\\Misc.cs"],
    ["LoginGate\\PacketRuleConfig.pas"] =
    [
        "CSharpPort\\staged\\LoginGate\\PacketRuleConfig.cs",
        "CSharpPort\\staged\\SelGate\\PacketRuleConfig.cs"
    ]
};
var manifestFiles = task.GetProperty("files").EnumerateArray().ToArray();
Check(manifestFiles.Length == expectedMappings.Count, "task 035 has exactly five assigned Pascal sources");
var actualSources = new HashSet<string>(StringComparer.Ordinal);
foreach (var file in manifestFiles)
{
    string source = file.GetProperty("source").GetString()!;
    string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
        .Select(candidate => candidate.GetString()!).ToArray();
    Check(actualSources.Add(source), $"task 035 assigns {source} once");
    Check(expectedMappings.TryGetValue(source, out var expected) && candidates.SequenceEqual(expected, StringComparer.Ordinal),
        $"task 035 candidate mapping is exact for {source}");
    Check(File.Exists(Path.Combine(baseDirectory, source.Replace('\\', '.'))), $"Pascal source is present for {source}");
    foreach (string candidate in candidates)
        Check(File.Exists(RepositoryPath(candidate)), $"staged candidate exists for {source}: {candidate}");
}
Check(actualSources.SetEquals(expectedMappings.Keys), "task 035 source set matches the five assigned units");

string ReadPascal(string name) => File.ReadAllText(Path.Combine(baseDirectory, name + ".pas"));
string ReadCandidate(string name) => File.ReadAllText(Path.Combine(baseDirectory, name + ".candidate.cs"));
string ipSource = ReadPascal("LoginGate.IPAddrFilter");
string logSource = ReadPascal("LoginGate.LogManager");
string poolSource = ReadPascal("LoginGate.MemPool");
string miscSource = ReadPascal("LoginGate.Misc");
string packetSource = ReadPascal("LoginGate.PacketRuleConfig");
Check(ipSource.Contains("if PerIPAddr.Count + 1 > g_pConfig.m_nMaxConnectOfIP", StringComparison.Ordinal) &&
      ipSource.Contains("GetTickCount - NewIDAddr.dwIDCountTick < 4 * 1000", StringComparison.Ordinal),
    "LoginGate IP filter source defines the per-IP cap and four-second new-ID window");
Check(logSource.Contains("FormatStr = '[%s] %s'#13#10", StringComparison.Ordinal) &&
      logSource.Contains("EM_REPLACESEL", StringComparison.Ordinal) && logSource.Contains("WM_VSCROLL", StringComparison.Ordinal),
    "LoginGate log source formats CRLF lines and appends then scrolls the RichEdit");
Check(poolSource.Contains("SPACE_MEM_BLOCK_COUNT = 32", StringComparison.Ordinal) &&
      poolSource.Contains("if FInUseBlock >= FBlockCount", StringComparison.Ordinal),
    "LoginGate memory pool source reserves 32 descriptors and limits logical capacity");
Check(miscSource.Contains("MakeLong(Word(tLoginGate), wIdent)", StringComparison.Ordinal) &&
      miscSource.Contains("function ReverseIP", StringComparison.Ordinal) &&
      miscSource.Contains("function CheckAccountName", StringComparison.Ordinal),
    "LoginGate misc source fixes its program ordinal and exposes the shared helpers");
Check(packetSource.Contains("InterlockedExchange(m_nClientTimeOutTime, Value * 1000)", StringComparison.Ordinal) &&
      packetSource.Contains("UserObj.m_fHandleLogin >= 2", StringComparison.Ordinal) &&
      packetSource.Contains("dwIPLow > dwIPHigh", StringComparison.Ordinal),
    "LoginGate packet-rule source defines timeout conversion, kick branch and inclusive range normalization");

string ipCandidate = ReadCandidate("SelGate.IPAddrFilter");
string logCandidate = ReadCandidate("LoginGate.LogManager");
string poolCandidate = ReadCandidate("SelGate.MemPool");
string miscCandidate = ReadCandidate("SelGate.Misc");
string loginMiscCandidate = ReadCandidate("LoginGate.Misc");
string packetCandidate = ReadCandidate("LoginGate.PacketRuleConfig");
string alternatePacketCandidate = ReadCandidate("SelGate.PacketRuleConfig");
Check(ipCandidate.Contains("NewIdWindowMilliseconds = 4_000", StringComparison.Ordinal) &&
      ipCandidate.Contains("entry.Count + 1 > _settings.MaxConnectOfIp", StringComparison.Ordinal),
    "assigned IP filter candidate contains matching limit and time-window rules");
Check(logCandidate.Contains("\"] \" + message + \"\\r\\n\"", StringComparison.Ordinal) &&
      logCandidate.Contains("AppendRichEditText(line)", StringComparison.Ordinal),
    "assigned log candidate appends a timestamped CRLF line through the RichEdit host");
Check(poolCandidate.Contains("SPACE_MEM_BLOCK_COUNT = 32", StringComparison.Ordinal) &&
      poolCandidate.Contains("if (_inUseBlock >= _logicalBlockCount)", StringComparison.Ordinal),
    "assigned pool candidate retains the reserved descriptors and logical capacity limit");
Check(miscCandidate.Contains("runtime.NetComGate ? SelGateMiscConstants.tSelGate1 : SelGateMiscConstants.tSelGate", StringComparison.Ordinal) &&
      miscCandidate.Contains("tSelGate = 6", StringComparison.Ordinal),
    "assigned misc candidate identifies as SelGate, confirming its attribution mismatch with LoginGate");
Check(loginMiscCandidate.Contains("LoginGateGameCenterMessage.Encode", StringComparison.Ordinal) &&
      File.ReadAllText(Path.Combine(baseDirectory, "LoginGateGameCenterMessage.candidate.cs"))
          .Contains("LoginGateProgramType = 4", StringComparison.Ordinal),
    "a LoginGate-specific misc implementation exists and uses the source program ordinal");
Check(packetCandidate.Contains("namespace GameOfGeeM2.CSharp.LoginGate", StringComparison.Ordinal) &&
      packetCandidate.Contains("value * 1000", StringComparison.Ordinal),
    "primary packet-rule candidate is in the LoginGate namespace and keeps timeout units");
Check(alternatePacketCandidate.Contains("namespace GameOfGeeM2.CSharp.SelGate", StringComparison.Ordinal),
    "manifest's second packet-rule alternative is the SelGate variant");

var filterSettings = new TestFilterSettings { MaxConnectOfIp = 2, CheckNullSession = true, CheckNewIdOfIp = true, CheckNewIdOfIpThreshold = 2 };
var filterStorage = new MemoryFilterStorage
{
    [IpAddrFilter.DefaultBlockIpFile] = ["127.0.0.1", "not an address", ""],
    [IpAddrFilter.DefaultBlockIpAreaFile] = ["10.0.0.3-10.0.0.1", "bad-range"]
};
uint tick = 100;
var filter = new IpAddrFilter(filterSettings, filterStorage, () => tick);
filter.LoadBlockIpList();
filter.LoadBlockIpAreaList();
int loopback = NativeIp("127.0.0.1");
Check(filter.IsBlockIp(loopback) && filter.BlockIpList.SequenceEqual(["127.0.0.1"]),
    "IP filter loads valid permanent entries and rejects malformed lines");
filter.AddToTempBlockIpList("192.0.2.7");
Check(filter.IsBlockIp(NativeIp("192.0.2.7")), "IP filter adds and checks temporary entries");
Check(filter.IsBlockIpArea(NativeIp("10.0.0.2")) && !filter.IsBlockIpArea(NativeIp("10.0.0.4")),
    "IP filter normalizes reversed endpoints and checks range boundaries");
Check(!filter.OverConnectOfIp(loopback) && !filter.OverConnectOfIp(loopback) && filter.OverConnectOfIp(loopback),
    "IP filter enforces the configured connection cap");
filter.DeleteConnectOfIp(loopback);
Check(!filter.OverConnectOfIp(loopback), "IP filter releases one accepted connection count");
Check(!filter.CheckNewIdOfIp(loopback) && !filter.CheckNewIdOfIp(loopback) && filter.CheckNewIdOfIp(loopback),
    "IP filter trips after the selected new-ID threshold inside four seconds");
tick += 4_000;
Check(!filter.CheckNewIdOfIp(loopback), "IP filter performs source-compatible decay after the window");
filter.SaveBlockIpList();
filter.SaveBlockIpAreaList();
Check(filterStorage[IpAddrFilter.DefaultBlockIpFile].SequenceEqual(["127.0.0.1"]),
    "IP filter persistence writes the permanent list only");

var logHost = new TestLogHost { ShowLogLevel = 3 };
var logger = new LoginGateLog(logHost, _ => "12:34:56");
Check(logger.CheckLevel(3) && !logger.CheckLevel(4), "log manager compares configured and requested levels");
logger.Add("ready");
Check(logHost.Lines.SequenceEqual(["[12:34:56] ready\r\n"]), "log manager appends Delphi-formatted text with CRLF");

using (var pool = new TMemPool(2, 8))
{
    Check(pool.RealBlockCount == 34 && pool.MemoryBlockCount == 2 && pool.FreeBlock == 2,
        "memory pool exposes logical capacity plus 32 reserve descriptors");
    var first = pool.GetMemory(out uint firstId);
    var second = pool.GetMemory(out uint secondId);
    Check(first is { Length: 8 } && second is { Length: 8 } && firstId != secondId && pool.GetMemory(out uint fullId) is null && fullId == 0,
        "memory pool allocates within capacity and returns nil/zero when full");
    first![0] = 0x5A;
    Check(pool.FreeMemory(firstId) && !pool.FreeMemory(firstId), "memory pool accepts one valid free and rejects a duplicate free");
    Check(pool.FreeBlock == 1 && pool.IsRightKey(firstId), "memory pool updates usage and validates issued IDs");
    var destroyed = new List<uint>();
    pool.OnDestroyEvent = (id, _) => destroyed.Add(id);
    pool.ClearMemPool();
    Check(destroyed.SequenceEqual([secondId]) && pool.InUseBlock == 0 && pool.FreeBlock == 2,
        "memory pool clear notifies each remaining live allocation and resets the lists");
}

Check(SelGateMisc.ReverseIP(0x01020304) == 0x04030201, "misc ReverseIP swaps bytes like the Delphi helper");
int digitsRead = -1;
Check(SelGateMisc.AnsiStrToVal(new byte[] { (byte)'1', (byte)'2', (byte)'x', 0 }, ref digitsRead) == 12 && digitsRead == 2,
    "misc AnsiStrToVal returns the numeric prefix and consumed byte count");
Check(SelGateMisc.CheckAccountName("abc123z") && SelGateMisc.CheckAccountName("\u00B0\u00A1") &&
      !SelGateMisc.CheckAccountName("\u00B0") && !SelGateMisc.CheckAccountName(string.Empty),
    "misc account validation preserves the legacy ASCII and two-byte character cases");
var selHost = new TestSelGateMiscHost();
SelGateMisc.SendGameCenterMsg(selHost, 0x1234, "ABC");
Check(selHost.WParam == unchecked((int)0x12340006) && selHost.Payload.SequenceEqual(new byte[] { 65, 66, 67, 0 }),
    "the assigned Misc candidate's SelGate envelope is captured explicitly");
var loginHost = new TestLoginGateMiscHost();
LoginGateMisc.SendGameCenterMsg(loginHost, 0x1234, "ABC");
Check(loginHost.WParam == unchecked((int)0x12340004) && loginHost.Payload.SequenceEqual(new byte[] { 65, 66, 67, 0 }),
    "the LoginGate-specific candidate matches the Delphi envelope and payload");

var packetSession = new PacketRuleSession(" 192.0.2.15", NativeIp("192.0.2.15"), true, true, false, 2, new object());
var packetHost = new TestPacketRuleHost(packetSession);
var rules = new LoginGatePacketRules(packetHost);
rules.Open([], [], []);
rules.SetInteger(21, 12);
Check(packetHost.ClientTimeoutMilliseconds == 12_000 && rules.SaveEnabled,
    "packet rules convert timeout seconds to milliseconds and mark config dirty");
Check(rules.AddIpArea("10.0.0.1-10.0.0.3", out _) && rules.IsBlockedByArea("10.0.0.2") && !rules.IsBlockedByArea("10.0.0.4"),
    "packet rules add inclusive IP ranges with source-order endpoint normalization");
Check(rules.RefreshActiveList() && rules.ActiveList.Single().Text == "192.0.2.15",
    "packet rules trim active addresses and include connected, non-kicked sessions");
Check(rules.KickActive(0) && packetHost.SentSessions.SequenceEqual([packetSession]) && packetSession.KickFlag,
    "packet rules send the out-of-connection message and mark a high-handle session kicked");
rules.Save();
Check(packetHost.SavedConfigType == 1 && packetHost.SavedRanges.Count == 1,
    "packet rules save configuration and the range list");

Console.WriteLine("Wave13 manifest task 035 checks passed; LoginGate\\Misc.pas -> SelGate\\Misc.cs is an attribution mismatch (ordinals 4 vs 6/7).");

static string RepositoryPath(string manifestPath) => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
    "..", "..", "..", "..", "..", "..", "..", manifestPath.Replace('\\', Path.DirectorySeparatorChar)));
static int NativeIp(string value) => BitConverter.ToInt32(IPAddress.Parse(value).GetAddressBytes(), 0);

sealed class TestFilterSettings : IIpAddrFilterSettings
{
    public bool CheckNullSession { get; init; }
    public int MaxConnectOfIp { get; init; }
    public bool CheckNewIdOfIp { get; init; }
    public int CheckNewIdOfIpThreshold { get; init; }
}

sealed class MemoryFilterStorage : IIpAddrFilterStorage
{
    private readonly Dictionary<string, string[]> _files = new(StringComparer.Ordinal);
    public string[] this[string name] { get => _files[name]; set => _files[name] = value; }
    public bool Exists(string fileName) => _files.ContainsKey(fileName);
    public IReadOnlyList<string> ReadLines(string fileName) => _files[fileName];
    public void WriteLines(string fileName, IReadOnlyList<string> lines) => _files[fileName] = lines.ToArray();
}

sealed class TestLogHost : ILoginGateLogHost
{
    public int ShowLogLevel { get; set; }
    public List<string> Lines { get; } = [];
    public void AppendRichEditText(string text) => Lines.Add(text);
}

sealed class TestSelGateMiscHost : ISelGateMiscRuntime
{
    public bool ServiceStarted => false;
    public bool KickOverPacketSize => false;
    public GameOfGeeM2.CSharp.SelGate.BlockIpMethod BlockMethod => GameOfGeeM2.CSharp.SelGate.BlockIpMethod.Disconnect;
    public bool NetComGate => false;
    public IReadOnlyList<ISelGateMiscSession?> Users => Array.Empty<ISelGateMiscSession?>();
    public Encoding LegacyEncoding => Encoding.ASCII;
    public nint GameCenterHandle => (nint)0x5678;
    public int WParam { get; private set; }
    public byte[] Payload { get; private set; } = [];
    public void AddToTemporaryBlockList(int nativeIpAddress) { }
    public void AddToPermanentBlockList(int nativeIpAddress) { }
    public void FreeSendSocket(ISelGateMiscSession session) { }
    public void SendCopyDataMessage(nint targetHandle, int wParam, ReadOnlyMemory<byte> payload)
    {
        if (targetHandle != GameCenterHandle) throw new InvalidOperationException("SelGate sender changed the target handle.");
        WParam = wParam;
        Payload = payload.ToArray();
    }
}

sealed class TestLoginGateMiscHost : ILoginGateGameCenterRuntime
{
    public Encoding LegacyEncoding => Encoding.ASCII;
    public nint GameCenterHandle => (nint)0x5678;
    public int WParam { get; private set; }
    public byte[] Payload { get; private set; } = [];
    public void SendCopyDataMessage(nint targetHandle, int wParam, ReadOnlyMemory<byte> payload)
    {
        if (targetHandle != GameCenterHandle) throw new InvalidOperationException("LoginGate sender changed the target handle.");
        WParam = wParam;
        Payload = payload.ToArray();
    }
}

sealed class TestPacketRuleHost(PacketRuleSession session) : GameOfGeeM2.CSharp.LoginGate.IPacketRuleConfigHost
{
    public List<PacketRuleSession> SentSessions { get; } = [];
    public List<PacketRuleListItem> SavedPermanent { get; } = [];
    public IReadOnlyList<(string Text, IpArea Area)> SavedRanges { get; private set; } = [];
    public int SavedConfigType { get; private set; }
    public int ServiceUsers => 1;
    public bool ServiceStarted => true;
    public int UserArrayCount => ServiceUsers;
    public int MaxConnectOfIp => 20;
    public int ClientTimeoutMilliseconds { get; private set; } = 180_000;
    public int NormalPacketSize => 700;
    public int MaxClientPacketCount => 20;
    public int NewIdLimitLevel => 5;
    public bool CheckNewIdOfIp => true;
    public bool CheckNullSession => true;
    public bool KickOverPacketSize => true;
    public bool DefenceCcPacket => false;
    public GameOfGeeM2.CSharp.LoginGate.BlockIpMethod BlockMethod => GameOfGeeM2.CSharp.LoginGate.BlockIpMethod.Disconnect;
    public PacketRuleSession? GetUser(int index) => index == 0 ? session : null;
    public void ExchangeMaxConnectOfIp(int value) { }
    public void ExchangeClientTimeoutMilliseconds(int value) => ClientTimeoutMilliseconds = value;
    public void ExchangeNormalPacketSize(int value) { }
    public void ExchangeMaxClientPacketCount(int value) { }
    public void ExchangeNewIdLimitLevel(int value) { }
    public void ExchangeCheckNewIdOfIp(bool value) { }
    public void ExchangeCheckNullSession(bool value) { }
    public void ExchangeKickOverPacketSize(bool value) { }
    public void ExchangeDefenceCcPacket(bool value) { }
    public void SetBlockMethod(GameOfGeeM2.CSharp.LoginGate.BlockIpMethod value) { }
    public void CloseIpConnections(int ipAddress) { }
    public void SendOutOfConnection(PacketRuleSession target) => SentSessions.Add(target);
    public void FreeUserSocket(PacketRuleSession target) { }
    public bool Confirm(string prompt) => true;
    public void SaveConfig(int type) => SavedConfigType = type;
    public void SavePermanentIpList(IReadOnlyList<PacketRuleListItem> items) => SavedPermanent.AddRange(items);
    public void SaveIpAreaList(IReadOnlyList<(string Text, IpArea Area)> items) => SavedRanges = items;
    public void ReplaceTemporaryIpList(IReadOnlyList<PacketRuleListItem> items) { }
    public void ReplacePermanentIpList(IReadOnlyList<PacketRuleListItem> items) { }
    public void ReplaceIpAreaList(IReadOnlyList<(string Text, IpArea Area)> items) { }
}
