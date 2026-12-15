using System.Net;
using GameOfGeeM2.CSharp.LoginGate;

CheckDelphiCompositionBoundary();
CheckLiveSettingsAndPersistentRules();
CheckDialogRouting();
Console.WriteLine("LoginGate configuration host strict Release checks passed.");

static void CheckDelphiCompositionBoundary()
{
    string dpr = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "sources", "LoginGate.dpr"));
    string app = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "sources", "AppMain.pas"));
    string candidate = File.ReadAllText(Path.Combine(RepoRoot(), "staged", "LoginGate", "LoginGateConfigurationHost.cs"));

    foreach (string dependency in new[] { "Protocol", "IOCPManager", "AcceptExWorkedThread", "ClientSession", "ClientThread", "SHSocket" })
        Check(dpr.Contains(dependency, StringComparison.Ordinal), $"Delphi startup includes {dependency}");
    Check(app.Contains("InitIOCPServer", StringComparison.Ordinal) && app.Contains("UserReadBuffer", StringComparison.Ordinal) &&
          app.Contains("SendGameCenterMsg", StringComparison.Ordinal) && app.Contains("StartService", StringComparison.Ordinal),
        "Delphi form composes service callbacks and GameCenter/application lifecycle");
    Check(candidate.Contains("deliberately does not implement", StringComparison.Ordinal) &&
          candidate.Contains("ILoginGateConfigurationHost", StringComparison.Ordinal),
        "the production adapter states its narrow endpoint scope instead of claiming to be a full AppMain host");
}

static void CheckLiveSettingsAndPersistentRules()
{
    var ini = new MemoryIni();
    var storage = new MemoryFilterStorage();
    using var config = new TConfigMgr(ini);
    var host = new LoginGateConfigurationHostAdapter(config, storage, "blocked.txt", "areas.txt");

    Check(host.CheckNullSession && host.MaxConnectOfIp == 20 && host.CheckNewIdOfIp && host.CheckNewIdOfIpThreshold == 5,
        "filter settings initially expose LoginGate ConfigManager defaults");
    Check(!host.AddressFilter.OverConnectOfIP(IPAddress.Parse("192.0.2.7")), "first accepted address is counted");
    config.m_nMaxConnectOfIP = 1;
    Check(host.AddressFilter.OverConnectOfIP(IPAddress.Parse("192.0.2.7")), "the filter sees live configuration changes");
    host.AddressFilter.DeleteConnectOfIP(IPAddress.Parse("192.0.2.7"));

    Check(host.AddBlockedIp("198.51.100.9"), "valid exact address is persisted");
    Check(host.AddressFilter.ShouldBlock(IPAddress.Parse("198.51.100.9")), "persisted exact rule immediately blocks in the live filter");
    Check(!host.AddBlockedIp("198.51.100.9") && !host.AddBlockedIp("bad address"), "duplicate and invalid exact addresses are rejected");
    Check(host.RemoveBlockedIp("198.51.100.9") && !host.AddressFilter.ShouldBlock(IPAddress.Parse("198.51.100.9")),
        "removing an exact rule persists and refreshes the live filter");

    Check(host.AddBlockedIpArea("203.0.113.9-203.0.113.2"), "valid reversed range is persisted as entered");
    Check(host.AddressFilter.ShouldBlock(IPAddress.Parse("203.0.113.5")), "range endpoints are normalized for matching");
    Check(!host.AddBlockedIpArea("203.0.113.2--203.0.113.9") && !host.AddBlockedIpArea("bad-range"),
        "malformed address ranges are rejected");
    Check(host.RemoveBlockedIpArea("203.0.113.9-203.0.113.2") && !host.AddressFilter.ShouldBlock(IPAddress.Parse("203.0.113.5")),
        "removing a range refreshes the live filter");
    Check(storage.ReadLines("blocked.txt").Count == 0 && storage.ReadLines("areas.txt").Count == 0,
        "block-list edits are saved through the injected production storage boundary");
    host.Dispose();
}

static void CheckDialogRouting()
{
    var presenter = new RecordingDialogs();
    using var config = new TConfigMgr(new MemoryIni());
    using var host = new LoginGateConfigurationHostAdapter(config, new MemoryFilterStorage(),
        "blocked.txt", "areas.txt", presenter);
    using var owner = new Form();

    Check(host.ShowConfigurationDialog(false, owner) == DialogResult.OK && presenter.GeneralCalls == 1 && presenter.FilterCalls == 0,
        "general configuration routes to the staged GeneralConfig presenter");
    Check(host.ShowConfigurationDialog(true, owner) == DialogResult.Yes && presenter.FilterCalls == 1,
        "IP filter configuration routes to the live block-list editor presenter");
}

static string RepoRoot() => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class MemoryIni : ILoginGateIniFile
{
    public string ReadString(string section, string ident, string defaultValue) => defaultValue;
    public void WriteString(string section, string ident, string value) { }
    public int ReadInteger(string section, string ident, int defaultValue) => defaultValue;
    public void WriteInteger(string section, string ident, int value) { }
    public bool ReadBool(string section, string ident, bool defaultValue) => defaultValue;
    public void WriteBool(string section, string ident, bool value) { }
    public double ReadFloat(string section, string ident, double defaultValue) => defaultValue;
    public void WriteFloat(string section, string ident, double value) { }
    public void Dispose() { }
}

sealed class MemoryFilterStorage : ILoginGateIpAddrFilterStorage
{
    private readonly Dictionary<string, string[]> _files = new(StringComparer.Ordinal);
    public bool Exists(string fileName) => _files.ContainsKey(fileName);
    public IReadOnlyList<string> ReadLines(string fileName) => _files.TryGetValue(fileName, out string[]? lines) ? lines : [];
    public void WriteLines(string fileName, IReadOnlyList<string> lines) => _files[fileName] = lines.ToArray();
}

sealed class RecordingDialogs : ILoginGateConfigurationDialogPresenter
{
    public int GeneralCalls { get; private set; }
    public int FilterCalls { get; private set; }
    public DialogResult ShowGeneralConfiguration(TConfigMgr configuration, IWin32Window owner)
    {
        _ = configuration;
        _ = owner;
        GeneralCalls++;
        return DialogResult.OK;
    }

    public DialogResult ShowIpFilterConfiguration(LoginGateConfigurationHostAdapter host, IWin32Window owner)
    {
        _ = host;
        _ = owner;
        FilterCalls++;
        return DialogResult.Yes;
    }
}
