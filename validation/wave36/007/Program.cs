using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

ApplicationConfiguration.Initialize();

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmDummySetting.pas"));
string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmDummySetting.dfm"));
string implementation = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmDummySetting.cs"));

Check(source.Contains("g_MapManager.FindMap(g_Config.sDummyHomeMap) = nil", StringComparison.Ordinal) &&
      source.Contains("DummyLogon.sMapName := g_Config.sDummyHomeMap", StringComparison.Ordinal),
    "the Delphi login handler validates and queues the committed config map");
Check(!implementation.Contains("_homeMap.TextChanged", StringComparison.Ordinal),
    "editing the home-map field does not independently mark the form dirty");

using var environment = new FakeEnvironment();
using var form = new DummySettingForm(environment);

TextBox homeMap = Field<TextBox>(form, "_homeMap");
Button save = Field<Button>(form, "_save");
homeMap.Text = "DraftMap";
Check(!save.Enabled, "editing the map field alone leaves the Save button disabled");

CheckRange("seDummyHomeX", Field<NumericUpDown>(form, "_homeX"), 1, 2000);
CheckRange("seDummyHomeY", Field<NumericUpDown>(form, "_homeY"), 1, 2000);
CheckRange("seDummyLogonTime", Field<NumericUpDown>(form, "_logonTime"), 1, 2000);

var inputs = Field<Dictionary<string, Control>>(form, "_inputs");
foreach (string key in new[]
{
    "dwDummyWarrorAttackTime", "dwDummyWizardAttackTime", "dwDummyTaoistAttackTime",
    "dwDummyWarrorWalkTime", "dwDummyWizardWalkTime", "dwDummyTaoistWalkTime"
})
    CheckRange(ControlName(key), (NumericUpDown)inputs[key], 10, 10000);

CheckRange("seDummyAddHPPercent", (NumericUpDown)inputs["nDummyAddHPPercent"], 1, 100);
CheckRange("seDummyAddMPPercent", (NumericUpDown)inputs["nDummyAddMPPercent"], 1, 100);
foreach (string key in new[] { "nDummyHPTime_Warrior", "nDummyHeroMPBase_DF" })
    CheckRange(ControlName(key), (NumericUpDown)inputs[key], 0, 0, int.MinValue, int.MaxValue);

var dummyNames = Field<ListBox>(form, "_dummyNames");
var maps = Field<ListBox>(form, "_maps");
var monsters = Field<ListBox>(form, "_monsters");
CheckDfmMultiSelect("lstDummyList", dummyNames);
CheckDfmMultiSelect("lstMapList", maps);
CheckDfmMultiSelect("lstMonList", monsters);

dummyNames.SelectedIndex = 0;
InvokePrivate(form, "LoginSelectedDummies");
Check(environment.Queued.Count == 1 && environment.Queued[0].MapName == "CommittedMap",
    "dummy login uses the saved config map even while the edit box contains a draft");

InvokePrivate(form, "SaveSettings");
Check((string)environment.Config["sDummyHomeMap"] == "DraftMap" &&
      environment.StringWrites[("Setup", "DummyHomeMap")] == "DraftMap",
    "the Save handler commits and persists the edited map");

Console.WriteLine("DummySetting behavior and DFM range checks passed.");

void CheckRange(string controlName, NumericUpDown input, int expectedMin, int expectedMax,
    int? managedMin = null, int? managedMax = null)
{
    (int dfmMin, int dfmMax) = DfmRange(controlName);
    Check(dfmMin == expectedMin && dfmMax == expectedMax,
        $"DFM range for {controlName} is {expectedMin}..{expectedMax}");
    Check(input.Minimum == (managedMin ?? expectedMin) && input.Maximum == (managedMax ?? expectedMax),
        $"WinForms range for {controlName} is {managedMin ?? expectedMin}..{managedMax ?? expectedMax}");
}

(int Min, int Max) DfmRange(string controlName)
{
    var block = Regex.Match(dfm,
        $@"(?ms)^[ \t]*object {Regex.Escape(controlName)}: TSpinEditEx\s*\r?\n(?<body>.*?)(?=^[ \t]*end\s*$)");
    Check(block.Success, $"DFM contains spin edit {controlName}");
    Match min = Regex.Match(block.Groups["body"].Value, @"(?m)^\s*MinValue\s*=\s*(-?\d+)\s*$");
    Match max = Regex.Match(block.Groups["body"].Value, @"(?m)^\s*MaxValue\s*=\s*(-?\d+)\s*$");
    Check(min.Success && max.Success, $"DFM defines both bounds for {controlName}");
    return (int.Parse(min.Groups[1].Value), int.Parse(max.Groups[1].Value));
}

void CheckDfmMultiSelect(string controlName, ListBox list)
{
    var block = Regex.Match(dfm,
        $@"(?ms)^[ \t]*object {Regex.Escape(controlName)}: TListBox\s*\r?\n(?<body>.*?)(?=^[ \t]*end\s*$)");
    Check(block.Success && Regex.IsMatch(block.Groups["body"].Value, @"(?m)^\s*MultiSelect\s*=\s*True\s*$"),
        $"DFM enables multiselect for {controlName}");
    Check(list.SelectionMode == SelectionMode.MultiExtended,
        $"WinForms preserves extended multiselect for {controlName}");
}

static string ControlName(string key) => key switch
{
    "dwDummyWarrorAttackTime" => "EditDummyWarrorAttackTime",
    "dwDummyWizardAttackTime" => "EditDummyWizardAttackTime",
    "dwDummyTaoistAttackTime" => "EditDummyTaoistAttackTime",
    "dwDummyWarrorWalkTime" => "EditDummyWarrorWalkTime",
    "dwDummyWizardWalkTime" => "EditDummyWizardWalkTime",
    "dwDummyTaoistWalkTime" => "EditDummyTaoistWalkTime",
    "nDummyHPTime_Warrior" => "seDummyHPTime_Warrior",
    "nDummyHeroMPBase_DF" => "seDummyHeroMPBase_DF",
    "nDummyAddHPPercent" => "seDummyAddHPPercent",
    "nDummyAddMPPercent" => "seDummyAddMPPercent",
    _ => throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown control key")
};

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static T Field<T>(object target, string name) where T : class =>
    (T)(target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target)
        ?? throw new InvalidOperationException($"Missing field {name}"));

static void InvokePrivate(object target, string name) =>
    (target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException($"Missing method {name}"))
    .Invoke(target, null);

sealed class FakeEnvironment : IDummySettingsEnvironment, IDisposable
{
    public IDictionary<string, object> Config { get; } = new Dictionary<string, object>(StringComparer.Ordinal)
    {
        ["sDummyHomeMap"] = "CommittedMap",
        ["nDummyHomeX"] = 10,
        ["nDummyHomeY"] = 20,
        ["nDummyLogonTime"] = 10
    };
    public IList<string> DummyNames { get; } = new List<string> { "DummyA" };
    public IList<string> DisabledMoveMaps { get; } = new List<string>();
    public IList<string> NoAttackMonsters { get; } = new List<string>();
    public IReadOnlyList<DummyMap> Maps { get; } = [new("CommittedMap"), new("DraftMap")];
    public IReadOnlyList<DummyMonster> Monsters { get; } = [new("MonsterA")];
    public object SyncRoot { get; } = new();
    public List<DummySpawn> Queued { get; } = [];
    public Dictionary<(string Section, string Key), string> StringWrites { get; } = [];

    public bool MapExists(string mapName) => Maps.Any(map => map.Name == mapName);
    public bool IsCharacterOnline(string characterName) => false;
    public bool IsDummyLoginQueued(string characterName) => false;
    public void QueueDummyLogin(DummySpawn spawn) => Queued.Add(spawn);
    public void SaveDummyNameList() { }
    public void SaveDisabledMoveMaps() { }
    public void SaveNoAttackMonsters() { }
    public void WriteConfigBool(string section, string name, bool value) { }
    public void WriteConfigInteger(string section, string name, int value) { }
    public void WriteConfigString(string section, string name, string value) => StringWrites[(section, name)] = value;
    public void Dispose() { }
}
