namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Snapshot of fields read by TPlayObject.WinExpNG.</summary>
public readonly record struct NgExperiencePlayerState(
    bool IsTrainingInternal,
    bool ExperienceComesFromHero,
    ushort InternalLevel,
    int KillMonsterExperienceMultiple,
    int KillMonsterExperienceRate,
    int SuiteExperienceMultiple,
    bool MapExperienceRateEnabled,
    int MapExperienceRate,
    bool HasExperienceItemBonus,
    double ExperienceItemRate);

/// <summary>Configuration values read in the recovered NG award formula.</summary>
public readonly record struct NgExperienceConfig(
    uint SystemKillMonsterExperienceMultiple,
    int InternalKillMonsterExperienceRate,
    int HighLevelExperience);

/// <summary>
/// Required engine boundaries: the NG maximum-level threshold used by the high-level
/// award replacement and the existing GetExpNG path that owns progression and side effects.
/// </summary>
public sealed class NgExperienceHost
{
    public required uint MaximumInternalLevel { get; init; }
    public required Action<uint> DispatchGetExpNG { get; init; }
}

/// <summary>Intermediate and final values from one WinExpNG calculation.</summary>
public readonly record struct NgExperienceAward(
    uint InputAmount,
    uint BeforeInternalRate,
    uint AfterInternalRate,
    uint AwardedAmount);

/// <summary>
/// Exact isolated arithmetic path for TPlayObject.WinExpNG. It preserves the source order,
/// unsigned LongWord multiplication wrap, Delphi nearest-even Round behavior, absolute value
/// of the internal-rate result, internal-level cap, and the final GetExpNG dispatch.
/// GetExpNG/IncExpNG progression remains owned by that host callback.
/// </summary>
public static class NgExperiencePolicy
{
    public static NgExperienceAward? Award(
        NgExperiencePlayerState player,
        NgExperienceConfig config,
        uint inputAmount,
        NgExperienceHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(host.DispatchGetExpNG);

        if (inputAmount == 0 || !player.IsTrainingInternal)
            return null;

        uint amount = unchecked(config.SystemKillMonsterExperienceMultiple * inputAmount);
        amount = unchecked((uint)player.KillMonsterExperienceMultiple * amount);

        if (player.KillMonsterExperienceRate > 0)
        {
            int rate = player.SuiteExperienceMultiple > 0 &&
                       player.SuiteExperienceMultiple > player.KillMonsterExperienceRate
                ? player.SuiteExperienceMultiple
                : player.KillMonsterExperienceRate;
            amount = ScaleRounded(amount, rate / 100.0);
        }
        else if (player.SuiteExperienceMultiple > 0)
        {
            amount = ScaleRounded(amount, player.SuiteExperienceMultiple / 100.0);
        }

        if (player.MapExperienceRateEnabled)
            amount = ScaleRounded(amount, player.MapExperienceRate / 100.0);

        if (player.HasExperienceItemBonus)
            amount = ScaleRounded(amount, player.ExperienceItemRate);

        uint beforeInternalRate = amount;
        long internalRateResult = RoundToInt64((double)amount * config.InternalKillMonsterExperienceRate / 100.0);
        amount = unchecked((uint)Math.Abs(internalRateResult));
        uint afterInternalRate = amount;

        if (!player.ExperienceComesFromHero && player.InternalLevel >= host.MaximumInternalLevel)
            amount = (uint)Math.Max(config.HighLevelExperience, 0);

        // WinExpNG calls GetExpNG for positive input even if rates reduce the award to zero.
        host.DispatchGetExpNG(amount);
        return new NgExperienceAward(inputAmount, beforeInternalRate, afterInternalRate, amount);
    }

    private static uint ScaleRounded(uint amount, double multiplier) =>
        unchecked((uint)RoundToInt64(multiplier * amount));

    private static long RoundToInt64(double value)
    {
        if (!double.IsFinite(value))
            throw new ArithmeticException("WinExpNG rate produced a non-finite value.");
        double rounded = Math.Round(value, MidpointRounding.ToEven);
        if (rounded < long.MinValue || rounded > long.MaxValue)
            throw new OverflowException("WinExpNG rounded value exceeds Delphi Round's Int64 result range.");
        return (long)rounded;
    }
}
