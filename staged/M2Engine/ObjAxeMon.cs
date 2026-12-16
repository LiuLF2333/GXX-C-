using System;
using System.Collections.Generic;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Behavior slice ported from ObjAxeMon.pas. It contains target acquisition,
/// ranged attack cadence, target chasing, and the two monster profiles. The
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
        object? Environment = null);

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
        byte Direction = 0);

    public sealed record AttackResult(
        bool Handled,
        AttackAction Action,
        AttackState State,
        byte Direction = 0);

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
            if (actor is null || actor.IsDead || (actor.IsHidden && !state.CoolEye) || !isProperTarget(actor))
                continue;

            var distance = Math.Abs(state.X - actor.X) + Math.Abs(state.Y - actor.Y);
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
        => AttackTarget(state, () => now, random0To2, canFly, nextDirection);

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
    {
        ArgumentNullException.ThrowIfNull(readTick);

        var target = state.Target;
        var timing = Wave9_032_AxeAttackTickSamplingPolicy.Apply(
            new Wave9_032_AxeAttackTimingState(
                state.HitTick,
                state.NextHitTime,
                state.HitDelay,
                state.AttackCount,
                state.AttackMax,
                state.TargetFocusTick),
            targetExists: target is not null,
            targetInSafeZone: target?.IsInSafeZone ?? false,
            targetWithinAttackWindow: target is not null &&
                Math.Abs(state.X - target.X) <= 7 && Math.Abs(state.Y - target.Y) <= 7,
            random0To2,
            readTick);

        if (!timing.TargetEligible)
            return new AttackResult(false, AttackAction.None, state);

        if (!timing.HitGateOpened)
            return new AttackResult(false, AttackAction.None, state);

        if (target is null)
            return new AttackResult(false, AttackAction.None, state);

        var updated = state with
        {
            HitTick = timing.State.HitTick,
            HitDelay = timing.State.HitDelay,
            AttackCount = timing.State.AttackCount,
            TargetFocusTick = timing.State.TargetFocusTick
        };

        if (timing.AttackHandled)
        {
            if (timing.AttackSlotAvailable && canFly)
            {
                var direction = (nextDirection ?? GetNextDirection)(state.X, state.Y, target!.X, target.Y);
                // TDualAxeMonster.FlyAxeAttack writes m_btDirection after CanFly
                // succeeds, before applying damage and emitting RM_FLYAXE. The
                // host still owns that combat/effect pipeline; preserve the
                // direction mutation here because it is part of our modeled state.
                updated = updated with { Direction = direction };
                return new AttackResult(true, AttackAction.LaunchFlyAxe, updated, direction);
            }

            return new AttackResult(true, AttackAction.None, updated);
        }

        var deltaX = Math.Abs(state.X - target.X);
        var deltaY = Math.Abs(state.Y - target.Y);
        if (ReferenceEquals(target.Environment, state.Environment))
        {
            if (deltaX <= 11 && deltaY <= 11)
                return new AttackResult(false, AttackAction.MoveTowardTarget,
                    updated);
        }
        else
        {
            return new AttackResult(false, AttackAction.DeleteTarget,
                updated with { Target = null });
        }

        return new AttackResult(false, AttackAction.None, updated);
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
        if (TickDiff(walkTick, now) <= (long)walkSpeed + walkDelay)
            return false;

        var dx = Math.Abs(x - targetX);
        var dy = Math.Abs(y - targetY);
        if (dx > 4 || dy > 4)
            return false;
        if (dx <= 2 && dy <= 2)
            return random0To2 == 0;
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

    private static int AbsUnchecked(int value) =>
        value == int.MinValue ? int.MinValue : Math.Abs(value);
}
