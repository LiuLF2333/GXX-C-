namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Mutable TPlayObject ability fields consumed and updated by GetExp.</summary>
public sealed class ExperienceAwardState
{
    public uint Level { get; set; }
    public uint Experience { get; set; }
    public uint MaximumExperience { get; set; }
}

/// <summary>Values read from g_Config and the player/hero relationship by TPlayObject.GetExp.</summary>
public readonly record struct ExperienceAwardContext(
    bool HeroExists,
    bool HeroDead,
    bool ExperienceComesFromHero,
    bool HeroIsOnSameMap,
    bool ShareHeroExperienceSameMap,
    bool AdjustHero,
    bool FromNpc,
    bool IncreaseBead,
    bool FromExperienceChange,
    bool HeroGetsAllExperience,
    bool HumanGetsAllExperience,
    int HeroNotKillMonsterExperienceRate,
    int HeroKillMonsterExperienceRate,
    int HighLevel,
    int HighLevelGetExperience,
    int MaximumLevelMode,
    uint MaximumUpLevel,
    int MaximumUpLevelCount,
    bool HasFunctionNpc);

/// <summary>The resulting progression state and notable GetExp decisions.</summary>
public readonly record struct ExperienceAwardResult(
    bool DivertedToHero,
    uint AwardedToPlayer,
    uint RemainingProgressExperience,
    uint OldLevel,
    uint NewLevel,
    bool LeveledUp,
    int LevelIterations);

/// <summary>
/// Operations owned by the game runtime. Required-experience lookup and hero GetExp dispatch
/// are explicit because the original method delegates level curves and hero progression.
/// Implementations must preserve the source's callback behavior; no fallback is supplied.
/// </summary>
public interface IExperienceAwardHost
{
    uint GetRequiredLevelExperience(uint nextLevel);
    void DispatchHeroGetExp(uint amount, bool fromNpc, bool increaseBead);
    void SetLastGetExperience(uint amount);
    void AddBodyLuck(double amount);
    void RestoreHealthAndSpell();
    void AddBeadExperience(uint amount, bool fromNpc);
    void SendExperience(uint amount);
    void ResetScriptGotoCount();
    void RunExperienceScript(string label);
    void LogLevelChange(uint newLevel, uint oldLevel);
    void RecalculateLevelAbilities();
    void RecalculateAbilities();
    void SendLevelUpEffect();
    void RefreshHealthAndSpell();
}

/// <summary>
/// Behavioral port of ObjPlayer.pas TPlayObject.GetExp. It intentionally preserves the
/// source's LongWord wraparound, nearest-even Round behavior, progression-loop recovery
/// branch, and callback order. WinExp's pre-award multiplier arithmetic lives separately
/// in WinExperience.cs.
/// </summary>
public static class ExperienceAwardPolicy
{
    private const uint Int32MaxAsUInt = 0x7fff_ffff;

    public static ExperienceAwardResult Apply(
        ExperienceAwardState state,
        ExperienceAwardContext context,
        uint inputExperience,
        IExperienceAwardHost host)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(host);

        uint maximumLevel = context.MaximumLevelMode switch
        {
            0 => context.MaximumUpLevel,
            1 => Int32MaxAsUInt,
            _ => uint.MaxValue
        };

        uint playerExperience = inputExperience;
        uint progressExperience = inputExperience;

        // Hero-originated experience on a different map is routed entirely to the hero.
        // The source passes FromNPC=False to THeroObject.GetExp even when this call came from an NPC.
        if (context.HeroExists && context.ExperienceComesFromHero &&
            !context.ShareHeroExperienceSameMap && !context.HeroIsOnSameMap)
        {
            host.DispatchHeroGetExp(progressExperience, fromNpc: false, context.IncreaseBead);
            return new ExperienceAwardResult(true, 0, 0, state.Level, state.Level, false, 0);
        }

        if (context.AdjustHero && context.HeroExists && !context.HeroDead &&
            (context.ShareHeroExperienceSameMap || context.HeroIsOnSameMap))
        {
            if (context.FromNpc)
            {
                uint share = RoundToLongWord(inputExperience * (context.HeroNotKillMonsterExperienceRate / 100.0));
                host.DispatchHeroGetExp(share, fromNpc: true, context.IncreaseBead);
                if (context.HumanGetsAllExperience)
                {
                    progressExperience = inputExperience;
                }
                else
                {
                    progressExperience = unchecked(inputExperience - share);
                    playerExperience = progressExperience;
                }
            }
            else if (context.HeroGetsAllExperience)
            {
                progressExperience = inputExperience;
                host.DispatchHeroGetExp(progressExperience, fromNpc: false, context.IncreaseBead);
            }
            else
            {
                uint share = RoundToLongWord(inputExperience * (context.HeroKillMonsterExperienceRate / 100.0));
                host.DispatchHeroGetExp(share, fromNpc: false, context.IncreaseBead);
                if (context.HumanGetsAllExperience)
                {
                    progressExperience = inputExperience;
                }
                else
                {
                    progressExperience = unchecked(inputExperience - share);
                    playerExperience = progressExperience;
                }
            }
        }

        if (!context.FromExperienceChange && state.Level >= (uint)context.HighLevel)
        {
            playerExperience = (uint)Math.Max(context.HighLevelGetExperience, 0);
            uint cap = unchecked((uint)context.HighLevelGetExperience);
            progressExperience = Math.Min(progressExperience, cap);
        }

        uint oldLevel = state.Level;
        bool leveledUp = false;
        int iterations = 0;

        while (true)
        {
            iterations++;
            uint needed = unchecked(state.MaximumExperience - state.Experience);
            if (progressExperience >= needed && state.MaximumExperience > state.Experience)
            {
                if (state.Level < maximumLevel)
                {
                    state.Level = unchecked(state.Level + 1);
                    progressExperience = unchecked(progressExperience - needed);
                    state.Experience = 0;
                    host.AddBodyLuck(needed * 0.002);
                    leveledUp = true;
                    state.MaximumExperience = host.GetRequiredLevelExperience(state.Level);
                    host.RestoreHealthAndSpell();
                    if (progressExperience > 0)
                    {
                        if (iterations < context.MaximumUpLevelCount)
                            continue;
                        state.Experience = unchecked(state.Experience + progressExperience);
                    }
                }
                break;
            }

            if (state.MaximumExperience > state.Experience)
            {
                state.Experience = unchecked(state.Experience + progressExperience);
                host.AddBodyLuck(progressExperience * 0.002);
                break;
            }

            // The Delphi recovery branch advances a full/overfull level without checking
            // nMaxLevel. This asymmetry is preserved intentionally.
            state.Level = unchecked(state.Level + 1);
            state.Experience = unchecked(state.Experience - state.MaximumExperience);
            leveledUp = true;
            state.MaximumExperience = host.GetRequiredLevelExperience(state.Level);
            host.RestoreHealthAndSpell();
            if (iterations < context.MaximumUpLevelCount)
                continue;
            break;
        }

        host.SetLastGetExperience(playerExperience);
        if (context.IncreaseBead)
            host.AddBeadExperience(playerExperience, context.FromNpc);
        host.SendExperience(playerExperience);
        if (context.HasFunctionNpc)
        {
            host.ResetScriptGotoCount();
            host.RunExperienceScript("@GetExp");
            if (!context.FromNpc)
            {
                host.ResetScriptGotoCount();
                host.RunExperienceScript("@KillMonGetExp");
            }
        }

        if (leveledUp)
        {
            host.LogLevelChange(state.Level, oldLevel);
            host.RecalculateLevelAbilities();
            host.RecalculateAbilities();
            host.SendLevelUpEffect();
            host.RefreshHealthAndSpell();
        }

        return new ExperienceAwardResult(false, playerExperience, progressExperience, oldLevel, state.Level, leveledUp, iterations);
    }

    private static uint RoundToLongWord(double value)
    {
        if (!double.IsFinite(value))
            throw new ArithmeticException("GetExp hero share produced a non-finite value.");
        double rounded = Math.Round(value, MidpointRounding.ToEven);
        if (rounded < long.MinValue || rounded > long.MaxValue)
            throw new OverflowException("GetExp hero share exceeds Delphi Round's Int64 result range.");
        return unchecked((uint)(long)rounded);
    }
}
