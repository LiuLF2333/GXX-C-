namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// The three <c>TAbility.NewValue</c> entries consumed by ObjBase.NewAbilPower.
/// Delphi stores each entry as LongWord; keeping them unsigned preserves the source range.
/// </summary>
public readonly record struct AbilityPowerRates(
    uint ElementDamageIncreasePercent,
    uint PhysicalDamageAbsorbPercent,
    uint MagicDamageReductionPercent)
{
    public uint ForAbilityType(byte abilityType) => abilityType switch
    {
        1 => ElementDamageIncreasePercent,
        2 => PhysicalDamageAbsorbPercent,
        3 => MagicDamageReductionPercent,
        _ => 0
    };
}

/// <summary>
/// Pure policy extracted from <c>M2Engine/ObjBase.pas:TBaseObject.NewAbilPower</c>.
/// The object supplies its ability rates explicitly; this slice does not own a game object,
/// configuration singleton, random source, or mutable shared state.
/// </summary>
public static class AbilityPowerPolicy
{
    public const byte ElementAttack = 1;
    public const byte PhysicalAbsorb = 2;
    public const byte MagicReduction = 3;

    /// <summary>
    /// Applies the active ability percentage to an attack value. Type 1 adds damage and
    /// saturates at <see cref="int.MaxValue"/>; types 2 and 3 subtract damage and floor at 0.
    /// Non-positive power, non-positive rates, and types outside 1..3 leave power unchanged.
    /// </summary>
    public static int Apply(byte abilityType, int power, AbilityPowerRates rates)
    {
        uint percent = rates.ForAbilityType(abilityType);
        if (abilityType is < ElementAttack or > MagicReduction || power <= 0 || percent == 0)
            return power;

        long rounded = RoundPercentToEven(power, percent);
        if (abilityType == ElementAttack)
            return (int)Math.Min((long)power + rounded, int.MaxValue);

        return (int)Math.Max((long)power - rounded, 0L);
    }

    /// <summary>
    /// Equivalent to Delphi Round(nPower / 100 * NewValue): compute the exact rational
    /// numerator in a signed 64-bit value, then round midpoint ties to even. The largest
    /// possible product (Int32.MaxValue * UInt32.MaxValue) still fits Int64.
    /// </summary>
    private static long RoundPercentToEven(int power, uint percent)
    {
        long numerator = (long)power * percent;
        long quotient = numerator / 100;
        long remainder = numerator % 100;
        if (remainder > 50 || (remainder == 50 && (quotient & 1) != 0))
            quotient++;
        return quotient;
    }
}
