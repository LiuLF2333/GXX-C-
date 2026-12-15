using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool value, string detail)
{
    if (!value) throw new InvalidOperationException(detail);
}

var form = new object();
var host = new RecordingHost
{
    ApplicationExeName = "C:\\Game\\MakeGameLogin.exe",
    ResourcesDirectoryName = "CustomRes",
    BuildTime = new DateTime(2024, 2, 3, 4, 5, 6),
    ExeVersion = "1.2.3.4",
    SoftVersion = "9.8",
    AppDirectory = "C:\\Game\\",
    InitialStatusPanels = 1
};
host.ExistingDirectories.Add("C:\\Game\\补丁文件夹\\Config");
host.Streams[2] = new MemoryToken("existing-2");

var coverage = TFrmMainFormCreate.Execute(form, host);

Check(coverage == FormCreateCoverage.StaticSequenceCompleteProtectedTailNotExecuted, "coverage marker");
Check(ReferenceEquals(host.MainForm, form), "main-form global identity");
Check(host.Caption == "登录器生成器", "caption");
Check(host.NewLoginGateKeyEnabled == false, "new gate key disabled");
Check(host.StatusTexts.SequenceEqual(new[] { "BuildTime：2024/02/03 04:05:06", "ver：1.2.3.4" }), "status panel content");
Check(host.StatusSimplePanel == false && host.StatusVisible, "multi-panel status bar");
Check(host.VersionLabelCaption == "软件版本: 9.8" && host.VersionLabelVisible, "version label");
Check(host.SelfFields[TFrmMainFormCreate.DragFromShellFieldOffset] is DragToken, "drag object field");
Check(ReferenceEquals(host.DragRegisteredForm, form), "drag event registered on main form");
Check(host.StringLists.Length == 11 && host.StringLists.All(list => list is not null), "eleven global string lists allocated");
Check(ReferenceEquals(host.ClientGJUseItemsList, host.StringLists[8]), "shared GJ item list identity");
Check(ReferenceEquals(host.ClientBossList, host.StringLists[9]), "shared boss list identity");
Check(host.MainPageIndex == 0 && host.ConfigPageIndex == 0 && host.ConfigPageUpdateCount == 1, "page setup");
Check(host.ApplicationDirectory == "C:\\Game\\" && host.GamePlanText == "C:\\Game\\NewopUI.Pak", "application and patch defaults");

var expectedDirectories = new[]
{
    "C:\\Game\\补丁文件夹\\Config",
    "C:\\Game\\补丁文件夹\\Data",
    "C:\\Game\\补丁文件夹\\Map",
    "C:\\Game\\补丁文件夹\\Wav",
    "C:\\Game\\补丁文件夹\\CustomRes",
    "CustomRes\\Data",
    "CustomRes\\Map",
    "CustomRes\\Wav",
    "CustomRes\\Graphics",
    "C:\\Game\\补丁文件夹\\Plugin"
};
Check(host.DirectoryChecks.SequenceEqual(expectedDirectories), "directory existence checks preserve source sequence and relative paths");
Check(host.CreatedDirectories.SequenceEqual(expectedDirectories.Skip(1)), "existing directory is left alone; missing directories created in order");

Check(host.ControlEnabled.SequenceEqual(new[]
{
    "LabelBackgroundImage", "EditBackgroundImage", "EditBackgroundImage",
    "LabelBackgroundImage", "edtGamePlan", "chkGamePlan"
}), "control enabled writes preserve duplicate assignments and order");
Check(host.StartTimerEnabled, "start timer enabled");
Check(host.SelfFields[TFrmMainFormCreate.LoginSkinStreamFieldOffset] is MemoryToken, "login skin stream field");
Check(host.Streams.Length == 6 && host.Streams.All(stream => stream is not null), "six global UI streams allocated");
Check(ReferenceEquals(host.Streams[2], host.ExistingStream2), "existing UI stream is preserved");
Check(host.UpdateStream is MemoryToken, "update stream allocated");
Check(host.ConfigLoads.SequenceEqual(new[] { "upgrade", "server-list" }), "INI loaders invoked in recovered order");
Check(host.Lbl3Events.SequenceEqual(new[] { "enter", "leave" }), "hover handlers attached in recovered order");

var expectedLeadingCalls = new[]
{
    "main-global", "caption", "new-gate-enabled:false", "exe-build-time", "version:C:\\Game\\MakeGameLogin.exe",
    "status-count:1", "status-add", "status-count:2", "status-text:0:BuildTime：2024/02/03 04:05:06",
    "status-text:1:ver：1.2.3.4", "status-simple:false", "status-visible:true", "soft-version", "version-label-caption", "version-label-visible:true",
    "drag-create", "self-field:1444", "drag-register"
};
Check(host.Calls.Take(expectedLeadingCalls.Length).SequenceEqual(expectedLeadingCalls), "recovered initialization prefix: " + string.Join(" | ", host.Calls.Take(expectedLeadingCalls.Length)));
Check(host.Calls.IndexOf("load-upgrade") < host.Calls.IndexOf("load-server-list"), "config loader ordering");
Check(host.Calls.IndexOf("load-server-list") < host.Calls.IndexOf("attach-lbl3-enter") &&
      host.Calls.IndexOf("attach-lbl3-enter") < host.Calls.IndexOf("attach-lbl3-leave"), "handlers follow static setup and INI loads");
Check(!host.Calls.Any(call => call.Contains("html", StringComparison.OrdinalIgnoreCase) || call.Contains("marquee", StringComparison.OrdinalIgnoreCase)),
    "unrecovered VM-protected tail is not guessed or invoked");

Console.WriteLine("TFrmMain.FormCreate recovered initialization checks passed.");

sealed class DragToken;
sealed record MemoryToken(string Name);

sealed class RecordingHost : ITFrmMainFormCreateHost
{
    public string ApplicationExeName { get; init; } = string.Empty;
    public string ResourcesDirectoryName { get; init; } = string.Empty;
    public DateTime BuildTime { get; init; }
    public string ExeVersion { get; init; } = string.Empty;
    public string SoftVersion { get; init; } = string.Empty;
    public string AppDirectory { get; init; } = string.Empty;
    public int InitialStatusPanels { get; init; }
    public object? MainForm { get; private set; }
    public string Caption { get; private set; } = string.Empty;
    public bool? NewLoginGateKeyEnabled { get; private set; }
    public List<string> StatusTexts { get; } = new();
    public bool? StatusSimplePanel { get; private set; }
    public bool StatusVisible { get; private set; }
    public string VersionLabelCaption { get; private set; } = string.Empty;
    public bool VersionLabelVisible { get; private set; }
    public object?[] StringLists { get; } = new object?[11];
    public object? ClientGJUseItemsList { get; private set; }
    public object? ClientBossList { get; private set; }
    public int MainPageIndex { get; private set; } = -1;
    public int ConfigPageIndex { get; private set; } = -1;
    public int ConfigPageUpdateCount { get; private set; }
    public string? ApplicationDirectory { get; private set; }
    public string? GamePlanText { get; private set; }
    public HashSet<string> ExistingDirectories { get; } = new(StringComparer.Ordinal);
    public List<string> DirectoryChecks { get; } = new();
    public List<string> CreatedDirectories { get; } = new();
    public List<string> ControlEnabled { get; } = new();
    public bool StartTimerEnabled { get; private set; }
    public Dictionary<int, object> SelfFields { get; } = new();
    public MemoryToken?[] Streams { get; } = new MemoryToken?[6];
    public MemoryToken ExistingStream2 => (MemoryToken)Streams[2]!;
    public object? UpdateStream { get; private set; }
    public List<string> ConfigLoads { get; } = new();
    public List<string> Lbl3Events { get; } = new();
    public object? DragRegisteredForm { get; private set; }
    public List<string> Calls { get; } = new();
    public List<string> CallsBacking { get; } = new();
    private int _statusPanelCount;
    private int _stringListId;
    private int _streamId;

    public RecordingHost() { }

    public DateTime GetExeBuildTime() { Calls.Add("exe-build-time"); return BuildTime; }
    public string GetFileVersionString(string fileName) { Calls.Add("version:" + fileName); return ExeVersion; }
    public string GetSoftVersion(object form) { Calls.Add("soft-version"); return SoftVersion; }
    public string ExtractFilePath(string fileName) { Calls.Add("extract-dir:" + fileName); return AppDirectory; }
    public void SetMainFormGlobal(object form) { Calls.Add("main-global"); MainForm = form; }
    public void SetFormCaption(object form, string caption) { Calls.Add("caption"); Caption = caption; }
    public void SetNewLoginGateKeyEnabled(object form, bool enabled) { Calls.Add("new-gate-enabled:" + enabled.ToString().ToLowerInvariant()); NewLoginGateKeyEnabled = enabled; }
    public int StatusPanelCount(object form)
    {
        if (_statusPanelCount == 0) _statusPanelCount = InitialStatusPanels;
        Calls.Add("status-count:" + _statusPanelCount);
        return _statusPanelCount;
    }
    public void AddStatusPanel(object form) { Calls.Add("status-add"); _statusPanelCount++; StatusTexts.Add(string.Empty); }
    public void SetStatusPanelText(object form, int index, string text)
    {
        Calls.Add($"status-text:{index}:{text}");
        while (StatusTexts.Count <= index) StatusTexts.Add(string.Empty);
        StatusTexts[index] = text;
    }
    public void SetStatusSimplePanel(object form, bool simplePanel) { Calls.Add("status-simple:" + simplePanel.ToString().ToLowerInvariant()); StatusSimplePanel = simplePanel; }
    public void SetStatusVisible(object form, bool visible) { Calls.Add("status-visible:" + visible.ToString().ToLowerInvariant()); StatusVisible = visible; }
    public void SetVersionLabelCaption(object form, string caption) { Calls.Add("version-label-caption"); VersionLabelCaption = caption; }
    public void SetVersionLabelVisible(object form, bool visible) { Calls.Add("version-label-visible:" + visible.ToString().ToLowerInvariant()); VersionLabelVisible = visible; }
    public object CreateDragFromShell(object form) { Calls.Add("drag-create"); return new DragToken(); }
    public void SetSelfFieldObject(object form, int fieldOffset, object value) { Calls.Add("self-field:" + fieldOffset); SelfFields[fieldOffset] = value; }
    public void RegisterDragFromShell(object dragObject, object form) { Calls.Add("drag-register"); DragRegisteredForm = form; }
    public object CreateStringList() { Calls.Add("string-list-create"); return new ListToken(++_stringListId); }
    public void SetGlobalStringList(int index, object list) { Calls.Add("string-list-set:" + index); StringLists[index] = list; }
    public object? GetGlobalStringList(int index) => StringLists[index];
    public void SetClientSettingGJUseItemsList(object list) { Calls.Add("client-gj-list"); ClientGJUseItemsList = list; }
    public void SetClientSettingBossList(object list) { Calls.Add("client-boss-list"); ClientBossList = list; }
    public void SetMainPageIndex(object form, int index) { Calls.Add("main-page:" + index); MainPageIndex = index; }
    public void SetConfigPageIndex(object form, int index) { Calls.Add("config-page:" + index); ConfigPageIndex = index; }
    public void UpdateConfigPage(object form) { Calls.Add("update-config-page"); ConfigPageUpdateCount++; }
    public void SetApplicationDirectory(string directory) { Calls.Add("set-app-dir"); ApplicationDirectory = directory; }
    public void SetGamePlanText(object form, string path) { Calls.Add("game-plan"); GamePlanText = path; }
    public bool DirectoryExists(string path) { Calls.Add("dir-exists:" + path); DirectoryChecks.Add(path); return ExistingDirectories.Contains(path); }
    public void ForceDirectories(string path) { Calls.Add("force-dirs:" + path); CreatedDirectories.Add(path); }
    public void SetControlEnabled(object form, string controlName, bool enabled) { Calls.Add("control:" + controlName + ":" + enabled.ToString().ToLowerInvariant()); ControlEnabled.Add(controlName); }
    public void SetStartTimerEnabled(object form, bool enabled) { Calls.Add("timer:" + enabled.ToString().ToLowerInvariant()); StartTimerEnabled = enabled; }
    public object CreateMemoryStream() { Calls.Add("memory-stream-create"); return new MemoryToken("created-" + ++_streamId); }
    public object? GetGlobalStream(int index) { Calls.Add("global-stream-get:" + index); return Streams[index]; }
    public void SetGlobalStream(int index, object stream) { Calls.Add("global-stream-set:" + index); Streams[index] = (MemoryToken)stream; }
    public void SetGlobalUpdateStream(object stream) { Calls.Add("update-stream-set"); UpdateStream = stream; }
    public void LoadUpgradeConfigFromIni() { Calls.Add("load-upgrade"); ConfigLoads.Add("upgrade"); }
    public void LoadServerListConfigFromIni() { Calls.Add("load-server-list"); ConfigLoads.Add("server-list"); }
    public void AttachLbl3MouseEnter(object form) { Calls.Add("attach-lbl3-enter"); Lbl3Events.Add("enter"); }
    public void AttachLbl3MouseLeave(object form) { Calls.Add("attach-lbl3-leave"); Lbl3Events.Add("leave"); }

    private sealed record ListToken(int Id);
}
