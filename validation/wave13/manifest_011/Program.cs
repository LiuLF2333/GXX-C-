using System.Text.Json;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.Common;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.MirJsy;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

ValidateManifestAndSourceEvidence();
ValidateStructureController();
ValidateImageButtonCaption();
ValidateConfigDialogManager();
ValidateJsyConfigCore();
Console.WriteLine("Wave13 manifest_011 source-backed candidate checks passed (MirConfigDlg remains source-only).");

static void ValidateManifestAndSourceEvidence()
{
    string output = AppContext.BaseDirectory;
    using JsonDocument assignmentDocument = JsonDocument.Parse(File.ReadAllText(Path.Combine(output, "audit-assignments.json")));
    JsonElement assignment = assignmentDocument.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(task => task.GetProperty("id").GetString() == "011");
    var expected = new Dictionary<string, string?>(StringComparer.Ordinal)
    {
        ["Client-HGE\\DxComponent\\Structure.pas"] = "CSharpPort\\staged\\Client-HGE\\DxComponent\\Structure.cs",
        ["Client-HGE\\DxImageButtonEx.pas"] = "CSharpPort\\staged\\Client-HGE\\DxImageButtonEx.cs",
        ["Client-HGE\\GameConfig\\GameConfigDlgs.pas"] = "CSharpPort\\staged\\Client-HGE\\GameConfigDlgs.cs",
        ["Client-HGE\\GameConfig\\Mir\\MirConfigDlg.pas"] = null,
        ["Client-HGE\\GameConfig\\MirJSY\\JSYConfigDlg.pas"] = "CSharpPort\\staged\\Client-HGE\\GameConfig\\MirJSY\\JSYConfigDlg.cs"
    };
    JsonElement[] files = assignment.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == 5, "audit task 011 contains exactly five source files");
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        Check(expected.TryGetValue(source, out string? candidate), $"manifest has expected source {source}");
        string sourceFile = Path.GetFileName(source);
        Check(File.Exists(Path.Combine(output, sourceFile)), $"Pascal source is present for {source}");
        string[] mappings = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(candidatePath => candidatePath.GetString()!).ToArray();
        if (candidate is null)
        {
            Check(mappings.Length == 0 && sourceFile == "MirConfigDlg.pas",
                "MirConfigDlg is the explicit no-candidate scope gap");
            continue;
        }

        Check(mappings.SequenceEqual([candidate]), $"staged candidate mapping is exact for {source}");
        Check(File.Exists(Path.Combine(output, Path.GetFileName(candidate))), $"staged candidate is present for {source}");
    }

    string structureSource = Read("Structure.pas");
    string structurePort = Read("Structure.cs");
    Check(structureSource.Contains("MagneticWndProc(Self.Handle, Msg_.Msg, Msg_, Handled)", StringComparison.Ordinal) &&
          structurePort.Contains("InvokeMagneticWindowProc(_host.DialogHandle, message, out bool handled)", StringComparison.Ordinal),
        "Structure routes moving and sizing messages through the magnetic callback");
    Check(structureSource.Contains("Background.Width := FrmMain.ClientWidth", StringComparison.Ordinal) &&
          structurePort.Contains("_host.SetSize(background, _host.MainClientWidth, _host.MainClientHeight)", StringComparison.Ordinal),
        "Structure sizes a newly added background to the main client area");

    string imageSource = Read("DxImageButtonEx.pas");
    string imagePort = Read("DxImageButtonEx.cs");
    Check(imageSource.Contains("if SameText(SName, 'NewopUI')", StringComparison.Ordinal) &&
          imagePort.Contains("Wave9_097_DxImageButtonMarkupComparisonPolicy.SameText(name, \"NewopUI\")", StringComparison.Ordinal),
        "DxImageButtonEx retains the Delphi case-insensitive image-markup branch");
    Check(imageSource.Contains("if PlayTime <= 0 then", StringComparison.Ordinal) &&
          imageSource.Contains("PlayTime := 100", StringComparison.Ordinal) &&
          imagePort.Contains("if (playTime <= 0)", StringComparison.Ordinal) &&
          imagePort.Contains("playTime = 100", StringComparison.Ordinal),
        "DxImageButtonEx retains the source default animation interval");

    string managerSource = Read("GameConfigDlgs.pas");
    string managerPort = Read("GameConfigDlgs.cs");
    Check(managerSource.Contains("TJSYConfigDlg.Create", StringComparison.Ordinal) &&
          managerPort.Contains("CreateJsyConfigDialog()", StringComparison.Ordinal),
        "GameConfigDlgs registers the JSY implementation first");
    Check(managerSource.Contains("cvMirNewUI205", StringComparison.Ordinal) &&
          managerPort.Contains("ClientGameVersion.CvMirNewUi205", StringComparison.Ordinal),
        "GameConfigDlgs preserves the final supported Mir client version");

    string jsySource = Read("JSYConfigDlg.pas");
    string jsyPort = Read("JSYConfigDlg.cs");
    Check(jsySource.Contains("FConfigCheckeds[ckShowHPLabel] := True", StringComparison.Ordinal) &&
          jsyPort.Contains("_configChecked[0] = true;   // ckShowHPLabel", StringComparison.Ordinal),
        "JSY starts with the source-backed HP-label default");
    Check(jsySource.Contains("FConfigCheckeds[ckShowNpcHPLabel] := True", StringComparison.Ordinal) &&
          jsySource.Contains("FConfigCheckeds[ckShowNpcHPLabel] := False", StringComparison.Ordinal) &&
          jsyPort.Contains("_configChecked[55] = false;", StringComparison.Ordinal),
        "JSY preserves the later false assignment for the NPC HP-label default");
    Check(jsySource.Contains("MyGetTickCount - g_dwAutoUseMagicTick > Cardinal(g_Config.nAutoUseMagicTime) * 1000", StringComparison.Ordinal) &&
          jsyPort.Contains("unchecked(now - LastAutoUseMagicTick) <= delay", StringComparison.Ordinal),
        "JSY's auto-magic timer uses the source's strict greater-than threshold");

    static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));
}

static void ValidateStructureController()
{
    var host = new StructureHost();
    var controller = new StructureDialogController(host);
    controller.OnCreate();
    Check(host.MagneticWindowAddCount == 1, "Structure registers its magnetic window when the callback is available");

    controller.OnAdd();
    StructureTreeNode root = host.LastRoot ?? throw new InvalidOperationException("Structure did not add a root");
    object background = root.Data!;
    Check(host.LastSize == (host.MainClientWidth, host.MainClientHeight) &&
          host.LastRootName == "background-generated-name" && host.TreeNodes[background] == root,
        "Structure creates a named, full-size background and binds its tree node");

    var child = new StructureTreeNode("child", new object());
    root.AddChild(child);
    host.Background = background;
    host.SelectedComponent = child.Data;
    controller.OnTreeClick(child);
    Check(ReferenceEquals(host.Background, background) && ReferenceEquals(host.SelectedComponent, child.Data),
        "selecting a child keeps the owning root background and selects that component");

    host.Events.Clear();
    controller.OnWindowMessage(new StructureWindowMessage(StructureWindowMessages.WmSysCommand, 0, 0));
    Check(host.Events.SequenceEqual(["inherited", "magnetic"]),
        "system-command messages run inherited processing before magnetic processing");
    host.Events.Clear();
    host.MagneticHandled = true;
    controller.OnWindowMessage(new StructureWindowMessage(StructureWindowMessages.WmMoving, 0, 0));
    Check(host.Events.SequenceEqual(["magnetic"]), "handled moving messages skip inherited processing");
    host.Events.Clear();
    host.MagneticHandled = false;
    controller.OnWindowMessage(new StructureWindowMessage(StructureWindowMessages.WmSizing, 0, 0));
    Check(host.Events.SequenceEqual(["magnetic", "inherited"]), "unhandled sizing messages reach inherited processing after callback");

    controller.OnDelete(root);
    Check(host.DeletedNodes.Contains(root) && host.DeletedSubMenus.Contains(background) &&
          host.Disposed.Contains(background) && host.Background is null && !host.DeleteEnabled,
        "deleting a root clears editor state, removes its menu/node and disposes its engine");
}

static void ValidateImageButtonCaption()
{
    var environment = new ButtonEnvironment();
    var font = new ButtonCaptionFont("test", 0xFFFFFF, 12, ButtonFontStyle.None, false);
    var caption = new DxImageButtonExCaption();
    caption.SetCaptionA("before<Img:4:0:1:2>{color|100}after", font, environment);
    Check(caption.Caption == "beforecolorafter", "caption text excludes markup and color control syntax");
    Check(caption.Lines.Count == 1 && caption.Lines[0].Tokens.Count == 4,
        "caption line contains text, image, custom-color text and trailing text tokens");
    Check(caption.Lines[0][0] is ButtonTextToken { Caption: "before" } &&
          caption.Lines[0][1] is ButtonImageToken { ImageIndex: 4, OffsetX: 1, OffsetY: 2 } &&
          caption.Lines[0][2] is ButtonTextToken { Caption: "color", FontColor: 100 },
        "caption parser keeps source token order, image coordinates and palette color");

    environment.EffectImages = null;
    var missingImageCaption = new DxImageButtonExCaption();
    missingImageCaption.SetCaptionA("x<Img:4:0>y", font, environment);
    Check(missingImageCaption.Caption == "xy" && missingImageCaption.Lines[0].Tokens.Count == 2,
        "valid image markup is consumed even when Delphi's effect collection is absent");
}

static void ValidateConfigDialogManager()
{
    var flags = Enumerable.Range(0, 96).Select(index => (index & 1) == 0).ToArray();
    var unsupportedFactory = new DialogFactory();
    using (var unsupported = new ConfigDialogManager(new ManagerHost(unsupportedFactory, ClientGameVersion.Other, flags)))
    {
        unsupported.LoadPlugIn();
        Check(unsupported.Dialogs.Count == 1 && unsupported.Dialogs[0].DialogType == ConfigDialogType.Jsy,
            "unsupported client versions register JSY only");
        Check(unsupported.GetConfigDlg(ConfigDialogType.Default) == unsupported.Dialogs[0],
            "unmatched dialog requests fall back to the first registered dialog");
    }

    var factory = new DialogFactory();
    var host = new ManagerHost(factory, ClientGameVersion.CvMirNewUi205, flags) { ScreenWidth = 800, ScreenHeight = 600 };
    using var manager = new ConfigDialogManager(host);
    manager.LoadPlugIn();
    Check(manager.Dialogs.Count == 2 && manager.Dialogs[1].DialogType == ConfigDialogType.Default,
        "supported versions append the Mir dialog after JSY");
    manager.Initialize();
    Check(factory.Created.All(dialog => dialog.InitializedWith?.ScreenMode == 32),
        "manager passes the low byte of MakeLong(width, height) to the byte screen-mode parameter");
    manager.FinalizeDialogs();
    Check(factory.Created[0].FinalizeCount == 0 && factory.Created[1].FinalizeCount == 1,
        "default selection finalizes Mir and skips JSY");

    host.SelectedDialogType = ConfigDialogType.Jsy;
    manager.FinalizeDialogs();
    Check(factory.Created[0].FinalizeCount == 1 && factory.Created[1].FinalizeCount == 1,
        "JSY selection finalizes JSY and skips Mir");
}

static void ValidateJsyConfigCore()
{
    var host = new JsyHost();
    using var dialog = new JSYConfigDlg(host, hotKeyCount: 2);
    Check(dialog.DialogType == ConfigDialogType.Jsy && dialog.GetConfigChecked(0) &&
          dialog.GetConfigChecked(13) && dialog.GetConfigChecked(15) && dialog.GetConfigChecked(18) &&
          dialog.GetConfigChecked(14) && dialog.GetConfigChecked(37) && dialog.GetConfigChecked(38) &&
          dialog.GetConfigChecked(109) && dialog.GetConfigChecked(110) && dialog.GetConfigChecked(111) &&
          dialog.GetConfigChecked(112) && dialog.GetConfigChecked(113) && dialog.GetConfigChecked(8) &&
          dialog.GetConfigChecked(95), "JSY constructor defaults match the source's enabled flags");
    Check(!dialog.GetConfigChecked(55), "later source assignment leaves ckShowNpcHPLabel disabled");

    dialog.Initialize(17);
    Check(host.CreateCount == 1 && dialog.Initialized, "JSY creates its dialog on first initialization");
    dialog.RefreshSelfMagicList([("magic one", (ushort)1), ("magic two", (ushort)2)], [], [], previousAutoMagicIndex: 1);
    Check(dialog.AutoMagicIndex == 1, "JSY retains a still-valid selected auto-magic index");

    int castCount = 0;
    Check(!dialog.TryAutoUseMagic(true, true, false, 2, now: 3000, configuredDelaySeconds: 3,
            _ => { castCount++; return true; }), "auto-magic waits until the elapsed tick count is greater than the delay");
    Check(dialog.TryAutoUseMagic(true, true, false, 2, now: 3001, configuredDelaySeconds: 3,
            index => { Check(index == 1, "auto-magic casts the selected combo index"); castCount++; return true; }) && castCount == 1,
        "auto-magic invokes the host action after the strict delay threshold");

    dialog.Initialize(18);
    Check(host.CreateCount == 1, "subsequent initialization reuses the created dialog");
    dialog.SetEnabled(false);
    Check(!dialog.Enabled, "disabling JSY clears its loaded-config state");
    dialog.Close();
    Check(host.BackupCount == 1, "closing JSY saves the item-database backup");
}

sealed class StructureHost : IStructureHost
{
    public object? Background { get; set; }
    public object? SelectedComponent { get; set; }
    public bool DeleteEnabled { get; set; }
    public string Caption { get; set; } = string.Empty;
    public object PopupMenu { get; } = new();
    public int MainClientWidth => 640;
    public int MainClientHeight => 480;
    public bool IsClientExe => true;
    public bool HasMagneticWindowProc { get; set; }
    public bool HasMagneticWindow { get; set; } = true;
    public bool MagneticWindowAdded { get; set; }
    public nint DialogHandle => 10;
    public nint MainHandle => 20;
    public int MagneticWindowAddCount { get; private set; }
    public (int Width, int Height) LastSize { get; private set; }
    public string LastRootName { get; private set; } = string.Empty;
    public StructureTreeNode? LastRoot { get; private set; }
    public bool MagneticHandled { get; set; }
    public List<string> Events { get; } = [];
    public List<StructureTreeNode> DeletedNodes { get; } = [];
    public List<object> DeletedSubMenus { get; } = [];
    public List<object> Disposed { get; } = [];
    public Dictionary<object, StructureTreeNode> TreeNodes { get; } = new();
    private readonly Dictionary<object, object?> _owners = new();

    public object CreateBackgroundEngine() => new();
    public string GetControlName(object control) => "background-generated-name";
    public void SetSize(object control, int width, int height) => LastSize = (width, height);
    public void AttachMainMouseDown(object control) { }
    public void AttachMainClick(object control) { }
    public void AttachMainDoubleClick(object control) { }
    public void AddSubMenu(object control) { }
    public void DeleteSubMenu(object control) => DeletedSubMenus.Add(control);
    public StructureTreeNode AddRoot(string text, object control)
    {
        LastRootName = text;
        return LastRoot = new StructureTreeNode(text, control);
    }
    public void SetTreeNode(object control, StructureTreeNode node) => TreeNodes[control] = node;
    public StructureTreeNode? GetTreeNode(object control) => TreeNodes.GetValueOrDefault(control);
    public void DeleteTreeNode(StructureTreeNode node) => DeletedNodes.Add(node);
    public void SetTreePopupMenu(object? popupMenu) { }
    public void ClearInspector() { }
    public void DisposeControl(object control) => Disposed.Add(control);
    public object? GetOwner(object control) => _owners.GetValueOrDefault(control);
    public bool IsTabSheet(object control) => false;
    public object? GetTabPageControl(object tabSheet) => null;
    public void SetActivePage(object pageControl, object tabSheet) { }
    public void InvokeClick(object control, int x, int y) { }
    public void AddInspectorComponent(object control) { }
    public void AddMagneticWindow(nint dialogHandle, nint mainHandle)
    {
        MagneticWindowAddCount++;
        HasMagneticWindowProc = true;
    }
    public void InheritedWindowProc(StructureWindowMessage message) => Events.Add("inherited");
    public void InvokeMagneticWindowProc(nint handle, StructureWindowMessage message, out bool handled)
    {
        Events.Add("magnetic");
        handled = MagneticHandled;
    }
}

sealed class ButtonEnvironment : IImageButtonExEnvironment
{
    private readonly ButtonImages _images = new();
    private readonly ButtonFont _font = new();
    public int EffectImageCount => 1;
    public IButtonImageCollection? EffectImages { get; set; } = new ButtonImages();
    public IButtonImageCollection? NewopUiImages => _images;
    public string CurrentFontName => "test";
    public int CurrentFontHeight => 12;
    public IButtonFont? CurrentFont => _font;
    public IButtonImageCollection? GetEffectImages(int index) => index == 0 ? EffectImages : null;
    public IButtonImageCollection? GetBankImages(ButtonImageBank bank, int index) => _images;
    public IButtonFont? FindFont(string name, int size, ButtonFontStyle style) => _font;
    public int GetPaletteColor(int paletteIndex) => paletteIndex;
}

sealed class ButtonImages : IButtonImageCollection
{
    public int Count => 16;
    public bool TryGetImage(int index, out ButtonTexture texture)
    {
        texture = new ButtonTexture(8, 8);
        return index >= 0 && index < Count;
    }
    public bool TryGetCachedImage(int index, out ButtonTexture texture, out int originX, out int originY)
    {
        originX = 0;
        originY = 0;
        return TryGetImage(index, out texture);
    }
}

sealed class ButtonFont : IButtonFont
{
    public int TextWidth(string text) => text.Length * 8;
    public int TextHeight(string sampleText) => 12;
    public void DrawText(int x, int y, string text, int color) { }
    public void DrawOutlinedText(int x, int y, string text, int foregroundColor, int outlineColor) { }
}

sealed class ManagerHost(DialogFactory factory, ClientGameVersion version, IReadOnlyList<bool> flags) : IConfigDialogHost
{
    public IConfigDialogFactory DialogFactory => factory;
    public ClientGameVersion ClientVersion => version;
    public IReadOnlyList<bool> ClientConfigFlags => flags;
    public ConfigDialogType SelectedDialogType { get; set; } = ConfigDialogType.Default;
    public bool TestMode => false;
    public nint MainWindowHandle => 7;
    public int ScreenWidth { get; set; } = 800;
    public int ScreenHeight { get; set; } = 600;
    public bool WindowMode => false;
}

sealed class DialogFactory : IConfigDialogFactory
{
    public List<RecordingDialog> Created { get; } = [];
    public IGameConfigDialog CreateJsyConfigDialog() => Add(ConfigDialogType.Jsy);
    public IGameConfigDialog CreateMirConfigDialog() => Add(ConfigDialogType.Default);
    private RecordingDialog Add(ConfigDialogType type)
    {
        var dialog = new RecordingDialog(type);
        Created.Add(dialog);
        return dialog;
    }
}

sealed class RecordingDialog(ConfigDialogType type) : IGameConfigDialog
{
    private readonly bool[] _flags = new bool[134];
    public ConfigDialogType DialogType => type;
    public (nint Handle, byte ScreenMode, ClientGameVersion Version, bool WindowMode)? InitializedWith { get; private set; }
    public int FinalizeCount { get; private set; }
    public bool GetConfigChecked(int enumIndex) => _flags[enumIndex];
    public void SetConfigChecked(int enumIndex, bool value) => _flags[enumIndex] = value;
    public void Initialize(nint mainWindowHandle, byte screenMode, ClientGameVersion version, bool windowMode) =>
        InitializedWith = (mainWindowHandle, screenMode, version, windowMode);
    public void FinalizeDialog() => FinalizeCount++;
    public void Dispose() { }
}

sealed class JsyHost : IJSYConfigHost
{
    public uint TickCount => 100;
    public string ConfigDirectory => Path.GetTempPath();
    public string ConfigFileName(string serverName, string sanitizedUserName) => serverName + "." + sanitizedUserName + ".set";
    public string SanitizeFileName(string value) => value;
    public int MinimumEatItemTime => 1000;
    public int HotKeyCount => 2;
    public IReadOnlyDictionary<string, int> DefaultProtectedIntervals { get; } = new Dictionary<string, int>();
    public int CreateCount { get; private set; }
    public int BackupCount { get; private set; }
    public bool DialogVisible => true;
    public bool DialogCreated { get; private set; }
    public bool InitialDuraEnabled => false;
    public void CreateDialog(nint parentHandle) { CreateCount++; DialogCreated = true; }
    public void OpenDialog(nint parentHandle) { }
    public void CloseDialog() { }
    public void SaveItemDatabaseBackup() => BackupCount++;
    public void LoadItemDatabase() { }
    public void SaveOrLoadBossList(bool save) { }
    public void SaveOrLoadAfkMonsterList(bool save) { }
    public void SaveOrLoadAfkMagicList(int listIndex, bool save) { }
    public void LoadNotesFile() { }
    public void RefreshDialogFromConfig(IReadOnlyList<bool> checkedValues) { }
    public void ApplyClientConfig(JsyClientConfig config, IReadOnlyList<bool> checkedValues) { }
    public void RefreshSelfMagicList(IReadOnlyList<(string Name, ushort Id, bool AfkList1, bool AfkList2)> rows, int selectedAutoMagicIndex) { }
    public void LoadUnbindItemList(string serverName) { }
    public void RefreshBindItemList() { }
    public void RefreshHotKeyControls(IReadOnlyList<JsyHotKey> hotKeys) { }
    public void ReportSaveError(Exception error) => throw error;
    public bool FindShowItem(string itemName, out bool showName, out bool showHint, out bool pickup)
    {
        showName = showHint = pickup = false;
        return false;
    }
    public void HintItem(string itemName, int x, int y) { }
    public IJsySettingsStore OpenSettings(string path) => throw new NotSupportedException();
    public bool DirectoryExists(string path) => true;
    public void CreateDirectory(string path) { }
}
