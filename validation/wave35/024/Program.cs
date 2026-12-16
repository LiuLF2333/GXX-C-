using System.Globalization;
using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static string MapType(string value) => value switch
{
    "mtWarrAttack" => nameof(UCustomHeroMagicType.WarriorAttack),
    "mtWizardAttack" => nameof(UCustomHeroMagicType.WizardAttack),
    "mtTaosAttack" => nameof(UCustomHeroMagicType.TaoistAttack),
    _ => throw new InvalidOperationException($"Unexpected Delphi magic type {value}")
};

static string MapTarget(string value) => value switch
{
    "matEnemy" => nameof(HeroMagicAttackTarget.Enemy),
    "matSelf" => nameof(HeroMagicAttackTarget.Self),
    "matMaster" => nameof(HeroMagicAttackTarget.Master),
    "matPartner" => nameof(HeroMagicAttackTarget.Partner),
    _ => throw new InvalidOperationException($"Unexpected Delphi target {value}")
};

static (int Id, int Rate, int Range, string Target) ParseDelphiTuple(Match match) =>
    (int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture),
     int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture),
     match.Groups[4].Success ? int.Parse(match.Groups[4].Value, CultureInfo.InvariantCulture) : 1,
     match.Groups[5].Success ? match.Groups[5].Value : "matEnemy");

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uCustomHeroMagic.pas"));
string csharp = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uCustomHeroMagic.cs"));
var pasCalls = Regex.Matches(pas,
    @"AddDefMagic\((mt\w+),\s*(\d+),\s*(\d+)(?:,\s*(\d+))?(?:,\s*(mat\w+))?\)");
var csharpBlocks = Regex.Matches(csharp,
    @"AddDefaults\(UCustomHeroMagicType\.(\w+),([\s\S]*?)\);", RegexOptions.CultureInvariant);
Check(pasCalls.Count == 69, "the Delphi source has the expected 69 default-skill declarations");

var expected = new List<(string Type, int Id, int Rate, int Range, string Target)>();
foreach (Match call in pasCalls)
{
    var tuple = ParseDelphiTuple(call);
    expected.Add((MapType(call.Groups[1].Value), tuple.Id, tuple.Rate, tuple.Range, MapTarget(tuple.Target)));
}

var staged = new List<(string Type, int Id, int Rate, int Range, string Target)>();
foreach (Match block in csharpBlocks)
{
    string type = block.Groups[1].Value;
    foreach (Match item in Regex.Matches(block.Groups[2].Value,
                 @"\((\d+),\s*(\d+),\s*(\d+),\s*HeroMagicAttackTarget\.(\w+)\)", RegexOptions.CultureInvariant))
    {
        staged.Add((type,
            int.Parse(item.Groups[1].Value, CultureInfo.InvariantCulture),
            int.Parse(item.Groups[2].Value, CultureInfo.InvariantCulture),
            int.Parse(item.Groups[3].Value, CultureInfo.InvariantCulture),
            item.Groups[4].Value));
    }
}
Check(expected.SequenceEqual(staged), "all default-skill types, IDs, rates, ranges, targets, and ordering match Delphi");

var defaultHost = new HeroMagicHost();
var defaults = new CustomHeroMagicManager(defaultHost);
defaults.LoadFromFile();
Check(defaults.Count == expected.Count, "available default skills are inserted exactly once");
for (int i = 0; i < expected.Count; i++)
{
    var e = expected[i];
    HeroMagicDefinition actual = defaults[i]!;
    Check(actual.MagicType.ToString() == e.Type && actual.MagicId == e.Id && actual.UseRate == e.Rate &&
          actual.AttackRange == e.Range && actual.AttackTarget.ToString() == e.Target && actual.Checked &&
          !actual.IsCustomMagic && !actual.IsChanged,
        $"default entry {i} materializes with the Delphi identity and initialized flags");
}

var manager = new CustomHeroMagicManager(defaultHost);
HeroMagicDefinition first = manager.Add();
Check(manager.Count == 1 && ReferenceEquals(manager[0], first) && manager[-1] is null && manager[1] is null,
    "Add, Count and indexed access preserve mutable reference identity and nil bounds");
Check(!first.Checked && !first.IsChanged && first.MagicType == 0 && first.MagicId == 0 &&
      !first.IsCustomMagic && first.UseRate == 0 && first.AttackRange == 0 && first.AttackTarget == 0 &&
      !first.Condition.HeroLevelCheck.Checked && first.Condition.HeroLevelCheck.CompareValue == 0 &&
      !first.Condition.HeroHpCheck.Checked && first.Condition.HeroHpCheck.CompareValue == 0 &&
      !first.Condition.TargetStatusCheck.Poisoning && !first.Condition.FriendCountCheck.Checked &&
      first.Condition.FriendCountCheck.CheckRange == 0 && !first.Condition.StraightLineCheck,
    "Add initializes the exposed record and nested condition values to the zero-filled Delphi defaults");

first.MagicType = UCustomHeroMagicType.WizardAttack;
first.MagicId = 777;
HeroMagicDefinition second = manager.Add();
second.MagicType = first.MagicType;
second.MagicId = first.MagicId;
Check(ReferenceEquals(manager.FindMagic(first.MagicType, first.MagicId), first),
    "FindMagic returns the first matching mutable record");
Check(!manager.Remove(new HeroMagicDefinition()) && manager.Remove(first) && ReferenceEquals(manager[0], second),
    "Remove uses object identity and removes only the requested list entry");
manager.Clear();
Check(manager.Count == 0 && manager.FindMagic(UCustomHeroMagicType.WizardAttack, 777) is null && !manager.IsChanged,
    "Clear empties the list without inventing a changed flag");

var loadHost = new HeroMagicHost(withPersistedCustomMagic: true);
var repeatLoad = new CustomHeroMagicManager(loadHost);
repeatLoad.LoadFromFile();
repeatLoad.LoadFromFile();
Check(repeatLoad.Count == expected.Count + 2 && repeatLoad[0]!.MagicId == 900 &&
      repeatLoad[1]!.MagicId == 208 && repeatLoad[expected.Count + 1]!.MagicId == 900,
    "repeated LoadFromFile appends recognized custom entries while default entries remain deduplicated");

Console.WriteLine("Custom hero magic defaults and collection checks passed.");

sealed class HeroMagicHost(bool withPersistedCustomMagic = false) : ICustomHeroMagicHost
{
    private readonly MemoryIni _ini = new(withPersistedCustomMagic);
    public string EnvironmentDirectory => "X:\\Env\\";
    public bool FileExists(string path) => withPersistedCustomMagic;
    public bool DirectoryExists(string path) => true;
    public void CreateDirectory(string path) => throw new InvalidOperationException("The fixture directory already exists.");
    public IHeroMagicIniFile OpenIni(string path) => _ini;
    public bool IsCustomMagic(int magicId) => magicId == 900;
    public bool HasCustomHeroMagic(int magicId) => magicId == 900;
    public bool HasStandardHeroMagic(int magicId) => true;
}

sealed class MemoryIni(bool withPersistedCustomMagic) : IHeroMagicIniFile
{
    public int ReadInteger(string section, string key, int defaultValue) =>
        withPersistedCustomMagic
            ? (section, key) switch
            {
                ("Setup", "MagicCount") => 1,
                ("HeroMagic1", "MagicID") => 900,
                ("HeroMagic1", "MagicType") => 2,
                _ => defaultValue
            }
            : defaultValue;
    public bool ReadBoolean(string section, string key, bool defaultValue) => defaultValue;
    public void WriteInteger(string section, string key, int value) { }
    public void WriteBoolean(string section, string key, bool value) { }
    public void Dispose() { }
}
