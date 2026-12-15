using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var fixture = Fixture.Create();
TFrmIntegration_btnOKClick.Execute(new object(), fixture.Host);

Require(fixture.Host.CreatedPath == @"C:\Game\Config.ini", "Config.ini is adjacent to the executable");
Require(fixture.Host.ModalOk, "modal result is mrOk after successful persistence");
Require(fixture.Ini.Disposed, "INI writer is explicitly freed on the success path");
Require(fixture.Globals.AssignmentOrder.SequenceEqual(Fixture.GlobalAssignmentOrder), "form-to-global copy order");
Require(fixture.Ini.Entries.Count == 25, "all 25 Setup keys are persisted");
Require(fixture.Ini.Entries.Select(entry => entry.Key).SequenceEqual(Fixture.IniKeyOrder), "INI key order");
Require(fixture.Ini.Entries.All(entry => entry.Section == "Setup"), "every value is written under Setup");
Require(fixture.Globals.FDDllEnabled && fixture.Globals.FDDllFile == "fd-control" &&
        !fixture.Globals.EMDDllEnabled && fixture.Globals.EMDDllFile == "emd-control" &&
        fixture.Globals.WGCheckListEnabled && fixture.Globals.WGCheckListFile == "wg-control" &&
        !fixture.Globals.ServerListEnabled && fixture.Globals.ServerListFile == "servers-control" &&
        fixture.Globals.RequiredPlugFile == "plug-control" && fixture.Globals.ItemDescEnabled &&
        fixture.Globals.ItemDescFile == "item-control" && !fixture.Globals.ItemDescTopEnabled &&
        fixture.Globals.ItemDescTopFile == "top-control" && fixture.Globals.FilterItemEnabled &&
        fixture.Globals.FilterItemFile == "filter-control" && !fixture.Globals.TZItemDescEnabled &&
        fixture.Globals.TZItemDescFile == "tz-control" && fixture.Globals.GodBlessEnabled &&
        fixture.Globals.GodBlessFile == "god-control" && !fixture.Globals.MonsterEnabled &&
        fixture.Globals.MonsterFile == "monster-control" && fixture.Globals.MagicEnabled &&
        fixture.Globals.MagicFile == "magic-control" && !fixture.Globals.NpcEnabled &&
        fixture.Globals.NpcFile == "npc-control", "all form values are copied into their matching globals");
Require(fixture.Ini.Entries[8] == new IniEntry("Setup", "必备插件文件", "plug-control"),
    "required plugin path is written directly from its control");
Require(fixture.Ini.Entries[19] == new IniEntry("Setup", "集成怪物配置", false) &&
        fixture.Ini.Entries[20] == new IniEntry("Setup", "怪物配置文件", "monster-control"),
    "Monster values are persisted from controls after their globals were assigned");
Require(fixture.Host.Events.TakeLast(2).SequenceEqual(new[] { "Ini.Dispose", "ModalResult.Ok" }),
    "free occurs before modal result");

Require(TFrmIntegration_btnOKClick.GetExecutableDirectory(@"C:\Game\MakeGameLogin.exe") == @"C:\Game\",
    "Windows executable path handling");
Require(TFrmIntegration_btnOKClick.GetExecutableDirectory("bare.exe") == string.Empty,
    "a bare executable has no directory prefix");
Require(TFrmIntegration_btnOKClick.GetExecutableDirectory("D:bare.exe") == "D:",
    "drive-relative executable retains its drive prefix");

var writeFailure = Fixture.Create(failOnWriteNumber: 5);
bool writeThrew = false;
try { TFrmIntegration_btnOKClick.Execute(null, writeFailure.Host); }
catch (InvalidOperationException exception) when (exception.Message == "write failure") { writeThrew = true; }
Require(writeThrew, "INI write exception propagates");
Require(writeFailure.Globals.AssignmentOrder.Count == 25, "all global copies precede INI writes");
Require(!writeFailure.Ini.Disposed && !writeFailure.Host.ModalOk,
    "source has no finally: a write failure skips Free and mrOk");
Require(writeFailure.Host.Events[^1] == "Ini.Write:集成外挂检测列表", "the failing write remains the final event");

var controlFailure = Fixture.Create(failOnControlRead: nameof(ITFrmIntegrationOkControls.EMDDllFileText));
bool controlThrew = false;
try { TFrmIntegration_btnOKClick.Execute(null, controlFailure.Host); }
catch (InvalidOperationException exception) when (exception.Message == "control failure") { controlThrew = true; }
Require(controlThrew, "control getter exception propagates");
Require(controlFailure.Globals.AssignmentOrder.SequenceEqual(Fixture.GlobalAssignmentOrder.Take(3)),
    "only preceding global copies happen before a control-read failure");
Require(controlFailure.Host.CreatedPath is null && !controlFailure.Host.ModalOk,
    "INI creation and modal completion follow all control-to-global copies");

Console.WriteLine("TFrmIntegration.btnOKClick mapping, persistence, ordering and exception checks passed.");

sealed record IniEntry(string Section, string Key, object Value);

sealed class Fixture
{
    public static readonly string[] GlobalAssignmentOrder =
    [
        nameof(GlobalsFake.FDDllEnabled), nameof(GlobalsFake.FDDllFile),
        nameof(GlobalsFake.EMDDllEnabled), nameof(GlobalsFake.EMDDllFile),
        nameof(GlobalsFake.WGCheckListEnabled), nameof(GlobalsFake.WGCheckListFile),
        nameof(GlobalsFake.ServerListEnabled), nameof(GlobalsFake.ServerListFile),
        nameof(GlobalsFake.RequiredPlugFile),
        nameof(GlobalsFake.ItemDescEnabled), nameof(GlobalsFake.ItemDescFile),
        nameof(GlobalsFake.ItemDescTopEnabled), nameof(GlobalsFake.ItemDescTopFile),
        nameof(GlobalsFake.FilterItemEnabled), nameof(GlobalsFake.FilterItemFile),
        nameof(GlobalsFake.TZItemDescEnabled), nameof(GlobalsFake.TZItemDescFile),
        nameof(GlobalsFake.GodBlessEnabled), nameof(GlobalsFake.GodBlessFile),
        nameof(GlobalsFake.MonsterEnabled), nameof(GlobalsFake.MonsterFile),
        nameof(GlobalsFake.MagicEnabled), nameof(GlobalsFake.MagicFile),
        nameof(GlobalsFake.NpcEnabled), nameof(GlobalsFake.NpcFile)
    ];

    public static readonly string[] IniKeyOrder =
    [
        "集成风盾dll", "风盾dll文件", "集成恶魔盾dll", "恶魔盾dll文件",
        "集成外挂检测列表", "外挂检测列表文件", "集成服务器列表", "服务器列表文件",
        "必备插件文件", "集成物品备注", "物品备注文件", "集成顶行物品备注", "顶行物品备注文件",
        "集成内挂捡起物品", "内挂捡起物品文件", "集成套装备注", "套装备注文件",
        "集成神佑备注", "神佑备注文件", "集成怪物配置", "怪物配置文件",
        "集成技能配置", "技能配置文件", "集成NPC配置", "NPC配置文件"
    ];

    private Fixture(string? failOnControlRead, int? failOnWriteNumber)
    {
        Events = [];
        Controls = new ControlFake(failOnControlRead);
        Globals = new GlobalsFake();
        Ini = new IniFake(Events, failOnWriteNumber);
        Host = new HostFake(Controls, Globals, Ini, Events);
    }

    public ControlFake Controls { get; }
    public GlobalsFake Globals { get; }
    public HostFake Host { get; }
    public IniFake Ini { get; }
    public List<string> Events { get; }

    public static Fixture Create(string? failOnControlRead = null, int? failOnWriteNumber = null) =>
        new(failOnControlRead, failOnWriteNumber);

    public sealed class ControlFake : ITFrmIntegrationOkControls
    {
        private readonly Dictionary<string, object> _values = new(StringComparer.Ordinal)
        {
            [nameof(FDDllEnabledChecked)] = true,
            [nameof(FDDllFileText)] = "fd-control",
            [nameof(EMDDllEnabledChecked)] = false,
            [nameof(EMDDllFileText)] = "emd-control",
            [nameof(WGCheckListEnabledChecked)] = true,
            [nameof(WGCheckListFileText)] = "wg-control",
            [nameof(ServerListEnabledChecked)] = false,
            [nameof(ServerListFileText)] = "servers-control",
            [nameof(RequiredPlugFileText)] = "plug-control",
            [nameof(ItemDescEnabledChecked)] = true,
            [nameof(ItemDescFileText)] = "item-control",
            [nameof(ItemDescTopEnabledChecked)] = false,
            [nameof(ItemDescTopFileText)] = "top-control",
            [nameof(FilterItemEnabledChecked)] = true,
            [nameof(FilterItemFileText)] = "filter-control",
            [nameof(TZItemDescEnabledChecked)] = false,
            [nameof(TZItemDescFileText)] = "tz-control",
            [nameof(GodBlessEnabledChecked)] = true,
            [nameof(GodBlessFileText)] = "god-control",
            [nameof(MonsterEnabledChecked)] = false,
            [nameof(MonsterFileText)] = "monster-control",
            [nameof(MagicEnabledChecked)] = true,
            [nameof(MagicFileText)] = "magic-control",
            [nameof(NpcEnabledChecked)] = false,
            [nameof(NpcFileText)] = "npc-control"
        };
        private readonly string? _failOnRead;
        public ControlFake(string? failOnRead) => _failOnRead = failOnRead;
        private T Read<T>(string name)
        {
            if (_failOnRead == name) throw new InvalidOperationException("control failure");
            return (T)_values[name];
        }
        public bool FDDllEnabledChecked => Read<bool>(nameof(FDDllEnabledChecked));
        public string FDDllFileText => Read<string>(nameof(FDDllFileText));
        public bool EMDDllEnabledChecked => Read<bool>(nameof(EMDDllEnabledChecked));
        public string EMDDllFileText => Read<string>(nameof(EMDDllFileText));
        public bool WGCheckListEnabledChecked => Read<bool>(nameof(WGCheckListEnabledChecked));
        public string WGCheckListFileText => Read<string>(nameof(WGCheckListFileText));
        public bool ServerListEnabledChecked => Read<bool>(nameof(ServerListEnabledChecked));
        public string ServerListFileText => Read<string>(nameof(ServerListFileText));
        public string RequiredPlugFileText => Read<string>(nameof(RequiredPlugFileText));
        public bool ItemDescEnabledChecked => Read<bool>(nameof(ItemDescEnabledChecked));
        public string ItemDescFileText => Read<string>(nameof(ItemDescFileText));
        public bool ItemDescTopEnabledChecked => Read<bool>(nameof(ItemDescTopEnabledChecked));
        public string ItemDescTopFileText => Read<string>(nameof(ItemDescTopFileText));
        public bool FilterItemEnabledChecked => Read<bool>(nameof(FilterItemEnabledChecked));
        public string FilterItemFileText => Read<string>(nameof(FilterItemFileText));
        public bool TZItemDescEnabledChecked => Read<bool>(nameof(TZItemDescEnabledChecked));
        public string TZItemDescFileText => Read<string>(nameof(TZItemDescFileText));
        public bool GodBlessEnabledChecked => Read<bool>(nameof(GodBlessEnabledChecked));
        public string GodBlessFileText => Read<string>(nameof(GodBlessFileText));
        public bool MonsterEnabledChecked => Read<bool>(nameof(MonsterEnabledChecked));
        public string MonsterFileText => Read<string>(nameof(MonsterFileText));
        public bool MagicEnabledChecked => Read<bool>(nameof(MagicEnabledChecked));
        public string MagicFileText => Read<string>(nameof(MagicFileText));
        public bool NpcEnabledChecked => Read<bool>(nameof(NpcEnabledChecked));
        public string NpcFileText => Read<string>(nameof(NpcFileText));
    }

    public sealed class GlobalsFake : ITFrmIntegrationOkGlobals
    {
        public List<string> AssignmentOrder { get; } = [];
        private bool _fdEnabled, _emdEnabled, _wgEnabled, _serverEnabled, _itemEnabled,
            _topEnabled, _filterEnabled, _tzEnabled, _godEnabled, _monsterEnabled, _magicEnabled, _npcEnabled;
        private string _fdFile = "", _emdFile = "", _wgFile = "", _serverFile = "", _plugFile = "",
            _itemFile = "", _topFile = "", _filterFile = "", _tzFile = "", _godFile = "",
            _monsterFile = "", _magicFile = "", _npcFile = "";

        private void Set<T>(string name, ref T field, T value) { AssignmentOrder.Add(name); field = value; }
        public bool FDDllEnabled { get => _fdEnabled; set => Set(nameof(FDDllEnabled), ref _fdEnabled, value); }
        public string FDDllFile { get => _fdFile; set => Set(nameof(FDDllFile), ref _fdFile, value); }
        public bool EMDDllEnabled { get => _emdEnabled; set => Set(nameof(EMDDllEnabled), ref _emdEnabled, value); }
        public string EMDDllFile { get => _emdFile; set => Set(nameof(EMDDllFile), ref _emdFile, value); }
        public bool WGCheckListEnabled { get => _wgEnabled; set => Set(nameof(WGCheckListEnabled), ref _wgEnabled, value); }
        public string WGCheckListFile { get => _wgFile; set => Set(nameof(WGCheckListFile), ref _wgFile, value); }
        public bool ServerListEnabled { get => _serverEnabled; set => Set(nameof(ServerListEnabled), ref _serverEnabled, value); }
        public string ServerListFile { get => _serverFile; set => Set(nameof(ServerListFile), ref _serverFile, value); }
        public string RequiredPlugFile { get => _plugFile; set => Set(nameof(RequiredPlugFile), ref _plugFile, value); }
        public bool ItemDescEnabled { get => _itemEnabled; set => Set(nameof(ItemDescEnabled), ref _itemEnabled, value); }
        public string ItemDescFile { get => _itemFile; set => Set(nameof(ItemDescFile), ref _itemFile, value); }
        public bool ItemDescTopEnabled { get => _topEnabled; set => Set(nameof(ItemDescTopEnabled), ref _topEnabled, value); }
        public string ItemDescTopFile { get => _topFile; set => Set(nameof(ItemDescTopFile), ref _topFile, value); }
        public bool FilterItemEnabled { get => _filterEnabled; set => Set(nameof(FilterItemEnabled), ref _filterEnabled, value); }
        public string FilterItemFile { get => _filterFile; set => Set(nameof(FilterItemFile), ref _filterFile, value); }
        public bool TZItemDescEnabled { get => _tzEnabled; set => Set(nameof(TZItemDescEnabled), ref _tzEnabled, value); }
        public string TZItemDescFile { get => _tzFile; set => Set(nameof(TZItemDescFile), ref _tzFile, value); }
        public bool GodBlessEnabled { get => _godEnabled; set => Set(nameof(GodBlessEnabled), ref _godEnabled, value); }
        public string GodBlessFile { get => _godFile; set => Set(nameof(GodBlessFile), ref _godFile, value); }
        public bool MonsterEnabled { get => _monsterEnabled; set => Set(nameof(MonsterEnabled), ref _monsterEnabled, value); }
        public string MonsterFile { get => _monsterFile; set => Set(nameof(MonsterFile), ref _monsterFile, value); }
        public bool MagicEnabled { get => _magicEnabled; set => Set(nameof(MagicEnabled), ref _magicEnabled, value); }
        public string MagicFile { get => _magicFile; set => Set(nameof(MagicFile), ref _magicFile, value); }
        public bool NpcEnabled { get => _npcEnabled; set => Set(nameof(NpcEnabled), ref _npcEnabled, value); }
        public string NpcFile { get => _npcFile; set => Set(nameof(NpcFile), ref _npcFile, value); }
    }

    public sealed class IniFake : ITFrmIntegrationIniFile
    {
        private readonly List<string> _events;
        private readonly int? _failOnWriteNumber;
        public IniFake(List<string> events, int? failOnWriteNumber) { _events = events; _failOnWriteNumber = failOnWriteNumber; }
        public List<IniEntry> Entries { get; } = [];
        public bool Disposed { get; private set; }
        public void WriteBool(string section, string key, bool value) => Write(section, key, value);
        public void WriteString(string section, string key, string value) => Write(section, key, value);
        private void Write(string section, string key, object value)
        {
            int writeNumber = Entries.Count + 1;
            _events.Add("Ini.Write:" + key);
            if (_failOnWriteNumber == writeNumber) throw new InvalidOperationException("write failure");
            Entries.Add(new IniEntry(section, key, value));
        }
        public void Dispose() { _events.Add("Ini.Dispose"); Disposed = true; }
    }

    public sealed class HostFake : ITFrmIntegrationBtnOkHost
    {
        private readonly IniFake _ini;
        public HostFake(ControlFake controls, GlobalsFake globals, IniFake ini, List<string> events)
        {
            Controls = controls; Globals = globals; _ini = ini; Events = events;
        }
        public string ExecutableName { get; set; } = @"C:\Game\MakeGameLogin.exe";
        public ITFrmIntegrationOkControls Controls { get; }
        public ITFrmIntegrationOkGlobals Globals { get; }
        public List<string> Events { get; }
        public string? CreatedPath { get; private set; }
        public bool ModalOk { get; private set; }
        public ITFrmIntegrationIniFile CreateIniFile(string path)
        {
            Events.Add("Ini.Create");
            CreatedPath = path;
            return _ini;
        }
        public void SetModalResultOk() { Events.Add("ModalResult.Ok"); ModalOk = true; }
    }
}
