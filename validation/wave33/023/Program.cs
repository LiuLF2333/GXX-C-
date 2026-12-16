using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uCustomHeroMagic.pas"));
Check(source.Contains("IniFile.WriteInteger(SectionName, 'TargetHPCheckType', Integer(HeroMagic.Condition.TargetHPCheck.CompareType))", StringComparison.Ordinal),
    "Delphi writes target HP compare type first");
Check(source.Contains("IniFile.WriteInteger(SectionName, 'TargetHPCheckType', HeroMagic.Condition.TargetHPCheck.CompareValue)", StringComparison.Ordinal),
    "Delphi writes the target HP value to the same key afterward");
Check(source.Contains("TargetHPCheckValue', 0", StringComparison.Ordinal),
    "Delphi loader reads target HP value from its separate key");

var host = new HeroMagicHost();
var manager = new CustomHeroMagicManager(host);
var definition = manager.Add();
definition.MagicId = 700;
definition.MagicType = UCustomHeroMagicType.WizardAttack;
definition.Checked = true;
definition.IsCustomMagic = true;
definition.UseRate = 9;
definition.AttackRange = 6;
definition.AttackTarget = HeroMagicAttackTarget.Partner;
definition.Condition.HeroHpCheck.Checked = true;
definition.Condition.HeroHpCheck.CompareValue = 0xF1234567;
definition.Condition.TargetHpCheck.CompareType = UCustomHeroHpCompareType.Percentage;
definition.Condition.TargetHpCheck.CompareValue = 83;

manager.SaveToFile();
Check(!manager.IsChanged && !definition.IsChanged, "SaveToFile resets manager and record change flags");
Check(host.Ini.ReadInteger("Setup", "MagicCount", -1) == 1, "SaveToFile writes the current item count");
Check(host.Ini.ReadInteger("HeroMagic1", "TargetHPCheckType", -1) == 83,
    "duplicate Delphi key resolves to the later CompareValue write");
Check(host.Ini.ReadInteger("HeroMagic1", "TargetHPCheckValue", 0) == 0,
    "legacy save does not create the key that the loader reads");
Check(host.Ini.ReadInteger("HeroMagic1", "HeroHPCheckValue", 0) == unchecked((int)0xF1234567),
    "unsigned comparison values are stored through signed 32-bit INI values");

var loaded = new CustomHeroMagicManager(host);
loaded.LoadFromFile();
Check(loaded.Count == 1, "load retains the recognized custom skill");
var loadedDefinition = loaded[0]!;
Check(loadedDefinition.MagicId == 700 && loadedDefinition.MagicType == UCustomHeroMagicType.WizardAttack,
    "load restores the persisted identity and enum ordinal");
Check(loadedDefinition.Condition.HeroHpCheck.CompareValue == 0xF1234567,
    "unsigned comparison value survives the signed INI representation");
Check((int)loadedDefinition.Condition.TargetHpCheck.CompareType == 83 &&
      loadedDefinition.Condition.TargetHpCheck.CompareValue == 0,
    "load reproduces the source's duplicate-key round-trip defect");

var standard = new CustomHeroMagicManager(host);
var defaultDefinition = standard.AddDefaultMagic(UCustomHeroMagicType.WarriorAttack, 701, 10, 2);
Check(defaultDefinition is not null && defaultDefinition.Checked && defaultDefinition.UseRate == 10,
    "AddDefaultMagic inserts recognized standard skills");
defaultDefinition!.UseRate = 99;
var updated = standard.AddDefaultMagic(UCustomHeroMagicType.WarriorAttack, 701, 20, 4, HeroMagicAttackTarget.Self);
Check(ReferenceEquals(defaultDefinition, updated) && updated!.UseRate == 99 && updated.AttackRange == 4,
    "AddDefaultMagic retains an existing use rate while updating range and target");

Console.WriteLine("Custom hero magic manager persistence checks passed.");

sealed class HeroMagicHost : ICustomHeroMagicHost
{
    public MemoryIni Ini { get; } = new();
    public string EnvironmentDirectory => "X:\\Env\\";
    public bool FileExists(string path) => Ini.Exists;
    public bool DirectoryExists(string path) => true;
    public void CreateDirectory(string path) { }
    public IHeroMagicIniFile OpenIni(string path) { Ini.Exists = true; return Ini; }
    public bool IsCustomMagic(int magicId) => magicId == 700;
    public bool HasCustomHeroMagic(int magicId) => magicId == 700;
    public bool HasStandardHeroMagic(int magicId) => magicId == 701;
}

sealed class MemoryIni : IHeroMagicIniFile
{
    private readonly Dictionary<(string Section, string Key), int> _integers = new();
    private readonly Dictionary<(string Section, string Key), bool> _booleans = new();
    public bool Exists { get; set; }
    public int ReadInteger(string section, string key, int defaultValue) =>
        _integers.TryGetValue((section, key), out int value) ? value : defaultValue;
    public bool ReadBoolean(string section, string key, bool defaultValue) =>
        _booleans.TryGetValue((section, key), out bool value) ? value : defaultValue;
    public void WriteInteger(string section, string key, int value) => _integers[(section, key)] = value;
    public void WriteBoolean(string section, string key, bool value) => _booleans[(section, key)] = value;
    public void Dispose() { }
}
