using System.Collections.Concurrent;
using System.Drawing;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

ApplicationConfiguration.Initialize();
VerifyManifest();
VerifyDelphiContracts();
VerifyMessageFilter();
VerifyReadFileIp();
VerifyProcessBlacklist();
VerifySafeFilter();
VerifyDownloadThreads();
Console.WriteLine("Wave13 manifest task 082 checks passed.");

static void VerifyManifest()
{
    using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
    var task = json.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(entry => entry.GetProperty("id").GetString() == "082");
    var expected = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [@"RunGate-NewIOCP2\uFrmMessageFilter.pas"] = @"CSharpPort\staged\RunGate-NewIOCP2\uFrmMessageFilter.cs",
        [@"RunGate-NewIOCP2\uFrmProcessBlacklist.pas"] = @"CSharpPort\staged\RunGate-NewIOCP2\uFrmProcessBlacklist.cs",
        [@"RunGate-NewIOCP2\uFrmReadFileIP.pas"] = @"CSharpPort\staged\RunGate-NewIOCP2\uFrmReadFileIP.cs",
        [@"RunGate-NewIOCP2\uFrmSafeFilter.pas"] = @"CSharpPort\staged\RunGate-NewIOCP2\uFrmSafeFilter.cs",
        [@"RunGate-NewIOCP2\uIPDownThread.pas"] = @"CSharpPort\staged\RunGate-NewIOCP2\uIPDownThread.cs"
    };
    var files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 082 contains exactly its five source files");
    foreach (var file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(candidate => candidate.GetString()!).ToArray();
        Check(expected.TryGetValue(source, out string? candidate) && candidates.Length == 1 && candidates[0] == candidate,
            $"task 082 source/candidate assignment is exact for {source}");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(source))),
            $"assigned Delphi source was copied for {source}");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(candidate!))),
            $"assigned staged candidate was copied for {source}");
    }
}

static void VerifyDelphiContracts()
{
    string messagePas = Read("uFrmMessageFilter.pas");
    string messageDfm = Read("uFrmMessageFilter.dfm");
    Check(messagePas.Contains("g_WordFilterList.SaveToFile(g_sWordFilterFileName)", StringComparison.Ordinal) &&
          messagePas.IndexOf("SaveToFile(g_sWordFilterFileName)", StringComparison.Ordinal) <
          messagePas.IndexOf("IniFile.WriteBool(GateClass, 'FilterSayMsg'", StringComparison.Ordinal),
        "message filter saves its word list before settings");
    Check(messagePas.Contains("Integer(g_FilterSayMsgMode)", StringComparison.Ordinal) &&
          messagePas.Contains("'WarnSayMsg'", StringComparison.Ordinal) &&
          messagePas.Contains("'FilterSayTriggerScript'", StringComparison.Ordinal),
        "message filter persists the four Delphi settings");
    Check(messageDfm.Contains("ClientHeight = 249", StringComparison.Ordinal) && messageDfm.Contains("ClientWidth = 427", StringComparison.Ordinal),
        "message-filter DFM size is retained");

    string processPas = Read("uFrmProcessBlacklist.pas");
    string processDfm = Read("uFrmProcessBlacklist.dfm");
    Check(processPas.Contains("Pos(UpperCase(edtSearchText.Text), UpperCase(Item.SubItems[0]))", StringComparison.Ordinal) &&
          processPas.Contains("Pos(UpperCase(edtSearchText.Text), UpperCase(Item.SubItems[1]))", StringComparison.Ordinal),
        "process search matches case-insensitive substrings in either field");
    Check(processPas.Contains("SaveProcessBlacklist;", StringComparison.Ordinal) && processPas.Contains("RebuildProcessBlacklist;", StringComparison.Ordinal) &&
          processDfm.Contains("ItemIndex = 0", StringComparison.Ordinal), "process list persists and rebuilds after mutations; search defaults to process");

    string readIpPas = Read("uFrmReadFileIP.pas");
    foreach (string key in new[] { "FYReadDenyIPFile", "FYReadDenyIPTime", "FYDownDenyIPUrl", "FYDownDenyIPTime",
                 "FYReadPassIPFile", "FYReadPassIPTime", "FYDownPassIPUrl", "FYDownPassIPTime",
                 "FYReadDenyMACFile", "FYReadDenyMACTime", "FYDownDenyMACUrl", "FYDownDenyMACTime", "OnlyWhiteListLink" })
        Check(readIpPas.Contains($"'{key}'", StringComparison.Ordinal), $"read-file-IP setting {key} is source-backed");

    string safePas = Read("uFrmSafeFilter.pas");
    Check(safePas.Contains("IniFile.WriteInteger(GateClass, 'AttackTick'", StringComparison.Ordinal) &&
          safePas.Contains("IniFile.WriteBool(GateClass, 'OpenCheckClient'", StringComparison.Ordinal) &&
          safePas.Contains("SaveBlockIPList", StringComparison.Ordinal) && safePas.Contains("SaveBlockMacList", StringComparison.Ordinal),
        "safe-filter source includes persisted attack/client and blocked-list actions");

    string threadPas = Read("uIPDownThread.pas");
    Check(threadPas.Contains("FEvent.WaitFor(INFINITE)", StringComparison.Ordinal) &&
          threadPas.Contains("Http.TimeOut := 3000", StringComparison.Ordinal) &&
          threadPas.Contains("RequestStatus <> rsStreamFinished", StringComparison.Ordinal) &&
          threadPas.Contains("FBindAddressList.Clear", StringComparison.Ordinal) &&
          threadPas.Contains("FBindMACList.IndexOf(MAC) < 0", StringComparison.Ordinal),
        "download thread event, timeout, status, replacement, and duplicate rules remain anchored to Delphi");
}

static void VerifyMessageFilter()
{
    for (int tag = 0; tag < 5; tag++)
        Check(MessageFilterRules.TryGetMode(tag, out FilterSayMessageMode mode) && (int)mode == tag, $"message-filter mode tag {tag}");
    Check(!MessageFilterRules.TryGetMode(-1, out _) && !MessageFilterRules.TryGetMode(5, out _), "invalid message-filter tags rejected");
    Check(MessageFilterRules.SelectionAfterDelete(2, 2) == 1 && MessageFilterRules.SelectionAfterDelete(1, 3) == 1,
        "message-filter deletion selection matches Delphi");
    Check(!MessageFilterRules.IsValidWord("") && MessageFilterRules.IsValidWord(" "), "message-filter rejects empty words while preserving whitespace");

    var host = new MessageHost(["alpha", "beta"]);
    using var form = new TFrmMessageFilter(host);
    Check(form.ClientSize == new Size(427, 249), "message-filter form size");
    var modes = GetField<RadioButton[]>(form, "_modes");
    Check(modes.Select(mode => mode.Top).SequenceEqual(new[] { 37, 57, 78, 98, 118 }) &&
          modes.All(mode => mode.Left == 16 && mode.Width == 145 && mode.Height == 17),
        "message-filter radio bounds match the Delphi DFM");
    var words = Find<ListBox>(form, "lstFilterText");
    Check(words.Items.Cast<string>().SequenceEqual(["alpha", "beta"]), "message-filter initial snapshot order");
    words.SelectedIndex = 1;
    Invoke(form, "DeleteSelectedWord", null!, EventArgs.Empty);
    Check(words.Items.Cast<string>().SequenceEqual(["alpha"]) && words.SelectedIndex == 0, "message-filter selected deletion");
    Invoke(form, "SaveAndClose", null!, EventArgs.Empty);
    Check(host.Events.SequenceEqual(["words", "settings"]) && host.Words.SequenceEqual(["alpha"]), "message-filter save ordering and contents");
}

static void VerifyReadFileIp()
{
    var host = new ReadIpHost();
    using var form = new ReadFileIpForm(host);
    Check(form.Location == new Point(12, 34), "read-file-IP form source positioning");
    form.SaveSettings();
    Check(host.Settings.ReadDenyIpFile == "deny.txt" && host.Settings.DownloadDenyIpTime == 60,
        "read-file-IP values load and Delphi-trimmed values save");
    Check(host.Writes.Count == 13 && host.Writes[0] == ("S", "GameGate", "FYReadDenyIPFile", "deny.txt") &&
          host.Writes[^1] == ("B", "GameGate", "OnlyWhiteListLink", "False"), "read-file-IP writes all INI fields in source order");

    GetField<TextBox>(form, "_readDenyIpFile").Text = "\u00A0deny\u00A0";
    GetField<TextBox>(form, "_downloadDenyIpUrl").Text = "\u00A0https://deny.example\u00A0";
    form.SaveSettings();
    Check(host.Settings.ReadDenyIpFile == "\u00A0deny\u00A0" &&
          host.Settings.DownloadDenyIpUrl == "\u00A0https://deny.example\u00A0",
        "read-file-IP preserves NBSP like Delphi SysUtils.Trim");
}

static void VerifyProcessBlacklist()
{
    var entries = new[] { new ProcessBlacklistEntry("Alpha.EXE", "0123456789abcdef0123456789ABCDEF"),
        new ProcessBlacklistEntry("Beta.exe", "fedcba9876543210fedcba9876543210") };
    Check(ProcessBlacklistRules.FindMatch(entries, 0, "alpha") == 0 && ProcessBlacklistRules.FindMatch(entries, 1, "FEDC") == 1,
        "process and MD5 search are case-insensitive substring matches");
    Check(ProcessBlacklistRules.GetNextSearchStart(1, 2) == 0 && ProcessBlacklistRules.FindMatch(entries, 0, "", 0) == 0,
        "process search start wraps after last and empty query matches first");
    Check(ProcessBlacklistRules.ValidateAdd("p.exe", " 0123456789abcdef0123456789ABCDEF ", 0, 80) is null &&
          ProcessBlacklistRules.ValidateAdd("", new string('a', 32), 0, 80) == "进程名不能为空" &&
          ProcessBlacklistRules.ValidateAdd("p", new string('g', 32), 0, 80) == "进程MD5包含非法的字符串",
        "process add validation matches source dialog checks");
    using var form = new TFrmProcessBlacklist(new ProcessHost(entries));
    Check(form.ClientSize == new Size(622, 441), "process-blacklist form size");
}

static void VerifySafeFilter()
{
    var services = new SafeServices();
    using var form = new SafeFilterForm(services);
    Check(!(bool)typeof(SafeFilterForm).GetMethod("IsDelphiIpv4Address", BindingFlags.Static | BindingFlags.NonPublic)!
              .Invoke(null, ["127.1"])! &&
          (bool)typeof(SafeFilterForm).GetMethod("IsDelphiIpv4Address", BindingFlags.Static | BindingFlags.NonPublic)!
              .Invoke(null, ["127.0.0.1"])! &&
          (bool)typeof(SafeFilterForm).GetMethod("IsDelphiIpv4Address", BindingFlags.Static | BindingFlags.NonPublic)!
              .Invoke(null, ["$7F.0.0.1"])!,
        "safe-filter manual IP validation follows Delphi four-octet TryStrToInt rules");
    Check(!IpRange.TryCreate("255.255.255.255", "255.255.255.255", out _) &&
          !IpRange.TryCreate("192.0.2.1", "255.255.255.255", out _),
        "safe-filter IP range rejects the Delphi INADDR_NONE broadcast sentinel");

    Invoke(form, "LoadSnapshot");
    var sayControl = GetField<CheckBox>(form, "_sayControl");
    sayControl.Checked = true;
    Check(services.SayControlWrites.SequenceEqual([true]),
        "safe-filter say-control checkbox updates the live host before OK");

    var blockedIps = GetField<ListBox>(form, "_blockedIps");
    var temporaryIps = GetField<ListBox>(form, "_temporaryIps");
    services.BlockedIps.Add("192.0.2.1");
    blockedIps.Items.Add("192.0.2.1");
    blockedIps.SelectedIndex = 0;
    Invoke(form, "MoveSelectedIp", blockedIps, true);
    Check(services.BlockedIps.Count == 0 && services.TemporaryIps.SequenceEqual(["192.0.2.1"]) &&
          blockedIps.Items.Count == 0 && temporaryIps.Items.Count == 1 && services.BlockedIpSaveCount == 1,
        "safe-filter selected permanent-IP move updates both lists and saves blocked file");
    Invoke(form, "SaveSettings");
    Check(services.SaveStateCount == 1, "safe-filter OK persists settings through host boundary");
    var failureMode = GetField<ComboBox>(form, "_clientFailureMode");
    failureMode.SelectedIndex = -1;
    Invoke(form, "SaveSettings");
    Check(services.State.ClientCheckFailureMethod == byte.MaxValue,
        "safe-filter failure method narrows the Delphi enum ordinal through a byte");
}

static void VerifyDownloadThreads()
{
    var http = new HttpFactory();
    var host = new DownloadHost();
    var ips = new IpList();
    http.Text.Enqueue(new(DownloadRequestStatus.StreamFinished, " 192.0.2.1\r\ninvalid\n\n198.51.100.7\r\n"));
    using (var thread = new TIPDownThread(ips, "remote IP", http, host))
    {
        thread.DownUrl = "https://example.invalid/ip";
        thread.TriggerEvent();
        Check(WaitFor(() => ips.Snapshot().Length == 2), "IP download replaces list with parsed valid entries");
        Check(ips.Snapshot().SequenceEqual(["192.0.2.1", "198.51.100.7"]) && host.Logs.Contains("remote IP成功"),
            "IP download trims, validates, and logs in source order");
    }
    var macs = new MacList();
    http.Text.Enqueue(new(DownloadRequestStatus.StreamFinished, "AA-BB-CC\r\nAA-BB-CC\n 11-22-33 \n"));
    using (var thread = new TMACDownThread(macs, "remote MAC", http, host))
    {
        thread.DownUrl = "https://example.invalid/mac";
        thread.TriggerEvent();
        Check(WaitFor(() => macs.Snapshot().Length == 2) && macs.Snapshot().SequenceEqual(["AA-BB-CC", "11-22-33"]),
            "MAC download trims and removes duplicates");
    }
}

static bool WaitFor(Func<bool> condition)
{
    DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(3);
    while (DateTime.UtcNow < deadline)
    {
        if (condition()) return true;
        Thread.Sleep(10);
    }
    return condition();
}

static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));
static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}
static T Find<T>(Control form, string name) where T : Control =>
    form.Controls.Cast<Control>().SelectMany(Flatten).OfType<T>().Single(control => control.Name == name);
static T GetField<T>(object target, string name) where T : class =>
    (T)(target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target)
        ?? throw new InvalidOperationException($"Missing field {name}"));
static IEnumerable<Control> Flatten(Control control)
{
    yield return control;
    foreach (Control child in control.Controls)
        foreach (Control descendant in Flatten(child)) yield return descendant;
}
static void Invoke(object target, string method, params object[] args) =>
    target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(target, args);

sealed class MessageHost(IEnumerable<string> words) : IMessageFilterHost
{
    public List<string> Words { get; } = words.ToList();
    public List<string> Events { get; } = [];
    public bool FilterSayMessageEnabled { get; set; } = true;
    public FilterSayMessageMode FilterSayMessageMode { get; set; } = FilterSayMessageMode.DiscardMessage;
    public string WarningMessage { get; set; } = "warning";
    public bool FilterSayTriggerScript { get; set; }
    public IReadOnlyList<string> GetWordFilterSnapshot() => Words.ToArray();
    public void ReplaceAndSaveWordFilterList(IReadOnlyList<string> words) { Events.Add("words"); Words.Clear(); Words.AddRange(words); }
    public void SaveSettings() => Events.Add("settings");
}

sealed class ReadIpHost : IReadFileIpHost
{
    public Point MainFormLocation => new(12, 14);
    public ReadFileIpSettings Settings { get; private set; } = new("  deny.txt ", 73, " deny-url ", 60,
        "pass.txt", 80, "pass-url", 42, "mac.txt", 100, "mac-url", 15, false);
    public List<(string Kind, string Section, string Key, string Value)> Writes { get; } = [];
    public ReadFileIpSettings GetSettings() => Settings;
    public void SetSettings(ReadFileIpSettings settings) => Settings = settings;
    public void WriteIniString(string section, string key, string value) => Writes.Add(("S", section, key, value));
    public void WriteIniInteger(string section, string key, int value) => Writes.Add(("I", section, key, value.ToString()));
    public void WriteIniBoolean(string section, string key, bool value) => Writes.Add(("B", section, key, value.ToString()));
}

sealed class ProcessHost(IReadOnlyList<ProcessBlacklistEntry> entries) : IProcessBlacklistHost
{
    public int MaxCount => 80;
    public IReadOnlyList<ProcessBlacklistEntry> Snapshot() => entries;
    public bool TryAddProcess(string processName, string md5, out ProcessBlacklistEntry? added) { added = null; return false; }
    public bool DeleteProcess(ProcessBlacklistEntry entry) => false;
    public void SaveProcessBlacklist() { }
    public void RebuildProcessBlacklist() { }
}

sealed class SafeServices : ISafeFilterServices
{
    public SafeFilterState State { get; } = new();
    public List<bool> SayControlWrites { get; } = [];
    public List<string> TemporaryIps { get; } = [];
    public List<string> BlockedIps { get; } = [];
    public int BlockedIpSaveCount { get; private set; }
    public int SaveStateCount { get; private set; }
    public void SetSayMessageControl(bool enabled) => SayControlWrites.Add(enabled);
    public SafeFilterState LoadState() => State;
    public void SaveState(SafeFilterState state) { SaveStateCount++; State.ClientCheckFailureMethod = state.ClientCheckFailureMethod; }
    public IReadOnlyList<IOnlineClient> GetOnlineClients() => [];
    public IReadOnlyList<string> GetTemporaryIps() => TemporaryIps.ToArray();
    public IReadOnlyList<string> GetBlockedIps() => BlockedIps.ToArray();
    public IReadOnlyList<string> GetTemporaryMacs() => [];
    public IReadOnlyList<string> GetBlockedMacs() => [];
    public void AddTemporaryIp(string address) => TemporaryIps.Add(address);
    public void RemoveTemporaryIp(string address) => TemporaryIps.Remove(address);
    public void ClearTemporaryIps() => TemporaryIps.Clear();
    public void AddBlockedIp(string address) => BlockedIps.Add(address);
    public void RemoveBlockedIp(string address) => BlockedIps.Remove(address);
    public void ClearBlockedIps() => BlockedIps.Clear();
    public void SaveBlockedIps() => BlockedIpSaveCount++;
    public void AddTemporaryMac(string address) { }
    public void RemoveTemporaryMac(string address) { }
    public void ClearTemporaryMacs() { }
    public void AddBlockedMac(string address) { }
    public void RemoveBlockedMac(string address) { }
    public void ClearBlockedMacs() { }
    public void SaveBlockedMacs() { }
    public void AddIpRange(IpRange range) { }
    public void RemoveIpRange(IpRange range) { }
    public void SaveIpRanges() { }
}

sealed class HttpFactory : IRemoteDownloadClientFactory
{
    public ConcurrentQueue<DownloadTextResult> Text { get; } = new();
    public IRemoteDownloadClient Create() => new Client(Text);
    private sealed class Client(ConcurrentQueue<DownloadTextResult> text) : IRemoteDownloadClient
    {
        public uint TimeoutMilliseconds { get; set; }
        public DownloadTextResult GetText(string url, Func<bool> isCancellationRequested) =>
            text.TryDequeue(out DownloadTextResult? result) ? result : new(DownloadRequestStatus.ReadyToConnect, "");
        public DownloadBytesResult GetBytes(string url, Func<bool> isCancellationRequested) => new(DownloadRequestStatus.ReadyToConnect, []);
        public void Dispose() { }
    }
}

sealed class DownloadHost : IRemoteUpdateHost
{
    public ConcurrentQueue<string> LogQueue { get; } = new();
    public IEnumerable<string> Logs => LogQueue.ToArray();
    public string ExecutableDirectory => Path.GetTempPath();
    public string RunGatePluginDllName => "plugin.dll";
    public void AddMainLogMessage(string message, int level) => LogQueue.Enqueue(message);
    public bool IsIpAddress(string value) => IPAddress.TryParse(value, out _);
    public void Synchronize(Action callback) => callback();
}

sealed class IpList : IRemoteAddressList
{
    private readonly object sync = new();
    private readonly List<string> values = [];
    public void Lock() => Monitor.Enter(sync);
    public void Unlock() => Monitor.Exit(sync);
    public void Clear() => values.Clear();
    public void Add(string ipAddress) => values.Add(ipAddress);
    public string[] Snapshot() { lock (sync) return values.ToArray(); }
}

sealed class MacList : IRemoteMacList
{
    private readonly object sync = new();
    private readonly List<string> values = [];
    public void Lock() => Monitor.Enter(sync);
    public void Unlock() => Monitor.Exit(sync);
    public void Clear() => values.Clear();
    public int IndexOf(string value) => values.IndexOf(value);
    public void Add(string value) => values.Add(value);
    public string[] Snapshot() { lock (sync) return values.ToArray(); }
}
