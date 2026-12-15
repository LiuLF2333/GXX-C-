using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

Assert(!CustomMonsterAttackPolicy.CheckValidAttackIndex(int.MinValue), "int minimum invalid");
Assert(!CustomMonsterAttackPolicy.CheckValidAttackIndex(-1), "negative attack index invalid");
for (int index = 0; index < CustomMonsterAttackPolicy.AttackConfigurationCount; index++)
    Assert(CustomMonsterAttackPolicy.CheckValidAttackIndex(index), $"attack index {index} is valid");
Assert(!CustomMonsterAttackPolicy.CheckValidAttackIndex(6), "one past last attack index invalid");
Assert(!CustomMonsterAttackPolicy.CheckValidAttackIndex(int.MaxValue), "int maximum invalid");

var host = new Host
{
    AttackStats = new CustomMonsterAttackStats(
        DcMin: 10, DcMax: 15,
        McMin: 20, McMax: 31,
        ScMin: 30, ScMax: 30),
    AttackPowerCalculations =
    [
        CustomMonsterAttackPowerCalculation.Physical,
        CustomMonsterAttackPowerCalculation.Magic,
        CustomMonsterAttackPowerCalculation.Taoist,
        CustomMonsterAttackPowerCalculation.FromJob,
        (CustomMonsterAttackPowerCalculation)99,
        CustomMonsterAttackPowerCalculation.Taoist
    ]
};

AssertPower(host, 0, 10, 5, "DC selection");
AssertPower(host, 1, 20, 11, "MC selection");
AssertPower(host, 2, 30, 1, "SC equal-bound minimum span");
AssertPower(host, 3, 10, 5, "FromJob follows Delphi case else to DC");
AssertPower(host, 4, 10, 5, "unknown enum follows Delphi case else to DC");
AssertPower(host, 5, 30, 1, "last slot inclusive");
AssertPower(host, -1, 10, 5, "negative index falls back to DC without table access");
AssertPower(host, 6, 10, 5, "out-of-range index falls back to DC without table access");

host.AttackStats = new CustomMonsterAttackStats(
    DcMin: 100, DcMax: 1,
    McMin: -10, McMax: -20,
    ScMin: int.MinValue, ScMax: int.MaxValue);
AssertPower(host, 0, 100, 1, "descending DC bounds clamp span to one");
AssertPower(host, 1, -10, 1, "descending MC bounds clamp span to one");
AssertPower(host, 2, int.MinValue, 1, "extreme SC difference wraps unchecked then clamps to one");

bool rejectedShortTable = false;
host.AttackPowerCalculations = [CustomMonsterAttackPowerCalculation.Magic];
try
{
    CustomMonsterAttackPolicy.GetAttackPower(0, host);
}
catch (InvalidOperationException)
{
    rejectedShortTable = true;
}
Assert(rejectedShortTable, "incomplete required host table is rejected");

Console.WriteLine("Custom monster attack policy checks passed.");

static void AssertPower(Host host, int attackIndex, int basePower, int range, string description)
{
    host.LastCall = null;
    int result = CustomMonsterAttackPolicy.GetAttackPower(attackIndex, host);
    if (host.LastCall is not { } call || call.BasePower != basePower || call.Range != range)
        throw new InvalidOperationException($"Failed: {description} forwards exact base/range; expected=({basePower},{range}) actual={host.LastCall}");
    Assert(result == host.BattleResult, description + " returns battle host result unchanged");
}

static void Assert(bool condition, string description)
{
    if (!condition)
        throw new InvalidOperationException("Failed: " + description);
}

sealed class Host : ICustomMonsterAttackPowerHost
{
    public IReadOnlyList<CustomMonsterAttackPowerCalculation> AttackPowerCalculations { get; set; } = Array.Empty<CustomMonsterAttackPowerCalculation>();
    public CustomMonsterAttackStats AttackStats { get; set; }
    public int BattleResult { get; set; } = 777;
    public (int BasePower, int Range)? LastCall { get; set; }

    public int GetAttackPower(int basePower, int range)
    {
        LastCall = (basePower, range);
        return BattleResult;
    }
}
