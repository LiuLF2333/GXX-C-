using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Host-owned state corresponding to TBaseObject's permanent-freeze fields.
/// Deadline arithmetic is 32-bit unsigned arithmetic, matching Delphi LongWord.
/// </summary>
public sealed class ForeverFrozenState
{
    public bool IsFrozen { get; set; }
    public uint DeadlineTick { get; set; }
    public bool ContinuousMagic { get; set; }
}

public enum FrozenTargetRace
{
    Other,
    Player,
    Hero
}

/// <summary>External effects performed by OpenForeverFrozen/CloseForeverFrozen.</summary>
public interface IForeverFrozenEffects
{
    void SendEffectStep(int step);
    void ShowFrozenHint(string message, bool red, bool hintType);
    void SendStopContinuousMagic();
}

/// <summary>
/// Recovered timed status behavior from ObjBase.pas. The source opens the status
/// until an absolute tick deadline and its periodic update closes it only when
/// the current unsigned tick is strictly greater than that deadline. That raw
/// comparison (including its pre-wrap behavior) is retained rather than replaced
/// with a wrap-safe elapsed-time comparison.
/// </summary>
public static class FrozenStatusPolicy
{
    public const int OpenEffectStep = 9999;
    public const int CloseEffectStep = 9998;

    public static void OpenForeverFrozen(
        ForeverFrozenState state,
        uint nowTick,
        uint durationSeconds,
        FrozenTargetRace race,
        string hintTemplate,
        IForeverFrozenEffects effects)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(hintTemplate);
        ArgumentNullException.ThrowIfNull(effects);

        state.IsFrozen = true;
        state.DeadlineTick = unchecked(nowTick + unchecked(durationSeconds * 1000u));
        effects.SendEffectStep(OpenEffectStep);

        if (race is FrozenTargetRace.Player or FrozenTargetRace.Hero)
        {
            string message = ReplaceFirst(hintTemplate, "%d", durationSeconds.ToString(CultureInfo.InvariantCulture));
            effects.ShowFrozenHint(message, red: true, hintType: true);
        }

        if (race == FrozenTargetRace.Player && state.ContinuousMagic)
        {
            state.ContinuousMagic = false;
            effects.SendStopContinuousMagic();
        }
    }

    /// <summary>
    /// Executes the periodic expiry branch. At exactly DeadlineTick the status
    /// remains active; it closes on the first greater tick. Returns whether it closed.
    /// </summary>
    public static bool ProcessExpiration(ForeverFrozenState state, uint nowTick, IForeverFrozenEffects effects)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(effects);

        if (!state.IsFrozen || nowTick <= state.DeadlineTick)
            return false;

        CloseForeverFrozen(state, effects);
        return true;
    }

    /// <summary>Unconditional equivalent of TBaseObject.CloseForeverFrozen.</summary>
    public static void CloseForeverFrozen(ForeverFrozenState state, IForeverFrozenEffects effects)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(effects);

        state.IsFrozen = false;
        effects.SendEffectStep(CloseEffectStep);
    }

    // Delphi StringReplace with an empty TReplaceFlags set replaces only the first match.
    private static string ReplaceFirst(string text, string oldValue, string newValue)
    {
        int index = text.IndexOf(oldValue, StringComparison.Ordinal);
        return index < 0 ? text : string.Concat(text.AsSpan(0, index), newValue, text.AsSpan(index + oldValue.Length));
    }
}
