using GameOfGeeM2.CSharp.M2Engine;

var defaults = DummyObjectConfiguration.Defaults;
Require(defaults.WarriorAttackTime == 1200 && defaults.WizardAttackTime == 1200 && defaults.TaoistAttackTime == 1200,
    "dummy attack timing defaults must match M2Share");
Require(defaults.WarriorWalkTime == 500 && defaults.WizardWalkTime == 500 && defaults.TaoistWalkTime == 500,
    "dummy walk timing defaults must match M2Share");
Require(defaults.MagicAttackRange == 7 && defaults.AttackSpeedDecreaseInterval == 30,
    "shared combat defaults must match M2Share");

var ini = new MemoryIni();
DummyObjectConfiguration loaded = DummyObjectConfiguration.Load(ini);
Require(loaded == defaults, "missing Setup keys should load the Delphi defaults");
Require(ini.Writes.Count == 8, "each missing value should be persisted once");
Require(ini.Values["Setup/DummyWarrorWalkTime"] == 500 &&
        ini.Values["Setup/DummyWarrorAttackTime"] == 1200 &&
        ini.Values["Setup/MagicAttackRage"] == 7 &&
        ini.Values["Setup/IncSpeedDecInterval"] == 30,
    "all legacy key spellings and defaults should be written");

ini = new MemoryIni();
ini.Values["Setup/DummyWarrorWalkTime"] = 275;
ini.Values["Setup/DummyWizardAttackTime"] = 850;
ini.Values["Setup/MagicAttackRage"] = 9;
ini.Values["Setup/IncSpeedDecInterval"] = 45;
loaded = DummyObjectConfiguration.Load(ini);
Require(loaded.WarriorWalkTime == 275 && loaded.WizardAttackTime == 850 &&
        loaded.MagicAttackRange == 9 && loaded.AttackSpeedDecreaseInterval == 45,
    "configured values must flow into the immutable runtime object");
Require(ini.Writes.Count == 4, "only missing values should be initialized");

ini = new MemoryIni();
ini.Values["Setup/DummyTaoistWalkTime"] = -4;
loaded = DummyObjectConfiguration.Load(ini);
Require(loaded.TaoistWalkTime == defaults.TaoistWalkTime &&
        ini.Values["Setup/DummyTaoistWalkTime"] == defaults.TaoistWalkTime,
    "negative timing values should be repaired to and persisted as the Delphi default");

string portRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../.."));
string delphi = File.ReadAllText(Path.Combine(portRoot, "..", "M2Engine", "M2Share.pas"));
foreach (string anchor in new[]
{
    "dwDummyWarrorAttackTime: 1200", "dwDummyWizardAttackTime: 1200", "dwDummyTaoistAttackTime: 1200",
    "dwDummyWarrorWalkTime: 500", "dwDummyWizardWalkTime: 500", "dwDummyTaoistWalkTime: 500",
    "nMagicAttackRage: 7", "dwIncSpeedDecInterval: 30",
    "Config.ReadInteger('Setup', 'DummyWarrorAttackTime'", "Config.ReadInteger('Setup', 'DummyTaoistWalkTime'",
    "Config.ReadInteger('Setup', 'MagicAttackRage'", "Config.ReadInteger('Setup', 'IncSpeedDecInterval'"
})
    Require(delphi.Contains(anchor, StringComparison.Ordinal), $"M2Share source anchor not found: {anchor}");

Console.WriteLine("DummyObject configuration checks passed.");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class MemoryIni : IDummyObjectConfigurationIni
{
    public Dictionary<string, int> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<(string Section, string Key, int Value)> Writes { get; } = [];

    public int ReadInteger(string section, string key, int defaultValue) =>
        Values.TryGetValue(section + "/" + key, out int value) ? value : defaultValue;

    public void WriteInteger(string section, string key, int value)
    {
        Writes.Add((section, key, value));
        Values[section + "/" + key] = value;
    }
}
