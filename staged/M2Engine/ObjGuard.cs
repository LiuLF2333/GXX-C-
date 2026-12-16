using System;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Constants and testable behavior extracted from ObjGuard.pas. The full Delphi
/// TNormNpc/M2 object hierarchy is intentionally represented by host adapters.
/// </summary>
public static class GuardRace
{
    public const int Player = 0;
    public const int Hero = 1;
    public const int Guard = 11;
    public const int Monster = 80;
    public const int ArcherGuard = 112;
    public const int Truck = 128;
    public const int MovingArcherGuard = 142;
    public const int PlayMonster = 150;
    public const int CopyMonExcludedRace = 157;
}

public sealed record GuardTargetCandidate(
    int Race,
    int PkLevel = 0,
    bool IsDead = false,
    bool IsTruck = false,
    bool IsMission = false,
    bool IsArcherGuard = false,
    bool IsMovingArcherGuard = false,
    bool IsCopyMon = false,
    bool IsGamePet = false,
    int DisableAllAttackPet = 0,
    bool HasMaster = false);

public sealed record GuardTargetPolicy(
    bool GuardNotAttackPlayMonster = false,
    bool DisableAllAttackPet = false,
    bool MoveGuardAttackOwnedMonsters = false,
    bool MoveGuardAttackWildMonsters = false);

/// <summary>Target selection predicates copied from TSuperGuard.Run and TMoveSuperGuard.Run.</summary>
public static class GuardTargetRules
{
    public static bool ShouldSuperGuardTarget(GuardTargetCandidate candidate, GuardTargetPolicy policy)
    {
        if (ExcludedByCommonRules(candidate, policy))
            return false;

        if (candidate.IsCopyMon)
            return false;

        bool playerOrPkMonster = IsPlayerClass(candidate.Race) && candidate.PkLevel >= 2;
        bool ordinaryMonster = candidate.Race >= GuardRace.Monster
            && candidate.Race != GuardRace.CopyMonExcludedRace
            && !candidate.IsMission;

        return playerOrPkMonster || ordinaryMonster;
    }

    public static bool ShouldMoveSuperGuardTarget(GuardTargetCandidate candidate, GuardTargetPolicy policy)
    {
        if (ExcludedByCommonRules(candidate, policy))
            return false;

        if (IsPlayerClass(candidate.Race) && candidate.PkLevel >= 2)
            return true;

        if (candidate.Race < GuardRace.Monster || candidate.IsMission)
            return false;

        return candidate.HasMaster
            ? policy.MoveGuardAttackOwnedMonsters
            : policy.MoveGuardAttackWildMonsters;
    }

    private static bool ExcludedByCommonRules(GuardTargetCandidate candidate, GuardTargetPolicy policy)
    {
        if (candidate.IsDead || candidate.IsTruck || candidate.Race == GuardRace.Truck)
            return true;
        if (policy.GuardNotAttackPlayMonster && candidate.Race == GuardRace.PlayMonster)
            return true;
        if (candidate.Race == GuardRace.ArcherGuard || candidate.IsArcherGuard)
            return true;
        if (candidate.Race == GuardRace.MovingArcherGuard || candidate.IsMovingArcherGuard)
            return true;
        return candidate.IsGamePet && (policy.DisableAllAttackPet || candidate.DisableAllAttackPet != 0);
    }

    private static bool IsPlayerClass(int race)
        => race is GuardRace.Player or GuardRace.Hero or GuardRace.PlayMonster;
}

public readonly record struct GuardPoint(int X, int Y);

public interface IGuardCombatActor
{
    object? Map { get; }
    int X { get; set; }
    int Y { get; set; }
    byte Direction { get; set; }
    uint HitTick { get; set; }
    uint TargetFocusTick { get; set; }
    int NextHitTime { get; }
    int HitDelay { get; set; }

    byte DirectionTo(int x, int y);
    void SendHit(byte direction, int x, int y);
    void Attack(IGuardCombatTarget target);
    void TurnTo(byte direction);
    void BreakHolySeizeMode();
    void DeleteTarget();
}

public interface IGuardCombatTarget
{
    object? Map { get; }
    int X { get; }
    int Y { get; }
    int ObjectGame { get; }
    bool IsDead { get; }
    bool IsGhost { get; }
    GuardPoint GetBackPosition(int currentX, int currentY);
    void SetLastHiter(IGuardCombatActor actor);
    void ClearExpHitter();
}

/// <summary>
/// Port of the two ObjGuard AttackTarget methods. Callback order and the strict
/// greater-than hit interval check match Delphi; tick arithmetic wraps as UInt32.
/// </summary>
public static class GuardAttackSequence
{
    public const int ActorObjectGame = 1; // TObjGame.Obj_Actor

    public static bool TrySuperGuardAttack(IGuardCombatActor actor, IGuardCombatTarget? target, uint now)
        => TrySuperGuardAttack(actor, target, () => now);

    public static bool TrySuperGuardAttack(IGuardCombatActor actor, IGuardCombatTarget? target, Func<uint> tickCount)
        => TryAttack(actor, target, tickCount, requireActorObject: true, rejectDeadOrGhost: false);

    public static bool TryMoveSuperGuardAttack(IGuardCombatActor actor, IGuardCombatTarget? target, uint now)
        => TryMoveSuperGuardAttack(actor, target, () => now);

    public static bool TryMoveSuperGuardAttack(IGuardCombatActor actor, IGuardCombatTarget? target, Func<uint> tickCount)
        => TryAttack(actor, target, tickCount, requireActorObject: false, rejectDeadOrGhost: true);

    private static bool TryAttack(
        IGuardCombatActor actor,
        IGuardCombatTarget? target,
        Func<uint> tickCount,
        bool requireActorObject,
        bool rejectDeadOrGhost)
    {
        ArgumentNullException.ThrowIfNull(tickCount);
        if (target is null
            || (requireActorObject && target.ObjectGame != ActorObjectGame)
            || (rejectDeadOrGhost && (target.IsDead || target.IsGhost)))
            return false;

        if (!ReferenceEquals(target.Map, actor.Map))
        {
            actor.DeleteTarget();
            return false;
        }

        uint wait = unchecked((uint)(actor.NextHitTime + actor.HitDelay));
        // ObjGuard.pas reads the clock independently for the gate, hit tick,
        // and target-focus tick. Keep those samples distinct for live clocks.
        if (TickDiff(actor.HitTick, tickCount()) > wait)
        {
            actor.HitTick = tickCount();
            actor.HitDelay = 0;
            actor.TargetFocusTick = tickCount();
            int oldX = actor.X;
            int oldY = actor.Y;
            byte oldDirection = actor.Direction;

            GuardPoint hitPosition = target.GetBackPosition(oldX, oldY);
            actor.X = hitPosition.X;
            actor.Y = hitPosition.Y;
            actor.Direction = actor.DirectionTo(target.X, target.Y);
            actor.SendHit(actor.Direction, actor.X, actor.Y);
            actor.Attack(target);
            target.SetLastHiter(actor);
            target.ClearExpHitter();
            actor.X = oldX;
            actor.Y = oldY;
            actor.Direction = oldDirection;
            actor.TurnTo(oldDirection);
            actor.BreakHolySeizeMode();
        }

        return true;
    }

    public static uint TickDiff(uint start, uint end)
        => end >= start ? end - start : unchecked(uint.MaxValue - start + end);
}

/// <summary>
/// Pure patrol route helpers used by TMoveSuperGuard. The source increments the
/// waypoint index before selection and wraps at the end of the point array.
/// </summary>
public static class MoveGuardPatrolRules
{
    public static int NextWaypointIndex(int currentIndex, int pointCount)
    {
        if (pointCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(pointCount));
        int next = unchecked(currentIndex + 1);
        return next > pointCount - 1 || next < 0 ? 0 : next;
    }

    public static int MaxKeepCount(int currentX, int currentY, int targetX, int targetY)
    {
        int distanceX = AbsUnchecked(unchecked(currentX - targetX));
        int distanceY = AbsUnchecked(unchecked(currentY - targetY));
        int distance = Math.Max(distanceX, distanceY);
        // Delphi Round uses banker's rounding, as does Math.Round by default.
        return unchecked(distance + (int)Math.Round(distance * 0.5, MidpointRounding.ToEven));
    }

    private static int AbsUnchecked(int value) => value < 0 ? unchecked(-value) : value;
}
