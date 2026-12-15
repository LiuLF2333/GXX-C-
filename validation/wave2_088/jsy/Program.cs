using GameOfGeeM2.CSharp.ClientHge.GameConfig.MirJsy;

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

static void Throws<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new Exception(message);
}

var host = new JsyHost();
using var dlg = new JSYConfigDlg(host, hotKeyCount: 2);
Check(!dlg.Enabled && !dlg.Visible && !dlg.Initialized, "initial lifecycle state");
Check(dlg.GetConfigChecked(0) && dlg.GetConfigChecked(13) && dlg.GetConfigChecked(14) &&
      dlg.GetConfigChecked(15) && dlg.GetConfigChecked(18) && dlg.GetConfigChecked(37) &&
      dlg.GetConfigChecked(38) && !dlg.GetConfigChecked(55) && dlg.GetConfigChecked(109) &&
      dlg.GetConfigChecked(110) && dlg.GetConfigChecked(111) && dlg.GetConfigChecked(112) &&
      dlg.GetConfigChecked(113) && dlg.GetConfigChecked(8) && dlg.GetConfigChecked(95), "legacy checked defaults");
Check(!dlg.GetConfigChecked(3), "experience filter defaults off");
Throws<IndexOutOfRangeException>(() => dlg.GetConfigChecked(134), "checked ordinal bounds");
Check(!dlg.CanFilterExp(0), "filter disabled by default");
dlg.FilterMinimumExperience = -1;
dlg.SetConfigChecked(3, true);
Check(dlg.CanFilterExp(uint.MaxValue - 1) && !dlg.CanFilterExp(uint.MaxValue), "Delphi Cardinal cast on negative threshold");

var key = (ushort)13;
var ch = 'x';
Check(dlg.FormKeyDown(ref key) && dlg.FormKeyPress(ref ch), "source consumes both keyboard events");

dlg.Initialize((nint)123);
Check(dlg.Initialized && host.DialogCreations == 1 && host.LastParent == (nint)123, "initialize creates one child dialog");
dlg.Initialize((nint)456);
Check(host.DialogCreations == 1, "initialize does not recreate existing form");
dlg.SetVisible(true);
Check(dlg.Visible && host.DialogOpens == 1, "visible opens parented dialog");

dlg.Logon("Shard A");
Check(host.LoadedUnbindServer == "Shard A" && host.BindRefreshes == 1, "logon loads server-level item list");
dlg.LoadConfig("Hero:/Name");
Check(dlg.Enabled && dlg.SanitizedUserName == "Hero__Name" && host.Path == "Config/Shard A.Hero__Name.set", "character and server configuration path");
Check(host.LoadItemCalls == 1 && host.RefreshCalls == 1, "load-config executes item load and refresh once");
Check(dlg.Volume == 63 && dlg.GetConfigChecked(3) && !dlg.GetConfigChecked(0), "stored settings override defaults");
Check(dlg.GetProtectedInterval("RenewHPTime1") == 10 && dlg.GetProtectedInterval("RenewHeroMPTime") == 10,
      "minimum item-use interval is enforced");
Check(dlg.DuraEnabled && dlg.DuraMinimum == 1 && dlg.DuraTime == 2 && dlg.DuraItem == "修复神水", "durability defaults and bounds");
Check(dlg.HotKeys[0] == new JsyHotKey(true, 65, 3), "shortcut record read");
dlg.LoadClientConfig(new JsyClientConfig(Enumerable.Repeat(true, 12).ToArray(), 22));
Check(host.ClientConfigApplications == 1 && host.AppliedEatMinimum == 22, "client configuration is applied to existing form");
Check(dlg.TryGetPerCharacterSettingsPath(out var path) && path == host.Path, "path query");

dlg.RefreshHotKeys(new[] { new JsyHotKey(false, 70, 1), new JsyHotKey(true, 71, 2) });
Check(host.HotKeyRefreshes == 1 && dlg.HotKeys[1].Key == 71, "runtime hotkey refresh");
dlg.RefreshSelfMagicList(new[] { ("One", (ushort)1), ("Two", (ushort)2) }, new ushort[] { 2 }, new ushort[] { 1 }, previousAutoMagicIndex: 8);
Check(dlg.AutoMagicIndex == -1 && host.MagicRows.SequenceEqual(new[] { ("One", (ushort)1, false, true), ("Two", (ushort)2, true, false) }), "magic selection and two automation lists");
dlg.RefreshSelfMagicList(new[] { ("One", (ushort)1), ("Two", (ushort)2) }, new ushort[] { 2 }, new ushort[] { 1 }, previousAutoMagicIndex: 1);
dlg.LastAutoUseMagicTick = uint.MaxValue - 20;
int castIndex = -1;
Check(!dlg.TryAutoUseMagic(true, true, false, 2, 979, 1, i => { castIndex = i; return true; }), "strict greater-than and wrap timer");
Check(dlg.TryAutoUseMagic(true, true, false, 2, 980, 1, i => { castIndex = i; return true; }) && castIndex == 1,
      "auto magic uses configured index after unsigned tick interval");
Check(!dlg.TryAutoUseMagic(true, true, true, 2, 5000, 1, _ => true), "shop-stall self cannot auto cast");

host.ShowItemValues["A"] = (true, false, true);
Check(dlg.FindShowItem("A") && !dlg.FindHintItem("A") && dlg.FindPickItem("A"), "item list flag lookup");
Check(!dlg.FindShowItem("missing") && !dlg.FindHintItem("missing") && !dlg.FindPickItem("missing"), "missing item lookup false");
dlg.HintItem("A", 1, 2);
Check(host.HintCalls == 1, "item hint is forwarded");

// Save writes all checkbox ordinals and keyboard fields; logout protection's auto flag stays omitted.
dlg.SetConfigChecked(1, true);
dlg.SetProtectedInterval("RenewHPTime1", 24);
dlg.DuraEnabled = false;
dlg.DuraMinimum = 4;
dlg.DuraTime = 9;
dlg.DuraItem = "repair";
dlg.SaveConfigFile();
Check(host.Settings.ReadBool("Setup", "Checked1", false), "ordinal checkbox serialization");
Check(host.Settings.ReadInteger("Hotkey", "Key1", 0) == 71, "hotkey serialization");
Check(host.Settings.ReadInteger("Protect", "RenewHPTime1", 0) == 24, "protected interval serialization");
Check(host.Settings.ReadBool("Protect", "Dura1Chk", true) == false && host.Settings.ReadInteger("Protect", "RenewDuraMin", 0) == 4 &&
      host.Settings.ReadString("Protect", "RenewDuraItemName", "") == "repair", "durability serialization");
Check(!dlg.PlayerLogoutProtectionIsPersisted && !host.Settings.HasKey("Protect", "RenewLogOutIsAuto"), "logout auto protection remains unpersisted");

var backups = host.Backups;
dlg.Close();
Check(!dlg.Enabled && !dlg.Visible && host.Backups == backups + 1, "close disables, hides and backs up item DB");
dlg.SetEnabled(true);
Check(dlg.Enabled, "enable flag");
dlg.Logout();
Check(!dlg.Enabled && host.Settings.WriteCount > 0, "logout saves config and disables");
var savesBeforeFinalize = host.Settings.WriteCount;
dlg.FinalizeDialog();
Check(host.Settings.WriteCount > savesBeforeFinalize, "finalize saves config");
dlg.Dispose();
Check(host.Errors == 0, "happy path has no save errors");

var emptyHost = new JsyHost { UserName = "" };
using var emptyDlg = new JSYConfigDlg(emptyHost, 0);
emptyDlg.Initialize((nint)1);
emptyDlg.LoadConfig("");
Check(emptyHost.LoadItemCalls == 1 && emptyDlg.Enabled && !emptyDlg.TryGetPerCharacterSettingsPath(out _), "empty username skips persistence load");
emptyDlg.SaveConfigFile();
Check(emptyHost.Settings.OpenCount == 0, "empty username skips save");
Console.WriteLine("JSYConfigDlg behavior checks passed.");

sealed class JsyHost : IJSYConfigHost
{
    public readonly MemorySettings Settings = new();
    public uint TickCount { get; set; } = 100;
    public string ConfigDirectory => "Config";
    public string UserName { get; set; } = "Hero__Name";
    public string Path { get; private set; } = "";
    public string LoadedUnbindServer { get; private set; } = "";
    public int MinimumEatItemTime => 10;
    public int ConfiguredCheckedCount => 134;
    public int HotKeyCount => 2;
    public IReadOnlyDictionary<string, int> DefaultProtectedIntervals { get; } = new Dictionary<string, int> { ["RenewHPTime1"] = 14, ["RenewHeroMPTime"] = 15 };
    public bool InitialDuraEnabled => true;
    public bool DialogVisible { get; private set; }
    public bool DialogCreated { get; private set; }
    public int DialogCreations { get; private set; }
    public int DialogOpens { get; private set; }
    public nint LastParent { get; private set; }
    public int Backups { get; private set; }
    public int LoadItemCalls { get; private set; }
    public int RefreshCalls { get; private set; }
    public int BindRefreshes { get; private set; }
    public int HotKeyRefreshes { get; private set; }
    public int HintCalls { get; private set; }
    public int Errors { get; private set; }
    public int ClientConfigApplications { get; private set; }
    public uint AppliedEatMinimum { get; private set; }
    public int WriteCount => Settings.WriteCount;
    public IReadOnlyList<(string Name, ushort Id, bool AfkList1, bool AfkList2)> MagicRows { get; private set; } = Array.Empty<(string, ushort, bool, bool)>();
    public Dictionary<string, (bool ShowName, bool ShowHint, bool Pickup)> ShowItemValues { get; } = new();

    public JsyHost()
    {
        Settings.SetBool("Setup", "Checked0", false);
        Settings.SetBool("Setup", "Checked3", true);
        Settings.SetInteger("Setup", "Volume", 63);
        Settings.SetInteger("Hotkey", "Key0", 65);
        Settings.SetInteger("Hotkey", "Shift0", 3);
        Settings.SetBool("Hotkey", "Use0", true);
        Settings.SetInteger("Protect", "RenewHPTime1", 1);
        Settings.SetInteger("Protect", "RenewHeroMPTime", 9);
        Settings.SetBool("Protect", "Dura1Chk", true);
        Settings.SetInteger("Protect", "RenewDuraMin", 0);
        Settings.SetString("Protect", "RenewDuraItemName", "  ");
        Settings.SetInteger("Protect", "RenewDuraTime", 1);
    }

    public string ConfigFileName(string serverName, string sanitizedUserName)
    {
        Path = $"Config/{serverName}.{sanitizedUserName}.set";
        return Path;
    }
    public string SanitizeFileName(string value) => value.Replace(':', '_').Replace('/', '_');
    public IJsySettingsStore OpenSettings(string path) { Path = path; Settings.OpenCount++; return Settings; }
    public bool DirectoryExists(string path) => true;
    public void CreateDirectory(string path) { }
    public void CreateDialog(nint parentHandle) { DialogCreated = true; DialogCreations++; LastParent = parentHandle; }
    public void OpenDialog(nint parentHandle) { DialogVisible = true; DialogOpens++; LastParent = parentHandle; }
    public void CloseDialog() => DialogVisible = false;
    public void SaveItemDatabaseBackup() => Backups++;
    public void LoadItemDatabase() => LoadItemCalls++;
    public void SaveOrLoadBossList(bool save) { }
    public void SaveOrLoadAfkMonsterList(bool save) { }
    public void SaveOrLoadAfkMagicList(int listIndex, bool save) { }
    public void LoadNotesFile() { }
    public void RefreshDialogFromConfig(IReadOnlyList<bool> checkedValues) => RefreshCalls++;
    public void ApplyClientConfig(JsyClientConfig config, IReadOnlyList<bool> checkedValues) { ClientConfigApplications++; AppliedEatMinimum = config.MinimumEatItemTime; }
    public void RefreshSelfMagicList(IReadOnlyList<(string Name, ushort Id, bool AfkList1, bool AfkList2)> rows, int selectedAutoMagicIndex) => MagicRows = rows;
    public void LoadUnbindItemList(string serverName) => LoadedUnbindServer = serverName;
    public void RefreshBindItemList() => BindRefreshes++;
    public void RefreshHotKeyControls(IReadOnlyList<JsyHotKey> hotKeys) => HotKeyRefreshes++;
    public void ReportSaveError(Exception error) => Errors++;
    public bool FindShowItem(string itemName, out bool showName, out bool showHint, out bool pickup)
    {
        if (ShowItemValues.TryGetValue(itemName, out var row)) { showName = row.ShowName; showHint = row.ShowHint; pickup = row.Pickup; return true; }
        showName = showHint = pickup = false; return false;
    }
    public void HintItem(string itemName, int x, int y) => HintCalls++;
}

sealed class MemorySettings : IJsySettingsStore
{
    private readonly Dictionary<(string Section, string Key), string> _data = new();
    public int OpenCount { get; set; }
    public int WriteCount { get; private set; }
    public bool HasKey(string section, string key) => _data.ContainsKey((section, key));
    public bool ReadBool(string section, string key, bool defaultValue) => _data.TryGetValue((section, key), out var raw) && bool.TryParse(raw, out var value) ? value : defaultValue;
    public int ReadInteger(string section, string key, int defaultValue) => _data.TryGetValue((section, key), out var raw) && int.TryParse(raw, out var value) ? value : defaultValue;
    public string ReadString(string section, string key, string defaultValue) => _data.TryGetValue((section, key), out var value) ? value : defaultValue;
    public void WriteBool(string section, string key, bool value) { SetBool(section, key, value); WriteCount++; }
    public void WriteInteger(string section, string key, int value) { SetInteger(section, key, value); WriteCount++; }
    public void WriteString(string section, string key, string value) { SetString(section, key, value); WriteCount++; }
    public void SetBool(string section, string key, bool value) => _data[(section, key)] = value.ToString();
    public void SetInteger(string section, string key, int value) => _data[(section, key)] = value.ToString();
    public void SetString(string section, string key, string value) => _data[(section, key)] = value;
}


