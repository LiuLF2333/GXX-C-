using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ItmUnit.pas"));
string share = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Share.pas"));
string grobal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Grobal2.pas"));
string serverConfig = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Server.cfg"));
Check(pas.Contains("V := LongWord(10) + UserItem.btValue[6]", StringComparison.Ordinal) &&
      pas.Contains("V := LongWord(10) + Abs(Mac2)", StringComparison.Ordinal),
    "Delphi explicitly promotes MAC2 adjustments to unsigned arithmetic");
Check(share.Contains("ItemNewAbil: array [0 .. 24] of array [0 .. 25", StringComparison.Ordinal) &&
      grobal.Contains("btNewValue: array [0 .. 30 - 1] of Word", StringComparison.Ordinal),
    "Delphi item-ability settings cover 25 locations and narrow new values to Word");
Check(serverConfig.Contains("-$Q-", StringComparison.Ordinal) && serverConfig.Contains("-$R-", StringComparison.Ordinal),
    "the M2Server Delphi build disables overflow and range checks");

var host = new FakeHost();
var settings = new FakeSettings();
var random = new AlwaysZeroRandom();
var unit = new TItemUnit(settings, host, random);

var zeroMac2 = new ItemUpgradeData();
zeroMac2.Values[6] = int.MaxValue;
var zeroMac2Standard = new StandardItemData { StdMode = 5, Mac2 = 0 };
unit.GetItemAddValue(zeroMac2, zeroMac2Standard);
Check(zeroMac2Standard.Mac2 == int.MaxValue,
    "MAC2 plus a large positive item value uses Delphi LongWord addition and the signed-int cap");

var underflowMac2 = new ItemUpgradeData();
underflowMac2.Values[6] = 1;
var underflowStandard = new StandardItemData { StdMode = 5, Mac2 = int.MinValue + 1 };
unit.GetItemAddValue(underflowMac2, underflowStandard);
Check(underflowStandard.Mac2 == int.MaxValue,
    "unchecked subtraction and absolute-value promotion preserve the Delphi Int32.MinValue boundary");

var smallNegative = new ItemUpgradeData();
smallNegative.Values[6] = 4;
var smallNegativeStandard = new StandardItemData { StdMode = 5, Mac2 = 3 };
unit.GetItemAddValue(smallNegative, smallNegativeStandard);
Check(smallNegativeStandard.Mac2 == 11,
    "negative MAC2 after a small reduction is converted back using the source's ten-point baseline");

var newAbility = new ItemUpgradeData();
unit.ItemNewAbilRandomUpgrade(newAbility, 0);
Check(newAbility.NewValues[0] == 1,
    "new-affix values narrow to the Delphi Word field under a checked C# build");

var outOfRangeAbility = new ItemUpgradeData();
unit.ItemNewAbilRandomUpgrade(outOfRangeAbility, 25);
Check(outOfRangeAbility.NewValues.All(value => value == 0),
    "ability locations outside Delphi's 0..24 configuration range are ignored");
Check(host.OverlapChecks == 3 && host.EffectApplications == 0,
    "post-projection overlap handling runs once per stat projection");

Console.WriteLine("ItmUnit Delphi unchecked arithmetic checks passed.");

sealed class AlwaysZeroRandom : IItemUpgradeRandom
{
    public int Calls { get; private set; }
    public int Next(int range)
    {
        Calls++;
        return 0;
    }
}

sealed class FakeSettings : IItemUpgradeSettings
{
    public int GetInteger(string key, int defaultValue = 0) => defaultValue;
    public bool GetNewAbility(int where, int index) => index == 25;
    public int NewAbilityAddRate(int where) => 1;
    public int NewAbilityValueRate(int where) => 1;
    public int NewAbilityMaxLimit(int where, bool attackDamage) => 65537;
}

sealed class FakeHost : IItemUpgradeHost
{
    public int OverlapChecks { get; private set; }
    public int EffectApplications { get; private set; }
    public bool IsOverlapItem(StandardItemData item) { OverlapChecks++; return false; }
    public int GetOverlapItemWeight(StandardItemData item, int durability) => throw new InvalidOperationException();
    public void ApplyItemEffect(ushort effect, StandardItemData item) => EffectApplications++;
}
