using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Behavior slice ported from ObjAxeMon.pas. It contains target acquisition,
/// ranged attack cadence, target chasing, walk/back-position state, and the
/// dual-axe, thorn-dark, and archer profiles. The
/// Delphi fly-axe damage/effect pipeline remains a host responsibility because
/// it depends on the full TBaseObject combat runtime.
/// </summary>
public static class AxeMonsterBehavior
{
    public const uint SearchIntervalMilliseconds = 3000;

    public readonly record struct Profile(int ViewRange, int RunTime, uint SearchTime, int AttackMax, byte RaceServer)
    {
        public static Profile DualAxe => new(5, 250, SearchIntervalMilliseconds, 2, 87);
        public static Profile ThornDark => DualAxe with { AttackMax = 3, RaceServer = 93 };
        public static Profile Archer => DualAxe with { AttackMax = 6, RaceServer = 104 };
    }

    public sealed record Actor(
        int X,
        int Y,
        bool IsDead = false,
        bool IsHidden = false,
        bool IsInSafeZone = false,
        object? Environment = null,
        bool IsGhost = false,
        string? Name = null);

    public sealed record VisibleActor(Actor? BaseObject);

    public sealed record SearchState(
        int X,
        int Y,
        uint LastSearchTick,
        bool IsDead = false,
        bool IsDisabled = false,
        bool IsGhost = false,
        bool CanMove = true,
        bool CoolEye = false);

    public sealed record SearchResult(bool Searched, Actor? Target, uint LastSearchTick);

    public enum AttackAction
    {
        None,
        LaunchFlyAxe,
        MoveTowardTarget,
        DeleteTarget
    }

    public sealed record AttackState(
        Actor? Target,
        int X,
        int Y,
        object? Environment,
        uint HitTick,
        int NextHitTime,
        int HitDelay,
        int AttackCount,
        int AttackMax,
        uint TargetFocusTick,
        byte Direction = 0,
        int TargetX = -1,
        int TargetY = -1);

    public sealed record AttackResult(
        bool Handled,
        AttackAction Action,
        AttackState State,
        byte Direction = 0);

    /// <summary>
    /// State fields touched by TDualAxeMonster.Run and the inherited
    /// TBaseObject helpers it calls (SetTargetCreat, SetTargetXY, GetBackPosition).
    /// </summary>
    public sealed record RunState(
        int X,
        int Y,
        Actor? Target,
        int TargetX,
        int TargetY,
        uint SearchEnemyTick,
        uint WalkTick,
        int WalkSpeed,
        int WalkDelay,
        byte Direction,
        bool IsDead = false,
        bool IsDisabled = false,
        bool IsGhost = false,
        bool CanMove = true,
        bool CoolEye = false,
        uint TargetFocusTick = 0,
        uint SetTargetCretTick = 0,
        string? RequiredTargetName = null);

    public sealed record RunResult(
        RunState State,
        bool GuardPassed,
        bool SearchGateOpened,
        bool TargetFound,
        bool TargetChanged,
        bool WalkGateOpened,
        bool WalkDelayReset,
        bool BackPositionRequested);

    /// <summary>
    /// Map operations invoked by ObjAxeMon.pas through m_PEnvir or the
    /// inherited TBaseObject.GetBackPosition helper.
    /// </summary>
    public interface IAxeMonsterMap
    {
        bool CanFly(int sourceX, int sourceY, int targetX, int targetY);

        /// <summary>
        /// Mirrors TBaseObject.GetBackPosition(var nX, nY): the callee always
        /// writes x/y, starting from the monster's current position.
        /// </summary>
        bool GetBackPosition(int currentX, int currentY, byte direction, out int x, out int y);
    }

    /// <summary>
    /// Narrow host seam for the inherited monster runtime. The fly-axe damage,
    /// paralysis, and network-effect pipeline remains host-owned.
    /// </summary>
    public interface IAxeMonsterHost
    {
        IAxeMonsterMap Map { get; }
        uint ReadTick();
        bool IsProperTarget(Actor target);
        void RunInherited(RunState state);
    }

    /// <summary>
    /// Mirrors the source's 3-second acquisition pass. Nearest distance is
    /// Manhattan distance, and ties keep the first visible actor.
    /// </summary>
    public static SearchResult SearchTarget(
        SearchState state,
        IEnumerable<VisibleActor?> visibleActors,
        uint now,
        Func<Actor, bool> isProperTarget)
        => SearchTarget(state, visibleActors, () => now, isProperTarget);

    /// <summary>
    /// Preserves TDualAxeMonster.Run's separate timer reads: one sample checks
    /// the search interval, and a fresh sample is stored when the pass begins.
    /// </summary>
    public static SearchResult SearchTarget(
        SearchState state,
        IEnumerable<VisibleActor?> visibleActors,
        Func<uint> readTick,
        Func<Actor, bool> isProperTarget)
    {
        ArgumentNullException.ThrowIfNull(visibleActors);
        ArgumentNullException.ThrowIfNull(readTick);
        ArgumentNullException.ThrowIfNull(isProperTarget);

        if (state.IsDead || state.IsDisabled || state.IsGhost || !state.CanMove)
        {
            return new SearchResult(false, null, state.LastSearchTick);
        }

        uint intervalTick = readTick();
        if (unchecked(intervalTick - state.LastSearchTick) < SearchIntervalMilliseconds)
            return new SearchResult(false, null, state.LastSearchTick);

        // ObjAxeMon.pas reads MyGetTickCount again when assigning
        // m_dwSearchEnemyTick after the interval condition succeeds.
        uint searchTick = readTick();

        Actor? nearest = null;
        // Source initializes nRage to 9999 and uses a strict less-than check.
        var nearestDistance = 9999;
        foreach (var visible in visibleActors)
        {
            var actor = visible?.BaseObject;
            if (actor is null || actor.IsDead)
                continue;

            // ObjAxeMon.pas checks IsProperTarget before the hide/CoolEye gate.
            if (!isProperTarget(actor))
                continue;

            if (actor.IsHidden && !state.CoolEye)
                continue;

            // M2Server.cfg uses -$Q- / -$R-, so the deltas, Abs calls, and sum
            // all wrap at 32 bits.
            var distance = ManhattanUnchecked(state.X, state.Y, actor.X, actor.Y);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = actor;
            }
        }

        return new SearchResult(true, nearest, searchTick);
    }

    /// <summary>
    /// Applies the state transitions in TDualAxeMonster.AttackTarget. The host
    /// supplies the 0..2 random result used when the attack volley is exhausted.
    /// In-range attacks are handled even when CanFly prevents launching the axe,
    /// matching the original return behavior.
    /// </summary>
    public static AttackResult AttackTarget(
        AttackState state,
        uint now,
        int random0To2,
        bool canFly,
        Func<int, int, int, int, byte>? nextDirection = null)
        => AttackTargetCore(state, () => now, random0To2, (_, _, _, _) => canFly, nextDirection);

    /// <summary>
    /// Applies TDualAxeMonster.AttackTarget while preserving each distinct
    /// MyGetTickCount sample made by the Delphi routine.
    /// </summary>
    public static AttackResult AttackTarget(
        AttackState state,
        Func<uint> readTick,
        int random0To2,
        bool canFly,
        Func<int, int, int, int, byte>? nextDirection = null)
        => AttackTargetCore(state, readTick, random0To2, (_, _, _, _) => canFly, nextDirection);

    /// <summary>
    /// Applies TDualAxeMonster.AttackTarget through the host seam so CanFly and
    /// timer reads share the same fakeable runtime contract as Run.
    /// </summary>
    public static AttackResult AttackTarget(
        AttackState state,
        IAxeMonsterHost host,
        int random0To2,
        Func<int, int, int, int, byte>? nextDirection = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        var map = host.Map;
        ArgumentNullException.ThrowIfNull(map);
        return AttackTargetCore(state, host.ReadTick, random0To2, map.CanFly, nextDirection);
    }

    /// <summary>
    /// Models TDualAxeMonster.Run's search, target assignment, walk-delay reset,
    /// and back-position request. The inherited TMonster.Run body is handed to
    /// the host through RunInherited once the slice's own prelude completes.
    /// </summary>
    public static RunResult Run(
        RunState state,
        IEnumerable<VisibleActor?> visibleActors,
        int random0To2,
        IAxeMonsterHost host)
    {
        ArgumentNullException.ThrowIfNull(visibleActors);
        ArgumentNullException.ThrowIfNull(host);
        var map = host.Map;
        ArgumentNullException.ThrowIfNull(map);

        var updated = state;
        var guardPassed = !state.IsDead && !state.IsDisabled && !state.IsGhost && state.CanMove;
        var searchGateOpened = false;
        var targetFound = false;
        var targetChanged = false;
        var walkGateOpened = false;
        var walkDelayReset = false;
        var backPositionRequested = false;

        if (guardPassed)
        {
            uint intervalTick = host.ReadTick();
            if (unchecked(intervalTick - state.SearchEnemyTick) >= SearchIntervalMilliseconds)
            {
                searchGateOpened = true;
                uint searchTick = host.ReadTick();
                updated = updated with { SearchEnemyTick = searchTick };

                Actor? nearest = null;
                var nearestDistance = 9999;
                foreach (var visible in visibleActors)
                {
                    var actor = visible?.BaseObject;
                    if (actor is null || actor.IsDead)
                        continue;

                    // ObjAxeMon.pas checks IsProperTarget before the hide/CoolEye gate.
                    if (!host.IsProperTarget(actor))
                        continue;

                    if (actor.IsHidden && !state.CoolEye)
                        continue;

                    var distance = ManhattanUnchecked(state.X, state.Y, actor.X, actor.Y);
                    if (distance < nearestDistance)
                    {
                        nearestDistance = distance;
                        nearest = actor;
                    }
                }

                if (nearest is not null)
                {
                    targetFound = true;
                    targetChanged = TrySetTargetCreat(ref updated, nearest, host);
                }
            }

            // The tick_diff comparison is the left operand of Delphi's
            // short-circuited "and", so the walk clock is sampled even when the
            // target is nil.
            uint walkNowTick = host.ReadTick();
            int walkThreshold = unchecked(state.WalkSpeed + state.WalkDelay);
            walkGateOpened = (long)TickDiff(state.WalkTick, walkNowTick) > walkThreshold;
            if (walkGateOpened && updated.Target is { } target)
            {
                // ObjAxeMon.pas clears m_nWalkDelay before checking distance, so
                // even a target beyond four tiles resets the delay once the gate
                // opens.
                walkDelayReset = true;
                updated = updated with { WalkDelay = 0 };

                int dx = AbsUnchecked(unchecked(state.X - target.X));
                int dy = AbsUnchecked(unchecked(state.Y - target.Y));
                bool shouldChooseBackPosition;
                if (dx <= 4 && dy <= 4)
                {
                    if (dx <= 2 && dy <= 2)
                        shouldChooseBackPosition = random0To2 == 0;
                    else
                        shouldChooseBackPosition = true;
                }
                else
                {
                    shouldChooseBackPosition = false;
                }

                if (shouldChooseBackPosition)
                {
                    backPositionRequested = true;
                    // GetBackPosition takes m_nTargetX/m_nTargetY by var and
                    // overwrites them with the monster's current/back tile.
                    map.GetBackPosition(state.X, state.Y, state.Direction, out int backX, out int backY);
                    updated = updated with { TargetX = backX, TargetY = backY };
                }
            }
        }

        // "inherited;" runs after the guarded TDualAxeMonster.Run prelude in all
        // cases, including when the prelude guard fails.
        host.RunInherited(updated);

        return new RunResult(
            updated,
            guardPassed,
            searchGateOpened,
            targetFound,
            targetChanged,
            walkGateOpened,
            walkDelayReset,
            backPositionRequested);
    }

    /// <summary>Implements Delphi's walk-tick/back-position threshold decisions.</summary>
    public static bool ShouldChooseBackPosition(
        int x,
        int y,
        int targetX,
        int targetY,
        uint walkTick,
        uint now,
        int walkSpeed,
        int walkDelay,
        int random0To2)
    {
        // Delphi evaluates walkSpeed + walkDelay as a 32-bit Integer before
        // widening both comparison operands (W1023) with -$Q- in effect.
        int threshold = unchecked(walkSpeed + walkDelay);
        if ((long)TickDiff(walkTick, now) <= threshold)
            return false;

        int dx = AbsUnchecked(unchecked(x - targetX));
        int dy = AbsUnchecked(unchecked(y - targetY));
        if (dx > 4 || dy > 4)
            return false;
        if (dx <= 2 && dy <= 2)
            return random0To2 == 0;
        return true;
    }

    private static AttackResult AttackTargetCore(
        AttackState state,
        Func<uint> readTick,
        int random0To2,
        Func<int, int, int, int, bool> canFly,
        Func<int, int, int, int, byte>? nextDirection)
    {
        ArgumentNullException.ThrowIfNull(readTick);
        ArgumentNullException.ThrowIfNull(canFly);

        var target = state.Target;
        if (target is null || target.IsInSafeZone)
            return new AttackResult(false, AttackAction.None, state);

        uint gateTick = readTick();
        // tick_diff returns Cardinal; Delphi widens Cardinal vs Integer to Int64
        // (W1023), but evaluates NextHitTime + HitDelay as a wrapping Integer
        // first under -$Q-.
        int hitThreshold = unchecked(state.NextHitTime + state.HitDelay);
        if ((long)TickDiff(state.HitTick, gateTick) <= hitThreshold)
            return new AttackResult(false, AttackAction.None, state);

        uint hitTick = readTick();
        var updated = state with { HitTick = hitTick, HitDelay = 0 };

        if (WithinUncheckedRange(state.X, state.Y, target.X, target.Y, 7))
        {
            if (unchecked(state.AttackMax - 1) > state.AttackCount)
            {
                uint focusTick = readTick();
                updated = updated with
                {
                    AttackCount = unchecked(state.AttackCount + 1),
                    TargetFocusTick = focusTick
                };

                if (canFly(state.X, state.Y, target.X, target.Y))
                {
                    // FlyAxeAttack calls CanFly first and only then writes
                    // m_btDirection and runs the host-owned damage pipeline.
                    byte direction = (nextDirection ?? GetNextDirection)(state.X, state.Y, target.X, target.Y);
                    updated = updated with { Direction = direction };
                    return new AttackResult(true, AttackAction.LaunchFlyAxe, updated, direction);
                }

                return new AttackResult(true, AttackAction.None, updated);
            }

            if (random0To2 == 0)
                updated = updated with { AttackCount = 0 };

            return new AttackResult(true, AttackAction.None, updated);
        }

        if (ReferenceEquals(target.Environment, state.Environment))
        {
            if (WithinUncheckedRange(state.X, state.Y, target.X, target.Y, 11))
            {
                // SetTargetXY updates m_nTargetX/m_nTargetY, consumed later by
                // Run's GetBackPosition(m_nTargetX, m_nTargetY).
                return new AttackResult(
                    false,
                    AttackAction.MoveTowardTarget,
                    updated with { TargetX = target.X, TargetY = target.Y });
            }

            return new AttackResult(false, AttackAction.None, updated);
        }

        // DelTargetCreat clears only m_TargetCret; target coordinates remain.
        return new AttackResult(false, AttackAction.DeleteTarget, updated with { Target = null });
    }

    private static bool TrySetTargetCreat(
        ref RunState state,
        Actor candidate,
        IAxeMonsterHost host)
    {
        // TBaseObject.SetTargetCreat compares object pointers and does nothing
        // when the candidate is already the current target.
        if (ReferenceEquals(state.Target, candidate))
            return false;

        if (!string.IsNullOrEmpty(state.RequiredTargetName) &&
            !DelphiSameText(candidate.Name ?? string.Empty, state.RequiredTargetName))
            return false;

        if (candidate.IsDead || candidate.IsGhost)
            return false;

        // SetTargetCreat samples MyGetTickCount twice: once for
        // m_dwTargetFocusTick and once for m_dwSetTargetCretTick.
        uint targetFocusTick = host.ReadTick();
        uint setTargetCretTick = host.ReadTick();
        state = state with
        {
            Target = candidate,
            TargetFocusTick = targetFocusTick,
            SetTargetCretTick = setTargetCretTick
        };
        return true;
    }

    /// <summary>
    /// Exact wrap behavior of M2Share.tick_diff used by the source unit. The
    /// Delphi helper omits the usual +1 in the wrap branch; retain that edge.
    /// </summary>
    public static uint TickDiff(uint start, uint end) =>
        end >= start ? end - start : unchecked(uint.MaxValue - start + end);

    /// <summary>Port of M2Share.GetNextDirection(sX,sY,dx,dy).</summary>
    public static byte GetNextDirection(int sourceX, int sourceY, int targetX, int targetY)
    {
        // M2Server.cfg disables Delphi overflow and range checks. Its Integer
        // arithmetic therefore wraps at 32 bits, including subtraction,
        // Abs(int.MinValue), and the target +/- 1 bounds below.
        var flagX = sourceX < targetX ? 1 : sourceX == targetX ? 0 : -1;
        var flagY = sourceY < targetY ? 1 : sourceY == targetY ? 0 : -1;
        if (AbsUnchecked(unchecked(sourceY - targetY)) > 2 &&
            sourceX >= unchecked(targetX - 1) && sourceX <= unchecked(targetX + 1))
            flagX = 0;
        if (AbsUnchecked(unchecked(sourceX - targetX)) > 2 &&
            sourceY > unchecked(targetY - 1) && sourceY <= unchecked(targetY + 1))
            flagY = 0;

        return (flagX, flagY) switch
        {
            (0, -1) => 0, // DR_UP
            (1, -1) => 1, // DR_UPRIGHT
            (1, 0) => 2,  // DR_RIGHT
            (1, 1) => 3,  // DR_DOWNRIGHT
            (0, 1) => 4,  // DR_DOWN
            (-1, 1) => 5, // DR_DOWNLEFT
            (-1, 0) => 6, // DR_LEFT
            (-1, -1) => 7,// DR_UPLEFT
            _ => 4        // DR_DOWN default
        };
    }

    private static int ManhattanUnchecked(int x1, int y1, int x2, int y2) =>
        unchecked(
            AbsUnchecked(unchecked(x1 - x2)) +
            AbsUnchecked(unchecked(y1 - y2)));

    private static bool WithinUncheckedRange(int x1, int y1, int x2, int y2, int range) =>
        AbsUnchecked(unchecked(x1 - x2)) <= range &&
        AbsUnchecked(unchecked(y1 - y2)) <= range;

    private static int AbsUnchecked(int value) =>
        value < 0 ? unchecked(-value) : value;

    private static bool DelphiSameText(string left, string right)
    {
        if (left.Length != right.Length)
            return false;

        for (int i = 0; i < left.Length; i++)
        {
            if (FoldAscii(left[i]) != FoldAscii(right[i]))
                return false;
        }

        return true;
    }

    private static char FoldAscii(char value) =>
        value is >= 'a' and <= 'z' ? (char)(value - ('a' - 'A')) : value;
}
