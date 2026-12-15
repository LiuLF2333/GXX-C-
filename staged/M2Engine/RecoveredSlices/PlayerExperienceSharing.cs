namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Mutable internal-cultivation ability values (m_AbilNG).</summary>
public sealed class InternalExperienceState
{
    public uint Level { get; set; }
    public uint Experience { get; set; }
    public uint MaximumExperience { get; set; }
}

/// <summary>Source values read by TPlayObject.GetExpNG.</summary>
public readonly record struct InternalExperienceContext(
    bool IsTrainingInternal,
    bool HeroExists,
    bool HeroDead,
    bool ExperienceComesFromHero,
    bool HeroIsOnSameMap,
    bool ShareHeroExperienceSameMap,
    bool AdjustHero,
    bool HeroGetsAllExperience,
    bool HumanGetsAllExperience,
    int HeroKillMonsterExperienceRate,
    int HighLevelExperience,
    int MaximumInternalLevel,
    int ConfiguredInternalLevelLimit,
    int MaximumLevelUpsPerAward,
    bool HasFunctionNpc);

/// <summary>Outcome of one internal experience award.</summary>
public readonly record struct InternalExperienceResult(
    bool Ignored,
    bool DivertedToHero,
    bool BlockedByConfiguredLevelLimit,
    uint AmountReported,
    uint ProgressExperience,
    uint OldLevel,
    uint NewLevel,
    bool LeveledUp,
    int LevelIterations);

/// <summary>
/// Required game-engine callbacks at the exact source call sites. The callback names map to
/// THeroObject.GetExpNG, TSmartObject.HasLevelUpNG, SendMsg(RM_WINEXP, ..., type=1),
/// the master FunctionNPC script branch, and AddGameDataLog respectively.
/// </summary>
public interface IPlayerInternalExperienceHost
{
    void DispatchHeroInternalExperience(uint amount);
    /// <summary>
    /// Mirrors TSmartObject.HasLevelUpNG after Level was incremented: it must update
    /// MaximumExperience from the new level, then recalculate NG abilities, send the
    /// ability/update messages, and invoke the player/hero internal level-up callback.
    /// </summary>
    void HandleInternalLevelUp(InternalExperienceState ability, uint previousLevel);
    void SetLastGetExperience(uint amount);
    void SendInternalExperience(uint amount);
    void ResetMasterScriptGotoCount();
    void RunMasterInternalExperienceScript(string label);
    void LogInternalLevelChange(uint newLevel, uint oldLevel);
}

/// <summary>
/// Recovered internal-cultivation award path from ObjPlayer.pas:TPlayObject.GetExpNG.
/// LongWord arithmetic wraps modulo 2^32, hero sharing uses Delphi Round (nearest-even),
/// and the malformed/full-progress recovery branch retains its MAXNG_LEVEL bypass.
/// All server-owned actions are explicit host callbacks rather than behavior-free defaults.
/// </summary>
public static class PlayerExperienceSharing
{
    private const uint MaxNgLevel = ushort.MaxValue;

    public static InternalExperienceResult Apply(
        InternalExperienceState state,
        InternalExperienceContext context,
        uint amount,
        IPlayerInternalExperienceHost host)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(host);

        if (!context.IsTrainingInternal || amount == 0)
            return Ignored(state);

        uint reportedAmount = amount;
        uint progress = amount;

        // Hero-originated internal experience is entirely diverted when the map rule disallows sharing.
        if (context.HeroExists && context.ExperienceComesFromHero &&
            !context.ShareHeroExperienceSameMap && !context.HeroIsOnSameMap)
        {
            host.DispatchHeroInternalExperience(progress);
            return new InternalExperienceResult(true, true, false, 0, 0,
                state.Level, state.Level, false, 0);
        }

        if (context.AdjustHero)
        {
            if (context.HeroExists && !context.HeroDead &&
                (context.ShareHeroExperienceSameMap || context.HeroIsOnSameMap))
            {
                if (context.HeroGetsAllExperience)
                {
                    progress = reportedAmount;
                    host.DispatchHeroInternalExperience(progress);
                }
                else
                {
                    uint share = RoundToLongWord(reportedAmount * (context.HeroKillMonsterExperienceRate / 100.0));
                    host.DispatchHeroInternalExperience(share);
                    if (!context.HumanGetsAllExperience)
                    {
                        progress = unchecked(reportedAmount - share);
                        reportedAmount = progress;
                    }
                }
            }
            else
            {
                // Source explicitly restores lwExp to dwExp when no eligible hero share exists.
                progress = reportedAmount;
            }
        }

        if (state.Level >= MaxNgLevel)
        {
            reportedAmount = (uint)Math.Max(context.HighLevelExperience, 0);
            progress = MaxPromotedUnsigned(progress, context.HighLevelExperience);
        }

        // This independent configured ceiling is checked after hero distribution and high-level
        // replacement, but before any ability mutation or notifications.
        if (state.Level >= unchecked((uint)context.ConfiguredInternalLevelLimit))
            return new InternalExperienceResult(true, false, true, reportedAmount, progress,
                state.Level, state.Level, false, 0);

        uint oldLevel = state.Level;
        int iterations = 0;
        bool leveledUp = false;
        while (true)
        {
            iterations++;
            uint amountToNextLevel = unchecked(state.MaximumExperience - state.Experience);
            if (progress >= amountToNextLevel && state.MaximumExperience > state.Experience)
            {
                if (state.Level < MaxNgLevel)
                {
                    state.Level = unchecked(state.Level + 1);
                    progress = unchecked(progress - amountToNextLevel);
                    state.Experience = 0;
                    host.HandleInternalLevelUp(state, unchecked(state.Level - 1));
                    leveledUp = true;
                    if (progress > 0)
                    {
                        if (iterations < context.MaximumLevelUpsPerAward) continue;
                        state.Experience = unchecked(state.Experience + progress);
                    }
                }
                break;
            }

            if (state.MaximumExperience > state.Experience)
            {
                state.Experience = unchecked(state.Experience + progress);
            }
            else
            {
                // Source recovery branch has no MAXNG_LEVEL guard and consumes no new progress.
                state.Level = unchecked(state.Level + 1);
                state.Experience = unchecked(state.Experience - state.MaximumExperience);
                host.HandleInternalLevelUp(state, unchecked(state.Level - 1));
                leveledUp = true;
                if (iterations < context.MaximumLevelUpsPerAward) continue;
            }
            break;
        }

        host.SetLastGetExperience(reportedAmount);
        host.SendInternalExperience(reportedAmount);
        if (context.HasFunctionNpc)
        {
            host.ResetMasterScriptGotoCount();
            host.RunMasterInternalExperienceScript("@HeroGetNGExp");
        }
        if (oldLevel != state.Level)
            host.LogInternalLevelChange(state.Level, oldLevel);

        return new InternalExperienceResult(false, false, false, reportedAmount, progress,
            oldLevel, state.Level, leveledUp, iterations);
    }

    private static InternalExperienceResult Ignored(InternalExperienceState state) =>
        new(true, false, false, 0, 0, state.Level, state.Level, false, 0);

    // Delphi's overload promotes the unsigned progress and signed config value to a
    // signed wide integer; converting back to LongWord is unchecked when the config is negative.
    private static uint MaxPromotedUnsigned(uint value, int signedValue) =>
        unchecked((uint)Math.Max((long)value, signedValue));

    private static uint RoundToLongWord(double value)
    {
        if (!double.IsFinite(value))
            throw new ArithmeticException("Internal hero experience share produced a non-finite value.");
        double rounded = Math.Round(value, MidpointRounding.ToEven);
        if (rounded < long.MinValue || rounded > long.MaxValue)
            throw new OverflowException("Internal hero experience share exceeds Delphi Round's Int64 result range.");
        return unchecked((uint)(long)rounded);
    }
}
