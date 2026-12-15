namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Server race IDs used by TArcherGuard.Run's target exclusion checks.</summary>
public static class MonsterTargetRace
{
    public const int Player = 0;
    public const int Guard = 11;
    public const int Truck = 128;
    public const int ArcherGuard = 112;
    public const int MovingArcherGuard = 142;
}

/// <summary>Only fields read by the source's TArcherGuard target-priority pass.</summary>
public sealed record MonsterAttackCandidate(
    string Id,
    int RaceServer,
    int X,
    int Y,
    bool Dead = false,
    bool Ghost = false,
    bool Offline = false);

/// <summary>State consumed and updated by the recovered target/attack pass.</summary>
public sealed class MonsterAttackTargetState
{
    public int X { get; set; }
    public int Y { get; set; }
    public bool Dead { get; set; }
    public bool Ghost { get; set; }
    public bool CanMove { get; set; } = true;
    public uint WalkTick { get; set; }
    public int WalkSpeed { get; set; }
    public int WalkDelay { get; set; }
    public uint HitTick { get; set; }
    public int NextHitTime { get; set; }
    public MonsterAttackCandidate? Target { get; set; }
}

/// <summary>Effects that TArcherGuard.Run delegates to the game object/runtime layer.</summary>
public interface IMonsterAttackTargetEffects
{
    void SetTarget(MonsterAttackCandidate target);
    void ClearTarget();
    void AttackTarget(MonsterAttackCandidate target);
}

public readonly record struct MonsterAttackTargetPassResult(
    bool Active,
    bool AcquiredTarget,
    bool TargetCleared,
    bool AttackIssued,
    MonsterAttackCandidate? Target);

/// <summary>
/// Deterministic extraction of the target-selection and attack dispatch from
/// M2Engine/ObjMon2.pas:TArcherGuard.Run. It is deliberately limited to that shared
/// policy; combat mechanics remain the explicit <see cref="IMonsterAttackTargetEffects.AttackTarget"/>
/// callback. The analogous TMonster.AttackTarget logic is already represented by ObjMonRules.
/// </summary>
public static class MonsterAttackTargetPolicy
{
    /// <summary>
    /// The Delphi scan starts nRage at 9999 and replaces the selection only for a strictly
    /// smaller Manhattan distance. Therefore equal-distance candidates keep their visible-list
    /// order, and a candidate at distance 9999 or greater is never selected.
    /// </summary>
    public const int InitialPriority = 9_999;

    public static MonsterAttackCandidate? SelectTarget(
        int monsterX,
        int monsterY,
        IEnumerable<MonsterAttackCandidate?> visibleCandidates,
        bool ignoreOfflinePlayers,
        Func<MonsterAttackCandidate, bool> isProperTarget)
    {
        ArgumentNullException.ThrowIfNull(visibleCandidates);
        ArgumentNullException.ThrowIfNull(isProperTarget);

        MonsterAttackCandidate? selected = null;
        long bestPriority = InitialPriority;
        foreach (MonsterAttackCandidate? candidate in visibleCandidates)
        {
            if (candidate is null || candidate.Dead || candidate.Ghost)
                continue;
            if (candidate.RaceServer is MonsterTargetRace.Truck or MonsterTargetRace.ArcherGuard or MonsterTargetRace.MovingArcherGuard)
                continue;
            if (ignoreOfflinePlayers && candidate.RaceServer == MonsterTargetRace.Player && candidate.Offline)
                continue;
            if (!isProperTarget(candidate))
                continue;

            long dx = Math.Abs((long)monsterX - candidate.X);
            long dy = Math.Abs((long)monsterY - candidate.Y);
            long priority = dx + dy;
            if (priority < bestPriority)
            {
                selected = candidate;
                bestPriority = priority;
            }
        }
        return selected;
    }

    /// <summary>
    /// Runs the deterministic pass with source ordering: after the walk gate, select and apply
    /// target/clear; then, if the resulting current target passes the hit gate, update HitTick
    /// before dispatching the consequential attack callback. Timer subtraction wraps as Delphi
    /// Cardinal tick_diff does, and the comparisons are inclusive (&gt;=) in TArcherGuard.Run.
    /// </summary>
    public static MonsterAttackTargetPassResult Process(
        MonsterAttackTargetState state,
        uint now,
        IEnumerable<MonsterAttackCandidate?> visibleCandidates,
        bool ignoreOfflinePlayers,
        Func<MonsterAttackCandidate, bool> isProperTarget,
        IMonsterAttackTargetEffects effects)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(visibleCandidates);
        ArgumentNullException.ThrowIfNull(isProperTarget);
        ArgumentNullException.ThrowIfNull(effects);

        if (state.Dead || state.Ghost || !state.CanMove)
            return new(false, false, false, false, state.Target);

        bool acquired = false;
        bool cleared = false;
        int walkThreshold = unchecked(state.WalkSpeed + state.WalkDelay);
        if (Elapsed(state.WalkTick, now) >= unchecked((uint)walkThreshold))
        {
            state.WalkTick = now;
            state.WalkDelay = 0;
            MonsterAttackCandidate? selected = SelectTarget(state.X, state.Y, visibleCandidates, ignoreOfflinePlayers, isProperTarget);
            if (selected is null)
            {
                state.Target = null;
                effects.ClearTarget();
                cleared = true;
            }
            else
            {
                state.Target = selected;
                effects.SetTarget(selected);
                acquired = true;
            }
        }

        bool attacked = false;
        MonsterAttackCandidate? currentTarget = state.Target;
        if (currentTarget is not null && Elapsed(state.HitTick, now) >= unchecked((uint)state.NextHitTime))
        {
            state.HitTick = now;
            effects.AttackTarget(currentTarget);
            attacked = true;
        }
        return new(true, acquired, cleared, attacked, state.Target);
    }

    public static uint Elapsed(uint then, uint now) => unchecked(now - then);
}
