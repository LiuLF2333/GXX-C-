namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Values map to TCustomAttackPowerCalc in Grobal2.pas. The source enum is
/// zero-based: DC, MC, SC, FromJob.
/// </summary>
public enum CustomMonsterAttackPowerCalculation
{
    Physical = 0,
    Magic = 1,
    Taoist = 2,
    FromJob = 3
}

/// <summary>Attack min/max pairs corresponding to m_WAbil DC, MC and SC fields.</summary>
public readonly record struct CustomMonsterAttackStats(
    int DcMin,
    int DcMax,
    int McMin,
    int McMax,
    int ScMin,
    int ScMax);

/// <summary>
/// Required access to live attack configuration, current ability values and
/// TBaseObject's battle-power calculation. The host owns randomized luck,
/// power-item, inner-power, and other battle-state effects; this policy does
/// not invent defaults for them.
/// </summary>
public interface ICustomMonsterAttackPowerHost
{
    IReadOnlyList<CustomMonsterAttackPowerCalculation> AttackPowerCalculations { get; }
    CustomMonsterAttackStats AttackStats { get; }

    /// <summary>
    /// Implements the inherited TBaseObject.GetAttackPower(basePower, range)
    /// including current battle state. The requested range is at least one.
    /// </summary>
    int GetAttackPower(int basePower, int range);
}

/// <summary>
/// The attack-index and power-selection portion of ObjCustomMon.pas. The
/// original server config is a fixed six-slot array, so index validity is
/// 0..5. Invalid indices use DC stats. Valid FromJob (and unknown enum values)
/// also fall through the Delphi case's else branch to DC stats.
/// </summary>
public static class CustomMonsterAttackPolicy
{
    public const int AttackConfigurationCount = 6;

    public static bool CheckValidAttackIndex(int attackIndex) =>
        attackIndex >= 0 && attackIndex <= AttackConfigurationCount - 1;

    public static int GetAttackPower(int attackIndex, ICustomMonsterAttackPowerHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        var stats = host.AttackStats;
        CustomMonsterAttackPowerCalculation calculation = CustomMonsterAttackPowerCalculation.Physical;
        if (CheckValidAttackIndex(attackIndex))
        {
            IReadOnlyList<CustomMonsterAttackPowerCalculation> table =
                host.AttackPowerCalculations ?? throw new InvalidOperationException("The attack calculation table is required.");
            if (table.Count < AttackConfigurationCount)
                throw new InvalidOperationException($"The source attack calculation table must contain {AttackConfigurationCount} entries.");
            calculation = table[attackIndex];
        }

        (int minimum, int maximum) = calculation switch
        {
            CustomMonsterAttackPowerCalculation.Magic => (stats.McMin, stats.McMax),
            CustomMonsterAttackPowerCalculation.Taoist => (stats.ScMin, stats.ScMax),
            _ => (stats.DcMin, stats.DcMax)
        };

        // Delphi Integer arithmetic is unchecked in this unit. Keeping the
        // subtraction unchecked preserves wrapped boundary values before Max.
        int span = Math.Max(unchecked(maximum - minimum), 1);
        return host.GetAttackPower(minimum, span);
    }
}
