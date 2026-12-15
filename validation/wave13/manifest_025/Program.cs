using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text.Json;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

ApplicationConfiguration.Initialize();

var assignmentDocument = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
var assignment = assignmentDocument.RootElement.GetProperty("tasks").EnumerateArray()
    .Single(task => task.GetProperty("id").GetString() == "025");
var expectedMappings = new Dictionary<string, string>(StringComparer.Ordinal)
{
    ["DBServer\\Setting.pas"] = "CSharpPort\\staged\\DBServer\\Setting.cs",
    ["DBServer\\SqliteRoleDB.pas"] = "CSharpPort\\staged\\DBServer\\SqliteRoleDB.cs",
    ["DBServer\\TestSelGate.pas"] = "CSharpPort\\staged\\DBServer\\TestSelGate.cs",
    ["DBServer\\uFrmHumanExport.pas"] = "CSharpPort\\staged\\DBServer\\uFrmHumanExport.cs",
    ["DBServer\\uFrmMain.pas"] = "CSharpPort\\staged\\DBServer\\uFrmMain.cs"
};
var manifestFiles = assignment.GetProperty("files").EnumerateArray().ToArray();
Check(manifestFiles.Length == expectedMappings.Count, "manifest task 025 has exactly five assigned Pascal sources");
foreach (var file in manifestFiles)
{
    var source = file.GetProperty("source").GetString()!;
    var candidate = file.GetProperty("stagedCandidates").EnumerateArray().Single().GetString()!;
    Check(expectedMappings.TryGetValue(source, out var expectedCandidate) && candidate == expectedCandidate,
        $"task 025 mapping is exact for {source}");
    Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(source))),
        $"Pascal source is present for {source}");
}

var pascalGateSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestSelGate.pas"));
Check(pascalGateSource.Contains("Trim(EditSelGate.Text)", StringComparison.Ordinal),
    "Pascal source uses SysUtils.Trim for the selected gate address");
var routeHost = new RouteHost();
using (var gateForm = new TfrmTestSelGate(routeHost))
{
    gateForm.EditSelGate.Text = "\u00a010.2.3.4\u00a0";
    routeHost.ResolvedAddress = "10.2.3.99";
    routeHost.Port = 5101;
    gateForm.ButtonTestClick(null, EventArgs.Empty);
    Check(routeHost.LastAddress == "\u00a010.2.3.4\u00a0",
        "Delphi Trim retains NBSP while passing the address to GateRouteIP");
    Check(gateForm.EditGameGate.Text == "10.2.3.99:5101", "successful route display");

    gateForm.EditSelGate.Text = " 10.2.3.4 ";
    routeHost.ResolvedAddress = string.Empty;
    gateForm.ButtonTestClick(null, EventArgs.Empty);
    Check(routeHost.LastAddress == "10.2.3.4", "ASCII spaces are trimmed");
    Check(gateForm.EditGameGate.Text == "无此网关设置", "missing route display");
}

var mainSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmMain.pas"));
Check(mainSource.Contains("SendGameCenterMsg(SG_FORMHANDLE", StringComparison.Ordinal) &&
      mainSource.Contains("SendGameCenterMsg(SG_STARTNOW", StringComparison.Ordinal),
    "Pascal main-form startup reports its handle and start status");
var runtime = new TestRuntime();
using (var mainForm = new DbServerMainForm(runtime))
{
    Check(mainForm.ClientSize == new Size(549, 383), "main-form client dimensions");
    Check(mainForm.SelectConnectionCount == 23, "selection connection count delegates to runtime");
    mainForm.Show();

    var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(8);
    while (!runtime.Events.Contains("InitializeRoleDatabase") && DateTime.UtcNow < deadline)
    {
        Application.DoEvents();
        Thread.Sleep(10);
    }
    Application.DoEvents();

    Check(runtime.Events.Contains("InitializeRoleDatabase"), "form start timer initializes role database");
    AssertBefore(runtime.Events, "SendFormHandle", "LoadDataSaveDatabaseConfiguration");
    AssertBefore(runtime.Events, "LoadDataSaveDatabaseConfiguration", "SendStartNow");
    AssertBefore(runtime.Events, "SendStartNow", "LoadConfiguration");
    AssertBefore(runtime.Events, "LoadConfiguration", "OpenGameCenterConnection");
    AssertBefore(runtime.Events, "OpenGameCenterConnection", "InitializeRoleDatabase");
    AssertBefore(runtime.Events, "InitializeRoleDatabase", "SendStartOk");

    var stop = (Task)typeof(DbServerMainForm)
        .GetMethod("StopServiceAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
        .Invoke(mainForm, null)!;
    await stop;
    Check(runtime.Events.Contains("CloseGameCenterConnection"), "stop service closes game-center connection");

    mainForm.ReceiveGameCenterMessage(runtime.QuitMessageIdentifier);
    Application.DoEvents();
    Check(runtime.Events.Contains("Shutdown"), "remote quit reaches runtime shutdown");
}

Console.WriteLine("Wave13 manifest 025 DBServer behavior checks passed.");

static void AssertBefore(IReadOnlyList<string> events, string first, string next)
{
    var firstIndex = events.ToList().IndexOf(first);
    var nextIndex = events.ToList().IndexOf(next);
    Check(firstIndex >= 0 && nextIndex > firstIndex, $"{first} precedes {next}");
}

sealed class RouteHost : ITestSelGateHost
{
    public string ResolvedAddress { get; set; } = string.Empty;
    public int Port { get; set; }
    public string? LastAddress { get; private set; }
    public string GateRouteIP(string selectGateIp, out int gameGatePort)
    {
        LastAddress = selectGateIp;
        gameGatePort = Port;
        return ResolvedAddress;
    }
    public void OpenRouteManage(IWin32Window? owner) { }
}

sealed class TestRuntime : IDbServerRuntime, IDbServerGateSettings
{
    public List<string> Events { get; } = [];
    public ushort QuitMessageIdentifier => 9;
    public string ExecutableDirectory { get; } = Path.Combine(Path.GetTempPath(), "Manifest025-" + Guid.NewGuid().ToString("N"));
    public string ProgramName => "DBServer";
    public string ProductName => "GameOfGeeM2";
    public string ProgramDescription => "test";
    public string Website => "https://example.invalid";
    public ushort FormHandleMessageId => 1;
    public ushort StartNowMessageId => 2;
    public ushort StartOkMessageId => 3;
    public int PacketBufferSize => 4096;
    public int ServerPort => 0;
    public int GatePort => 0;
    public bool ShowBlockedIpLog => false;
    public bool ShowLogMessages { get; set; } = true;
    public bool ShowCharacterQueryLog { get; set; }
    public bool DataDatabaseReady => true;
    public bool HumanDatabaseReady => true;
    public string DataDatabaseFilePath => ExecutableDirectory;
    public RankingSchedule Ranking { get; } = new();
    public IReadOnlyList<GateRoute> Routes { get; } = Array.Empty<GateRoute>();
    public bool UsesSqliteDatabase => false;
    public bool UseActiveRunGate => false;
    public int OnlineSelectCharacters => 23;
    public string CurrentWorkStatus => string.Empty;
    public ServerCounters Counters { get; } = new();

    public void LoadConfiguration() => Events.Add("LoadConfiguration");
    public void LoadDataSaveDatabaseConfiguration() => Events.Add("LoadDataSaveDatabaseConfiguration");
    public void ExtractEmbeddedRoleDatabase(string destinationPath) => throw new InvalidOperationException("unexpected SQLite setup");
    public void InitializeRoleDatabase() => Events.Add("InitializeRoleDatabase");
    public void RunRoleDatabase() { }
    public void OpenGameCenterConnection() => Events.Add("OpenGameCenterConnection");
    public void CloseGameCenterConnection() => Events.Add("CloseGameCenterConnection");
    public bool IsAuthorizedServerAddress(IPAddress address) => true;
    public void ProcessServerPacket(TcpClient client, ReadOnlyMemory<byte> packet) { }
    public void ProcessGateBuffer(TcpClient client, ReadOnlyMemory<byte> data) { }
    public void RefreshRankings() { }
    public void LoadGateIds() { }
    public void LoadIpTable() { }
    public void LoadCharacterFilter(string fileName) { }
    public bool ShowGeneralSettings(IWin32Window owner) => false;
    public void ShowRouteManager(IWin32Window owner) { }
    public void ShowRanking(IWin32Window owner, Point position) { }
    public void ShowDataManager(IWin32Window owner) { }
    public void ShowHumanExport(IWin32Window owner) { }
    public void ShowSelectGateTest(IWin32Window owner) { }
    public void SendGameCenterMessage(ushort identifier, string text) =>
        Events.Add(identifier == FormHandleMessageId ? "SendFormHandle" : identifier == StartNowMessageId ? "SendStartNow" : identifier == StartOkMessageId ? "SendStartOk" : "SendOtherMessage");
    public IReadOnlyList<ModuleRow> GetModules() => Array.Empty<ModuleRow>();
    public int GetOnlineSelectCharacterCount() => OnlineSelectCharacters;
    public void Shutdown() => Events.Add("Shutdown");
}
