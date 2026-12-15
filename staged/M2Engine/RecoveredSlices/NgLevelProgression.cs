using System;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Progression state touched directly by ObjPlayer.pas:TPlayObject.IncExpNG.</summary>
public sealed class NgLevelProgressionState
{
    public uint Level { get; set; }
    public uint Experience { get; set; }
    public uint MaximumExperience { get; set; }
}

/// <summary>Required engine callbacks at the exact IncExpNG call sites.</summary>
public interface INgLevelProgressionHost
{
    /// <summary>Implements HasLevelUpNG after Level has been incremented and Exp adjusted.</summary>
    void HandleLevelUp(NgLevelProgressionState state, uint previousLevel);
    void SendInternalExperience(uint originalAward);
    void LogLevelChange(uint newLevel, uint oldLevel);
}

public readonly record struct NgLevelProgressionResult(
    bool IgnoredBecauseNotTraining,
    uint OldLevel,
    uint NewLevel,
    uint FinalExperience,
    uint OriginalAward,
    int LevelIterations,
    bool LeveledUp);

/// <summary>
/// Exact port of TPlayObject.IncExpNG. It deliberately does not perform WinExpNG scaling,
/// GetExpNG hero sharing/high-level/configured-limit handling, last-experience assignment,
/// or function-NPC scripts. In particular, a zero award still enters the malformed/full
/// progress recovery branch and the method still sends its original amount when training is on.
/// </summary>
public static class NgLevelProgression
{
    public const uint MaximumInternalLevel = ushort.MaxValue;

    public static NgLevelProgressionResult Apply(
        NgLevelProgressionState state,
        bool isTrainingInternal,
        uint originalAward,
        int maximumLevelUpsPerAward,
        INgLevelProgressionHost host)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(host);

        uint oldLevel = state.Level;
        if (!isTrainingInternal)
            return new NgLevelProgressionResult(true, oldLevel, state.Level, state.Experience,
                originalAward, 0, false);

        uint remaining = originalAward;
        int iterations = 0;
        bool leveledUp = false;
        while (true)
        {
            iterations = unchecked(iterations + 1);
            // Delphi LongWord subtraction is modular even when MaxExp < Exp.
            uint experienceToNextLevel = unchecked(state.MaximumExperience - state.Experience);

            if (remaining >= experienceToNextLevel && state.MaximumExperience > state.Experience)
            {
                if (state.Level < MaximumInternalLevel)
                {
                    state.Level = unchecked(state.Level + 1);
                    remaining = unchecked(remaining - experienceToNextLevel);
                    state.Experience = 0;
                    uint previousLevel = unchecked(state.Level - 1);
                    host.HandleLevelUp(state, previousLevel);
                    leveledUp = true;

                    if (remaining > 0)
                    {
                        if (iterations < maximumLevelUpsPerAward)
                            continue;
                        state.Experience = unchecked(state.Experience + remaining);
                    }
                }
                // At MAXNG_LEVEL this branch consumes neither remaining experience nor state.
            }
            else if (state.MaximumExperience > state.Experience)
            {
                // No cap at the next threshold: source simply increments Exp by all remaining.
                state.Experience = unchecked(state.Experience + remaining);
            }
            else
            {
                // Recovery path for an already-full/overfull record. It has no maximum-level
                // guard and does not subtract this award from `remaining` before retrying.
                state.Level = unchecked(state.Level + 1);
                state.Experience = unchecked(state.Experience - state.MaximumExperience);
                uint previousLevel = unchecked(state.Level - 1);
                host.HandleLevelUp(state, previousLevel);
                leveledUp = true;
                if (iterations < maximumLevelUpsPerAward)
                    continue;
            }
            break;
        }

        host.SendInternalExperience(originalAward);
        if (oldLevel != state.Level)
            host.LogLevelChange(state.Level, oldLevel);

        return new NgLevelProgressionResult(false, oldLevel, state.Level, state.Experience,
            originalAward, iterations, leveledUp);
    }
}
