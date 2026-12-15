using System.Numerics;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Host state needed by TBaseObject.CanCloseDefense and DamageReboundPower.
/// NextRandom must match Delphi Random(UpperBound), producing an integer in [0, UpperBound).
/// </summary>
public interface IDefenseDamageRuntime
{
    bool CloseDefenseUseScale { get; }
    int DefenseIgnorePercent { get; }
    bool ReboundUseScale { get; }
    int ReboundPercent { get; }
    uint DamageReboundRate { get; }
    int NextRandom(int exclusiveUpperBound);
}

/// <summary>
/// Deterministic defense-ignore and rebound formulas recovered from M2Engine/ObjBase.pas.
/// This is a separable behavior slice; it does not claim to port the rest of TBaseObject.
/// </summary>
public static class DefenseDamage
{
    private const int RandomPercentRange = 100;
    private const int DelphiMaxInteger = int.MaxValue;

    /// <summary>
    /// Scale mode ignores defense only at 100% or higher. Chance mode uses Delphi's inclusive
    /// test Random(100) &lt;= percent, and does not draw when percent is non-positive.
    /// </summary>
    public static bool CanCloseDefense(IDefenseDamageRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);

        int percent = runtime.DefenseIgnorePercent;
        if (runtime.CloseDefenseUseScale)
            return percent >= 100;

        return percent > 0 && runtime.NextRandom(RandomPercentRange) <= percent;
    }

    /// <summary>
    /// Computes rebound damage while preserving the source's two modes:
    /// scale mode uses the ability percentage as both trigger and multiplier; chance mode uses
    /// that ability value for an inclusive random trigger, then the configured fixed rate.
    /// </summary>
    public static int DamageReboundPower(IDefenseDamageRuntime runtime, int power)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        if (power <= 0)
            return 0;

        int abilityPercent = runtime.ReboundPercent;
        bool rebound;
        if (runtime.ReboundUseScale)
        {
            rebound = abilityPercent > 0;
        }
        else
        {
            rebound = abilityPercent > 0 && runtime.NextRandom(RandomPercentRange) <= abilityPercent;
        }

        if (!rebound)
            return 0;

        BigInteger rate = runtime.ReboundUseScale
            ? new BigInteger(abilityPercent)
            : new BigInteger(runtime.DamageReboundRate);

        // Round(nPower / 100 * rate) in the Delphi source is a nearest-even Round. Use the exact
        // rational product so large integer inputs do not change around a midpoint due to binary
        // floating-point precision. The product is non-negative after the branch above.
        BigInteger rounded = RoundNearestEven((BigInteger)power * rate, RandomPercentRange);

        // ObjBase explicitly casts the rounded value to LongWord before Min(..., High(Integer)).
        // Delphi's unchecked integer cast retains the low 32 bits; preserve that edge behavior.
        BigInteger longWordValue = rounded & uint.MaxValue;
        return (int)BigInteger.Min(longWordValue, DelphiMaxInteger);
    }

    private static BigInteger RoundNearestEven(BigInteger numerator, int denominator)
    {
        BigInteger quotient = BigInteger.DivRem(numerator, denominator, out BigInteger remainder);
        int comparison = (remainder * 2).CompareTo(denominator);
        if (comparison > 0 || (comparison == 0 && !quotient.IsEven))
            quotient++;
        return quotient;
    }
}
