namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Snapshot of TPlayObject state read by ObjPlayer.pas WinExp.</summary>
public readonly record struct WinExperiencePlayerState(
    uint Level,
    bool ExperienceComesFromHero,
    int KillMonsterExperienceMultiple,
    int KillMonsterExperienceRate,
    int SuiteExperienceMultiple,
    bool MapExperienceRateEnabled,
    int MapExperienceRate,
    bool HasExperienceItemBonus,
    double ExperienceItemRate);

/// <summary>WinExp configuration values read from g_Config.</summary>
public readonly record struct WinExperienceConfig(
    uint SystemKillMonsterExperienceMultiple,
    int HighLevel,
    int HighLevelExperience,
    uint MaximumLevelWithCustomRate = 1000);

/// <summary>The arithmetic result handed to the existing GetExp path.</summary>
public readonly record struct WinExperienceAward(uint InputAmount, uint ScaledAmount, uint AwardedAmount);

/// <summary>
/// Required engine-owned operations used by the recovered WinExp path. The level-rate lookup
/// corresponds to g_Config.LevelExpRates[level] in TBaseObject.GetLevelExpRate; DispatchGetExp
/// must connect to the host's existing GetExp implementation, which owns progression and
/// notification/state changes.
/// </summary>
public sealed class WinExperienceHost
{
    public required Func<uint, uint> ReadLevelExperienceRate { get; init; }
    public required Action<uint> DispatchGetExp { get; init; }
}

/// <summary>
/// Recovered TPlayObject.WinExp arithmetic, including the separate per-level multiplier from
/// TBaseObject.GetLevelExpRate which is absent from the current ObjPlayer.cs WinExp path.
/// Operations are ordered like Delphi, LongWord products wrap modulo 2^32, and Round uses
/// Delphi's nearest-even behavior. Exceptions from required host operations propagate unchanged.
/// </summary>
public static class WinExperience
{
    public static WinExperienceAward? Award(
        WinExperiencePlayerState player,
        WinExperienceConfig config,
        uint inputAmount,
        WinExperienceHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        Func<uint, uint> readRate = host.ReadLevelExperienceRate
            ?? throw new ArgumentException("A level-rate lookup is required.", nameof(host));
        Action<uint> dispatch = host.DispatchGetExp
            ?? throw new ArgumentException("A GetExp dispatch is required.", nameof(host));

        if (inputAmount == 0) return null;

        uint amount = unchecked(config.SystemKillMonsterExperienceMultiple * inputAmount);
        amount = unchecked((uint)player.KillMonsterExperienceMultiple * amount);

        if (player.KillMonsterExperienceRate > 0)
        {
            int rate = player.SuiteExperienceMultiple > 0 &&
                       player.SuiteExperienceMultiple > player.KillMonsterExperienceRate
                ? player.SuiteExperienceMultiple
                : player.KillMonsterExperienceRate;
            amount = ScalePercent(amount, rate);
        }
        else if (player.SuiteExperienceMultiple > 0)
        {
            amount = ScalePercent(amount, player.SuiteExperienceMultiple);
        }

        if (player.MapExperienceRateEnabled)
            amount = ScalePercent(amount, player.MapExperienceRate);

        if (player.HasExperienceItemBonus)
            amount = RoundToLongWord(player.ExperienceItemRate * amount);

        if (!player.ExperienceComesFromHero && player.Level >= config.HighLevel)
            amount = (uint)Math.Max(config.HighLevelExperience, 0);

        uint scaledAmount = amount;
        if (player.Level > 0 && player.Level < config.MaximumLevelWithCustomRate && amount > 0)
        {
            uint levelRate = readRate(player.Level);
            if (levelRate > 0)
                amount = RoundToLongWord(amount / 100.0 * levelRate);
        }

        // TPlayObject.WinExp always calls GetExp after the conversion, even if a positive
        // input rounds down to zero during one of the rate stages.
        dispatch(amount);
        return new WinExperienceAward(inputAmount, scaledAmount, amount);
    }

    private static uint ScalePercent(uint amount, int percentage) =>
        RoundToLongWord(percentage / 100.0 * amount);

    private static uint RoundToLongWord(double value)
    {
        if (!double.IsFinite(value)) throw new ArithmeticException("WinExp rate produced a non-finite value.");
        double rounded = Math.Round(value, MidpointRounding.ToEven);
        if (rounded < long.MinValue || rounded > long.MaxValue)
            throw new OverflowException("WinExp rounded value exceeds Delphi Round's Int64 result range.");
        return unchecked((uint)(long)rounded);
    }
}
