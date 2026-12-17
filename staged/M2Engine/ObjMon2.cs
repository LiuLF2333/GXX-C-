// Managed port of the self-contained behavior in ObjMon2.pas.
// The Delphi unit contains thirteen monster/guard subclasses and is tightly coupled
// to ObjBase/ObjMon, M2Share, Castle, Guild and ItemEvent. This file preserves the
// source's target filters, timer gates, target selection, summon cleanup, delayed
// attack dispatch, moving-ball direction changes, and castle door/wall map flags.
// Native combat resolution, actor registration, map collision and serialization remain
// host responsibilities through IObjMon2Runtime.
using System;
using System.Collections.Generic;
using System.Linq;

namespace GameOfGeeM2.CSharp.M2Engine;

public readonly record struct MonsterPoint(int X, int Y);

public sealed class MonsterGuild
{
    public string Name { get; init; } = string.Empty;
    public Func<MonsterGuild, bool>? AllyPredicate { get; init; }
    public bool IsAlly(MonsterGuild? other) => other is not null && (ReferenceEquals(this, other) || AllyPredicate?.Invoke(other) == true);
}

public sealed class MonsterCastle
{
    public bool UnderWar { get; set; }
    public MonsterGuild? MasterGuild { get; set; }
}

/// <summary>A managed view of the fields used by the migrated ObjMon2 rules.</summary>
public sealed class MonsterActor
{
    public string Name { get; set; } = string.Empty;
    /// <summary>Host-assigned pointer identity carried by reference messages.</summary>
    public long NativeId { get; set; }
    public byte RaceServer { get; set; }
    public byte RaceImage { get; set; }
    /// <summary>Delphi m_ObjGame; actors normally use Obj_Actor (1).</summary>
    public byte ObjectGameKind { get; set; } = ObjMon2Rules.OBJ_ACTOR;
    public MonsterPoint Position { get; set; }
    public MonsterPoint TargetPosition { get; set; } = new(-1, -1);
    public MonsterActor? Target { get; set; }
    public MonsterActor? Master { get; set; }
    public MonsterActor? LastHitter { get; set; }
    public MonsterActor? ExperienceHitter { get; set; }
    public MonsterCastle? Castle { get; set; }
    public MonsterGuild? Guild { get; set; }
    /// <summary>Map object identity for source paths that compare map pointers.</summary>
    public object? MapIdentity { get; set; }
    public MonsterGuild? MasterGuild => Master?.Guild;
    public bool Dead { get; set; }
    public bool Ghost { get; set; }
    public bool Hidden { get; set; }
    public bool CoolEye { get; set; }
    public bool Admin { get; set; }
    public bool TemporaryAdmin { get; set; }
    public bool StoneMode { get; set; }
    public bool Offline { get; set; }
    public bool IsPet { get; set; }
    public bool DisableAttackPet { get; set; }
    public bool SlaveRelax { get; set; }
    public bool IsGamePet { get; set; }
    public bool UnPoison { get; set; }
    public bool UnParalysis { get; set; }
    public bool Bo2B0 { get; set; }
    /// <summary>Delphi TBaseObject.bo2B9: visible to map/object queries.</summary>
    public bool Bo2B9 { get; set; } = true;
    public uint Bo2B4Tick { get; set; }
    public int PkPoint { get; set; }
    public int PkLevel { get; set; }
    public int Direction { get; set; }
    /// <summary>Delphi TGuardUnit.m_nDirection: intended facing while idle.</summary>
    public int GuardDirection { get; set; } = -1;
    public int ViewRange { get; set; }
    public int WalkSpeed { get; set; }
    public int WalkDelay { get; set; }
    public int NextHitTime { get; set; }
    public int HitDelay { get; set; }
    /// <summary>Raw 32-bit image of Delphi m_dwWalkWait (LongWord).</summary>
    public int WalkWait { get; set; }
    public int WalkCount { get; set; }
    public int WalkStep { get; set; }
    public bool WalkWaitLocked { get; set; }
    public bool CanMoveMode { get; set; }
    public bool FixedHideMode { get; set; }
    public bool StickMode { get; set; }
    public bool Animal { get; set; }
    public bool SuperMan { get; set; }
    public bool WantRefMessage { get; set; }
    public bool Opened { get; set; }
    public bool MapFlagSet { get; set; }
    public uint WalkTick { get; set; }
    public uint HitTick { get; set; }
    public uint TargetFocusTick { get; set; }
    public uint SearchTick { get; set; }
    public uint SearchTime { get; set; }
    public uint AttackTick { get; set; }
    public uint DeathTick { get; set; }
    public uint HealthTick { get; set; }
    public uint WalkWaitTick { get; set; }
    public uint LifespanTick { get; set; }
    public int AttackRangeX { get; set; } = 4;
    public int AttackRangeY { get; set; } = 4;
    public int DamageLow { get; set; }
    public int DamageHigh { get; set; }
    public int HitPoints { get; set; }
    public int MaxHitPoints { get; set; }
    public int AntiPoison { get; set; }
    /// <summary>Raw 32-bit image of Delphi m_dwFightExp (LongWord).</summary>
    public int FightExperience { get; set; }
    /// <summary>Delphi TAbility.AC1: 0=all, 1=physical only, 2=magic only.</summary>
    public int ExperienceMode { get; set; }
    public string MapName { get; set; } = string.Empty;
    public List<MonsterActor> Children { get; } = new();
    public List<MonsterPoint> PatrolPoints { get; } = new();
    public int PatrolIndex { get; set; }
    public int KeepCount { get; set; }
    public int KeepMaxCount { get; set; }
    public Random RandomSource { get; set; } = Random.Shared;
}

/// <summary>
/// Narrow bridge to the M2 runtime. Implementations must perform the actual engine side
/// effects (messages, damage, map movement, summoning, exp award, etc.).
/// </summary>
public interface IObjMon2Runtime
{
    uint TickCount { get; }
    bool MonstersIgnoreOfflinePlayers { get; }
    bool GuardIgnoresPlayerMonsters { get; }
    bool DisableGuardAttackPets { get; }
    bool PetSleepControlledBySlave { get; }
    bool MoveGuardPicksItems { get; }
    bool CanMove(MonsterActor actor);
    IReadOnlyList<MonsterActor?> VisibleActors(MonsterActor actor);
    bool GetAttackDirection(MonsterActor actor, MonsterActor target, out byte direction);
    bool CanWalk(MonsterActor actor, MonsterPoint point, bool checkObjects);
    bool GetNextPosition(MonsterActor actor, MonsterPoint from, int direction, int steps, out MonsterPoint point);
    bool IsAllyGuild(MonsterGuild guild, MonsterGuild? other);
    MonsterPoint GetBackPosition(MonsterActor actor);
    void SetTarget(MonsterActor actor, MonsterActor? target);
    void SetTargetPoint(MonsterActor actor, MonsterPoint point);
    void GotoTarget(MonsterActor actor);
    void SearchTarget(MonsterActor actor);
    void Wonder(MonsterActor actor);
    void TurnTo(MonsterActor actor, int direction);
    void MakeGhost(MonsterActor actor);
    void SpaceMove(MonsterActor actor, string mapName, MonsterPoint point, int range);
    void SendRef(MonsterActor actor, int message, int direction, MonsterPoint point, long value = 0, string text = "");
    void SendDelay(MonsterActor actor, int message, int power, MonsterPoint point, MonsterActor? target, int delayMs);
    void PerformAttack(MonsterActor actor, MonsterActor target, byte direction);
    void PerformAreaAttack(MonsterActor actor, IReadOnlyList<MonsterActor> targets, int effectKind);
    void SpawnMonster(MonsterActor summoner, string monsterName, MonsterPoint position, MonsterActor? target);
    void PickUpGuardItem(MonsterActor actor);
    void MovePatrolStep(MonsterActor actor, MonsterPoint destination);
    void SetMapFlag(MonsterActor actor, MonsterPoint point, bool blocked);
    void SetActorTarget(MonsterActor actor, MonsterActor target);
    void AwardExperience(MonsterActor player, int experience, bool heroShare);
    void BaseRun(MonsterActor actor);
    void BaseStruck(MonsterActor actor, MonsterActor? hitter);
    void BaseDie(MonsterActor actor);
    void LogError(string message);
}

/// <summary>
/// Optional host extensions for effects that do not fit the original IObjMon2Runtime
/// bridge. Existing hosts remain source compatible; missing capabilities are reported
/// as host integration boundaries in the validator README.
/// </summary>
public interface IObjMon2RuntimeExtension
{
    bool IsGuardianLevelMap(MonsterActor actor);
    bool IsMirrorMap(MonsterActor actor);
    bool HasMovingObject(MonsterActor actor, MonsterPoint point, bool checkObjects);
    IReadOnlyList<MonsterActor?> GetMapActorsInRange(MonsterActor actor, MonsterPoint center, int range) =>
        ((IObjMon2Runtime)this).VisibleActors(actor);
    void SendDelayWithKind(MonsterActor actor, int message, int power, MonsterPoint point,
        int delayKind, MonsterActor? target, int delayMs) =>
        ((IObjMon2Runtime)this).SendDelay(actor, message, power, point, target, delayMs);
    void BreakHolySeizeMode(MonsterActor actor);
    void ApplyPoison(MonsterActor target, int poisonType, int seconds, int power);
    bool CanStone(MonsterActor target);
    void ClearVisibleActors(MonsterActor actor);
    bool IsProperTarget(MonsterActor actor, MonsterActor target) =>
        ObjMon2Rules.DefaultIsProperTarget(actor, target);
    void AwardExperienceRaw(MonsterActor player, uint experience, bool heroShare) =>
        ((IObjMon2Runtime)this).AwardExperience(player, unchecked((int)experience), heroShare);
}

public static class ObjMon2Rules
{
    public const byte Player = 0;
    public const byte Hero = 1;
    public const byte PeaceNpc = 15;
    public const byte Animal = 50;
    public const byte Guard = 11;
    public const byte ArcherPolice = 20;
    public const byte ArcherGuard = 112;
    public const byte Truck = 128;
    public const byte MoveArcherGuard = 142;
    public const byte PlayerMonster = 150;
    public const byte DevilkingArcher = 109;
    public const byte DevilkingMonster = 108;
    public const byte CustomDevilkingMonster = 154;
    public const byte CustomDevilkingImage = 156;

    public const byte OBJ_ACTOR = 1;
    public const int RM_TURN = 20001;
    public const int RM_HIT = 20006;
    public const int RM_STRUCK = 20048;
    public const int RM_ITEMHIDE = 20082;
    public const int RM_DIGUP = 20099;
    public const int RM_DIGDOWN = 20100;
    public const int RM_FLYAXE = 20101;
    public const int RM_LIGHTING = 20102;
    public const int RM_ZEN_BEE = 20109;
    public const int RM_10205 = 20114;
    public const int RM_ALIVE = 20115;
    public const int RM_DELAYMAGIC = 30004;
    public const int POISON_DECHEALTH = 0;
    public const int POISON_STONE = 5;

    /// <summary>M2Share.tick_diff: wrap-around subtraction is one lower than raw subtraction.</summary>
    public static uint TickDiff(uint start, uint end) =>
        end >= start ? end - start : uint.MaxValue - start + end;
    public static uint Elapsed(uint then, uint now) => TickDiff(then, now);
    public static uint RawElapsed(uint then, uint now) => unchecked(now - then);
    public static int Abs32(int value) => value < 0 ? unchecked(-value) : value;
    public static int AbsDifference32(int left, int right) => Abs32(unchecked(left - right));
    public static int ManhattanDistance32(MonsterActor self, MonsterActor candidate) =>
        unchecked(AbsDifference32(self.Position.X, candidate.Position.X) +
                  AbsDifference32(self.Position.Y, candidate.Position.Y));
    public static int ChebyshevDistance32(MonsterActor self, MonsterActor candidate) =>
        Math.Max(AbsDifference32(self.Position.X, candidate.Position.X),
                 AbsDifference32(self.Position.Y, candidate.Position.Y));
    public static int NextRandom(Random source, int exclusiveUpperBound) =>
        exclusiveUpperBound > 0 ? source.Next(exclusiveUpperBound) : 0;
    public static IReadOnlyList<MonsterActor?> MapActorsInRange(IObjMon2Runtime runtime,
        MonsterActor actor, MonsterPoint center, int range)
    {
        if (runtime is not IObjMon2RuntimeExtension extension)
            return runtime.VisibleActors(actor);

        var result = new List<MonsterActor?>();
        foreach (MonsterActor? candidate in extension.GetMapActorsInRange(actor, center, range))
        {
            // Envir.GetMapBaseObjects filters the raw cell list this way and keeps death
            // filtering to each caller.
            if (candidate is null ||
                (candidate.ObjectGameKind == OBJ_ACTOR && !candidate.Ghost && candidate.Bo2B9))
                result.Add(candidate);
        }
        return result;
    }
    public static void SendDelayMessage(IObjMon2Runtime runtime, MonsterActor actor, int message,
        int power, MonsterPoint point, int delayKind, MonsterActor? target, int delayMs)
    {
        if (runtime is IObjMon2RuntimeExtension extension)
            extension.SendDelayWithKind(actor, message, power, point, delayKind, target, delayMs);
        else
            runtime.SendDelay(actor, message, power, point, target, delayMs);
    }
    public static void ClearTargetCreat(IObjMon2Runtime runtime, MonsterActor actor)
    {
        if (actor.Target is not null)
            runtime.SetTarget(actor, null);
        actor.TargetPosition = new MonsterPoint(-1, -1);
    }
    public static bool IsTargetProper(IObjMon2Runtime runtime, MonsterActor actor, MonsterActor target) =>
        runtime is IObjMon2RuntimeExtension extension
            ? extension.IsProperTarget(actor, target)
            : DefaultIsProperTarget(actor, target);
    /// <summary>
    /// Deterministic subset of TBaseObject.IsProperTarget/IsAttackTarget. Full
    /// attack-mode and pet-owner policy is supplied by a host extension override.
    /// </summary>
    public static bool DefaultIsProperTarget(MonsterActor actor, MonsterActor target)
    {
        if (ReferenceEquals(actor, target))
            return false;
        if (target.RaceServer == DevilkingMonster ||
            (target.RaceServer == CustomDevilkingMonster && target.RaceImage == CustomDevilkingImage))
            return false;
        if (target.Admin || target.TemporaryAdmin || target.StoneMode)
            return false;

        if (actor.Master is { } master)
        {
            if (ReferenceEquals(target, master))
                return false;
            if (ReferenceEquals(target.Master, actor) || ReferenceEquals(target.Master, master))
                return false;
            if (ReferenceEquals(target.Target, actor) || ReferenceEquals(target.Target, master) ||
                ReferenceEquals(target.Target?.Master, master))
                return true;
            if (ReferenceEquals(master.LastHitter, target) ||
                (target.Master is { } targetMaster &&
                 ReferenceEquals(master.LastHitter, targetMaster)))
                return true;
            if (ReferenceEquals(master.Target, target) ||
                (target.Master is { } targetedMaster &&
                 ReferenceEquals(master.Target, targetedMaster)))
                return true;
            return false;
        }

        if (target.RaceServer == Player)
            return true;
        if (actor.RaceServer > PeaceNpc && actor.RaceServer < Animal)
            return true;
        MonsterActor? rootMaster = target.Master;
        var seen = new HashSet<MonsterActor>(ReferenceEqualityComparer.Instance);
        while (rootMaster?.Master is not null && seen.Add(rootMaster))
            rootMaster = rootMaster.Master;
        return rootMaster?.RaceServer == Player;
    }
    public static bool RawWaitElapsedGreater(uint lastTick, uint now, int waitRaw) =>
        RawElapsed(lastTick, now) > unchecked((uint)waitRaw);
    public static void AwardExperience(IObjMon2Runtime runtime, MonsterActor player,
        uint experience, bool heroShare)
    {
        if (runtime is IObjMon2RuntimeExtension extension)
            extension.AwardExperienceRaw(player, experience, heroShare);
        else
            runtime.AwardExperience(player, unchecked((int)experience), heroShare);
    }
    public static int StructureFrame(int hitPoints, int maxHitPoints, int emptyFrame)
    {
        uint hp = unchecked((uint)hitPoints);
        uint maxHp = unchecked((uint)maxHitPoints);
        return hp > 0 && maxHp > 0
            ? unchecked(3 - (int)Math.Round((double)hp / maxHp * 3.0, MidpointRounding.ToEven))
            : emptyFrame;
    }

    public static byte GetNextDirection(MonsterPoint from, MonsterPoint to)
    {
        int flagX = from.X < to.X ? 1 : from.X == to.X ? 0 : -1;
        if (AbsDifference32(from.Y, to.Y) > 2 &&
            from.X >= unchecked(to.X - 1) && from.X <= unchecked(to.X + 1))
            flagX = 0;

        int flagY = from.Y < to.Y ? 1 : from.Y == to.Y ? 0 : -1;
        if (AbsDifference32(from.X, to.X) > 2 &&
            from.Y > unchecked(to.Y - 1) && from.Y <= unchecked(to.Y + 1))
            flagY = 0;

        if (flagX == 0 && flagY == -1) return 0;
        if (flagX == 1 && flagY == -1) return 1;
        if (flagX == 1 && flagY == 0) return 2;
        if (flagX == 1 && flagY == 1) return 3;
        if (flagX == 0 && flagY == 1) return 4;
        if (flagX == -1 && flagY == 1) return 5;
        if (flagX == -1 && flagY == 0) return 6;
        if (flagX == -1 && flagY == -1) return 7;
        return 4;
    }

    public static bool IsOfflineSuppressed(MonsterActor actor, IObjMon2Runtime runtime) =>
        actor.RaceServer == Player && actor.Offline && runtime.MonstersIgnoreOfflinePlayers;
    public static bool IsSmartActor(MonsterActor actor) => actor.RaceServer is Player or Hero or PlayerMonster;
    public static bool SameMap(MonsterActor first, MonsterActor second)
    {
        if (first.MapIdentity is not null || second.MapIdentity is not null)
            return ReferenceEquals(first.MapIdentity, second.MapIdentity);
        return string.Equals(first.MapName, second.MapName, StringComparison.Ordinal);
    }
    public static bool IsImmuneTarget(MonsterActor actor, MonsterActor self) =>
        actor.Admin || actor.TemporaryAdmin || actor.StoneMode || ReferenceEquals(actor, self);

    public static int RollSourceDamage(MonsterActor actor, Random? random = null)
    {
        random ??= actor.RandomSource;
        // Source computes SmallInt(DC2 - DC1) + 1, then Random(n) + DC1.
        int power = unchecked((short)(actor.DamageHigh - actor.DamageLow)) + 1;
        if (power > 0)
            power = random.Next(power);
        return unchecked(power + actor.DamageLow);
    }

    public static MonsterActor? ClosestTarget(MonsterActor self, IEnumerable<MonsterActor?> visible,
        Func<MonsterActor, bool> predicate, IObjMon2Runtime runtime,
        bool manhattanDistance = true, int initialPriority = 9_999)
    {
        MonsterActor? best = null;
        int bestDistance = initialPriority;
        foreach (MonsterActor? candidate in visible)
        {
            if (candidate is null || candidate.Dead || IsOfflineSuppressed(candidate, runtime) || !predicate(candidate))
                continue;
            int dx = AbsDifference32(self.Position.X, candidate.Position.X);
            int dy = AbsDifference32(self.Position.Y, candidate.Position.Y);
            int distance = manhattanDistance ? unchecked(dx + dy) : Math.Max(dx, dy);
            if (distance < bestDistance)
            {
                best = candidate;
                bestDistance = distance;
            }
        }
        return best;
    }

    public static void PruneChildren(MonsterActor actor)
    {
        for (int i = actor.Children.Count - 1; i >= 0; --i)
            if (actor.Children[i].Dead || actor.Children[i].Ghost)
                actor.Children.RemoveAt(i);
    }
}

public class TStickMonster
{
    protected readonly IObjMon2Runtime Runtime;
    protected IObjMon2RuntimeExtension? Extension => Runtime as IObjMon2RuntimeExtension;
    public MonsterActor State { get; }
    public TStickMonster(IObjMon2Runtime runtime, MonsterActor? state = null)
    {
        Runtime = runtime;
        State = state ?? new MonsterActor();
        State.Animal = true;
        State.ViewRange = 7;
        State.StickMode = State.FixedHideMode = true;
        State.SearchTime = (uint)(State.RandomSource.Next(1500) + 2500);
        State.SearchTick = runtime.TickCount;
        State.RaceServer = 85;
        State.AttackRangeX = State.AttackRangeY = 4;
    }

    public virtual bool IsProperTarget(MonsterActor target) =>
        ObjMon2Rules.IsTargetProper(Runtime, State, target);

    public virtual bool AttackTarget()
    {
        MonsterActor? target = State.Target;
        if (target is null) return false;
        if (Runtime.GetAttackDirection(State, target, out byte direction))
        {
            if (ObjMon2Rules.Elapsed(State.HitTick, Runtime.TickCount) >
                unchecked(State.NextHitTime + State.HitDelay))
            {
                State.HitTick = Runtime.TickCount;
                State.HitDelay = 0;
                State.TargetFocusTick = Runtime.TickCount;
                Runtime.PerformAttack(State, target, direction);
            }
            return true;
        }
        if (ObjMon2Rules.SameMap(target, State))
            Runtime.SetTargetPoint(State, target.Position);
        else
            ObjMon2Rules.ClearTargetCreat(Runtime, State);
        return false;
    }

    public virtual void Reveal()
    {
        State.FixedHideMode = false;
        Runtime.SendRef(State, ObjMon2Rules.RM_DIGUP, State.Direction, State.Position);
    }

    public virtual void Hide()
    {
        Runtime.SendRef(State, ObjMon2Rules.RM_DIGDOWN, State.Direction, State.Position);
        try
        {
            Extension?.ClearVisibleActors(State);
        }
        catch
        {
            Runtime.LogError("[Exception] TStickMonster.VisbleActors Dispose");
        }
        State.FixedHideMode = true;
    }

    public void VisbleActors() => Hide();

    public virtual void Run()
    {
        if (!State.Ghost && !State.Dead && Runtime.CanMove(State) &&
            ObjMon2Rules.Elapsed(State.WalkTick, Runtime.TickCount) >
            unchecked(State.WalkSpeed + State.WalkDelay))
        {
            State.WalkTick = Runtime.TickCount;
            State.WalkDelay = 0;
            if (State.FixedHideMode)
            {
                bool canReveal = Runtime.VisibleActors(State).Any(nearby => nearby is not null &&
                    !nearby.Dead && IsProperTarget(nearby) &&
                    (!nearby.Hidden || State.CoolEye) &&
                    ObjMon2Rules.AbsDifference32(State.Position.X, nearby.Position.X) < State.AttackRangeX &&
                    ObjMon2Rules.AbsDifference32(State.Position.Y, nearby.Position.Y) < State.AttackRangeX);
                if (canReveal)
                    Reveal();
            }
            else
            {
                if (ObjMon2Rules.Elapsed(State.HitTick, Runtime.TickCount) >
                    unchecked(State.NextHitTime + State.HitDelay))
                {
                    State.HitDelay = 0;
                    Runtime.SearchTarget(State);
                }
                MonsterActor? target = State.Target;
                if (target is null ||
                    ObjMon2Rules.AbsDifference32(target.Position.X, State.Position.X) > State.AttackRangeY ||
                    ObjMon2Rules.AbsDifference32(target.Position.Y, State.Position.Y) > State.AttackRangeY)
                    Hide();
                else
                    AttackTarget();
            }
        }
        Runtime.BaseRun(State);
    }
}

public sealed class TCentipedeKingMonster : TStickMonster
{
    public TCentipedeKingMonster(IObjMon2Runtime runtime, MonsterActor? state = null) : base(runtime, state)
    {
        State.ViewRange = 8;
        State.AttackRangeX = 4;
        State.AttackRangeY = 6;
        State.Animal = false;
        State.AttackTick = runtime.TickCount;
    }

    public override void Reveal()
    {
        base.Reveal();
        State.HitPoints = State.MaxHitPoints;
    }

    public override bool AttackTarget()
    {
        if (!HasVisibleTargetInViewRange())
            return false;

        uint now = Runtime.TickCount;
        if (ObjMon2Rules.Elapsed(State.HitTick, now) >
            unchecked(State.NextHitTime + State.HitDelay))
        {
            State.HitTick = now;
            State.HitDelay = 0;
            Runtime.SendRef(State, ObjMon2Rules.RM_HIT, State.Direction, State.Position);
            int power = ObjMon2Rules.RollSourceDamage(State, State.RandomSource);

            foreach (MonsterActor? candidate in Runtime.VisibleActors(State))
            {
                if (candidate is null || !CanCentipedeAttack(candidate))
                    continue;
                if (ObjMon2Rules.AbsDifference32(State.Position.X, candidate.Position.X) > State.ViewRange ||
                    ObjMon2Rules.AbsDifference32(State.Position.Y, candidate.Position.Y) > State.ViewRange)
                    continue;

                State.TargetFocusTick = now;
                ObjMon2Rules.SendDelayMessage(Runtime, State, ObjMon2Rules.RM_DELAYMAGIC, power,
                    candidate.Position, 2, candidate, 500);
                ApplyCentipedeProc(candidate);
                State.Target = candidate;
            }
        }

        return true;
    }

    public override void Run()
    {
        if (!State.Ghost && !State.Dead && Runtime.CanMove(State) &&
            ObjMon2Rules.Elapsed(State.WalkTick, Runtime.TickCount) >
            unchecked(State.WalkSpeed + State.WalkDelay))
        {
            State.WalkTick = Runtime.TickCount;
            State.WalkDelay = 0;
            if (State.FixedHideMode)
            {
                if (ObjMon2Rules.RawElapsed(State.AttackTick, Runtime.TickCount) > 10_000)
                    TryRevealFromHidden();
            }
            else if (ObjMon2Rules.RawElapsed(State.AttackTick, Runtime.TickCount) > 3000)
            {
                if (AttackTarget())
                {
                    Runtime.BaseRun(State);
                    return;
                }
                if (ObjMon2Rules.RawElapsed(State.AttackTick, Runtime.TickCount) > 10_000)
                {
                    Hide();
                    State.AttackTick = Runtime.TickCount;
                }
            }
        }
        Runtime.BaseRun(State);
    }

    private bool HasVisibleTargetInViewRange()
    {
        foreach (MonsterActor? candidate in Runtime.VisibleActors(State))
        {
            if (candidate is null || !CanCentipedeAttack(candidate))
                continue;
            if (ObjMon2Rules.AbsDifference32(State.Position.X, candidate.Position.X) <= State.ViewRange &&
                ObjMon2Rules.AbsDifference32(State.Position.Y, candidate.Position.Y) <= State.ViewRange)
                return true;
        }
        return false;
    }

    private bool CanCentipedeAttack(MonsterActor? candidate)
    {
        return candidate is not null && !candidate.Dead && !candidate.Ghost &&
               !ObjMon2Rules.IsOfflineSuppressed(candidate, Runtime) && IsProperTarget(candidate);
    }

    private void TryRevealFromHidden()
    {
        foreach (MonsterActor? candidate in Runtime.VisibleActors(State))
        {
            if (candidate is null || !CanCentipedeAttack(candidate))
                continue;
            if (candidate.Hidden && !State.CoolEye)
                continue;
            // Delphi uses n554 (AttackRangeX) for both axes in this reveal check.
            if (ObjMon2Rules.AbsDifference32(State.Position.X, candidate.Position.X) < State.AttackRangeX &&
                ObjMon2Rules.AbsDifference32(State.Position.Y, candidate.Position.Y) < State.AttackRangeX)
            {
                Reveal();
                State.AttackTick = Runtime.TickCount;
                return;
            }
        }
    }

    private void ApplyCentipedeProc(MonsterActor target)
    {
        if (ObjMon2Rules.NextRandom(State.RandomSource, 4) != 0)
            return;
        if (ObjMon2Rules.NextRandom(State.RandomSource, 3) != 0)
        {
            int antiPoisonBound = unchecked(target.AntiPoison + 20);
            if (ObjMon2Rules.NextRandom(State.RandomSource, antiPoisonBound) == 0 && !target.UnPoison)
                Extension?.ApplyPoison(target, ObjMon2Rules.POISON_DECHEALTH, 60, 3);
        }
        else
        {
            IObjMon2RuntimeExtension? extension = Extension;
            if (extension?.CanStone(target) == true)
                extension.ApplyPoison(target, ObjMon2Rules.POISON_STONE, 5, 0);
        }
    }
}

public sealed class TBigHeartMonster
{
    private readonly IObjMon2Runtime _runtime;
    public MonsterActor State { get; }
    public TBigHeartMonster(IObjMon2Runtime runtime, MonsterActor? state = null)
    {
        _runtime = runtime; State = state ?? new MonsterActor(); State.ViewRange = 16; State.Animal = false;
    }
    public bool AttackTarget()
    {
        uint now = _runtime.TickCount;
        if (ObjMon2Rules.Elapsed(State.HitTick, now) <=
            unchecked(State.NextHitTime + State.HitDelay))
            return false;

        State.HitTick = now; State.HitDelay = 0;
        _runtime.SendRef(State, ObjMon2Rules.RM_HIT, State.Direction, State.Position);
        int power = ObjMon2Rules.RollSourceDamage(State, State.RandomSource);
        IReadOnlyList<MonsterActor?> mapActors =
            ObjMon2Rules.MapActorsInRange(_runtime, State, State.Position, State.ViewRange);
        foreach (MonsterActor? candidate in mapActors)
        {
            if (candidate is null || candidate.Dead ||
                ObjMon2Rules.IsOfflineSuppressed(candidate, _runtime) ||
                !IsProperTarget(candidate))
                continue;
            if (ObjMon2Rules.AbsDifference32(State.Position.X, candidate.Position.X) > State.ViewRange ||
                ObjMon2Rules.AbsDifference32(State.Position.Y, candidate.Position.Y) > State.ViewRange)
                continue;
            ObjMon2Rules.SendDelayMessage(_runtime, State, ObjMon2Rules.RM_DELAYMAGIC, power,
                candidate.Position, 1, candidate, 200);
            _runtime.SendRef(State, ObjMon2Rules.RM_10205, 0, candidate.Position, 1);
        }
        return true;
    }
    public bool IsProperTarget(MonsterActor target) =>
        ObjMon2Rules.IsTargetProper(_runtime, State, target);
    public void Run()
    {
        if (!State.Ghost && !State.Dead && _runtime.CanMove(State) && _runtime.VisibleActors(State).Count > 0)
            AttackTarget();
        _runtime.BaseRun(State);
    }
}

public sealed class TSwarmQueen
{
    private readonly IObjMon2Runtime _runtime;
    public MonsterActor State { get; }
    public string ChildMonsterName { get; set; } = string.Empty;
    public TSwarmQueen(IObjMon2Runtime runtime, MonsterActor? state = null)
    {
        _runtime = runtime; State = state ?? new MonsterActor(); State.ViewRange = 9;
        State.SearchTime = (uint)(State.RandomSource.Next(1500) + 2500);
        State.SearchTick = runtime.TickCount;
        State.StickMode = true;
    }
    public void RequestChild()
    {
        if (State.Children.Count >= 15) return;
        _runtime.SendRef(State, ObjMon2Rules.RM_HIT, State.Direction, State.Position);
        ObjMon2Rules.SendDelayMessage(_runtime, State, ObjMon2Rules.RM_ZEN_BEE, 0,
            new MonsterPoint(0, 0), 0, null, 500);
    }
    public void OnSpawnMessage()
    {
        // The delayed RM_ZEN_BEE handler does not re-check the scheduling cap.
        var before = State.Children.Count;
        _runtime.SpawnMonster(State, ChildMonsterName, State.Position, State.Target);
        if (State.Children.Count > before && State.Target is not null)
            _runtime.SetActorTarget(State.Children[^1], State.Target);
    }
    public void Run()
    {
        if (!State.Ghost && !State.Dead && _runtime.CanMove(State) &&
            ObjMon2Rules.Elapsed(State.WalkTick, _runtime.TickCount) >=
            unchecked(State.WalkSpeed + State.WalkDelay))
        {
            State.WalkTick = _runtime.TickCount; State.WalkDelay = 0;
            if (ObjMon2Rules.Elapsed(State.HitTick, _runtime.TickCount) >= State.NextHitTime)
            { State.HitTick = _runtime.TickCount; _runtime.SearchTarget(State); if (State.Target is not null) RequestChild(); }
            ObjMon2Rules.PruneChildren(State);
        }
        _runtime.BaseRun(State);
    }
}

public sealed class TSpiderHouseMonster
{
    private readonly IObjMon2Runtime _runtime;
    public MonsterActor State { get; }
    public string ChildMonsterName { get; set; } = string.Empty;
    public TSpiderHouseMonster(IObjMon2Runtime runtime, MonsterActor? state = null)
    {
        _runtime = runtime; State = state ?? new MonsterActor(); State.ViewRange = 9;
        State.SearchTime = (uint)(State.RandomSource.Next(1500) + 2500);
        State.SearchTick = 0;
        State.StickMode = true;
    }
    public void RequestChild()
    {
        if (State.Children.Count >= 15) return;
        _runtime.SendRef(State, ObjMon2Rules.RM_HIT, State.Direction, State.Position);
        ObjMon2Rules.SendDelayMessage(_runtime, State, ObjMon2Rules.RM_ZEN_BEE, 0,
            new MonsterPoint(0, 0), 0, null, 500);
    }
    public void OnSpawnMessage()
    {
        var spawnAt = new MonsterPoint(State.Position.X, State.Position.Y + 1);
        if (_runtime.CanWalk(State, spawnAt, true))
        {
            var before = State.Children.Count;
            _runtime.SpawnMonster(State, ChildMonsterName, spawnAt, State.Target);
            if (State.Children.Count > before && State.Target is not null)
                _runtime.SetActorTarget(State.Children[^1], State.Target);
        }
    }
    public void Run()
    {
        if (!State.Ghost && !State.Dead && _runtime.CanMove(State) &&
            ObjMon2Rules.Elapsed(State.WalkTick, _runtime.TickCount) >=
            unchecked(State.WalkSpeed + State.WalkDelay))
        {
            State.WalkTick = _runtime.TickCount; State.WalkDelay = 0;
            if (ObjMon2Rules.Elapsed(State.HitTick, _runtime.TickCount) >= State.NextHitTime)
            { State.HitTick = _runtime.TickCount; _runtime.SearchTarget(State); if (State.Target is not null) RequestChild(); }
            ObjMon2Rules.PruneChildren(State);
        }
        _runtime.BaseRun(State);
    }
}

public sealed class TExplosionSpider
{
    private readonly IObjMon2Runtime _runtime;
    public MonsterActor State { get; }
    public TExplosionSpider(IObjMon2Runtime runtime, MonsterActor? state = null)
    {
        _runtime = runtime;
        State = state ?? new MonsterActor();
        State.ViewRange = 5;
        State.SearchTime = (uint)(State.RandomSource.Next(1500) + 2500);
        State.SearchTick = 0;
        State.LifespanTick = runtime.TickCount;
    }
    public bool AttackTarget()
    {
        MonsterActor? target = State.Target;
        if (target is null) return false;
        if (_runtime.GetAttackDirection(State, target, out _))
        {
            uint now = _runtime.TickCount;
            if (ObjMon2Rules.Elapsed(State.HitTick, now) >
                unchecked(State.NextHitTime + State.HitDelay))
            {
                State.HitTick = now;
                State.HitDelay = 0;
                State.TargetFocusTick = now;
                Explode();
            }
            return true;
        }
        if (ObjMon2Rules.SameMap(target, State)) _runtime.SetTargetPoint(State, target.Position);
        else ObjMon2Rules.ClearTargetCreat(_runtime, State);
        return false;
    }
    public bool IsProperTarget(MonsterActor target) =>
        ObjMon2Rules.IsTargetProper(_runtime, State, target);
    public void Run()
    {
        if (!State.Dead && !State.Ghost)
        {
            uint now = _runtime.TickCount;
            if (ObjMon2Rules.RawElapsed(State.LifespanTick, now) > 60_000)
            {
                State.LifespanTick = now;
                Explode();
            }
            uint searchElapsed = ObjMon2Rules.RawElapsed(State.SearchTick, now);
            if (searchElapsed > State.SearchTime ||
                (searchElapsed > 1000 && State.Target is null))
            {
                State.SearchTick = now;
                _runtime.SearchTarget(State);
            }
        }
        _runtime.BaseRun(State);
    }

    private void Explode()
    {
        State.HitPoints = 0;
        int power = ObjMon2Rules.RollSourceDamage(State, State.RandomSource);
        var targets = new List<MonsterActor>();
        foreach (MonsterActor? candidate in _runtime.VisibleActors(State))
        {
            if (candidate is null || candidate.Dead || candidate.Ghost ||
                ObjMon2Rules.IsOfflineSuppressed(candidate, _runtime) ||
                !IsProperTarget(candidate))
                continue;
            if (ObjMon2Rules.AbsDifference32(State.Position.X, candidate.Position.X) <= 1 &&
                ObjMon2Rules.AbsDifference32(State.Position.Y, candidate.Position.Y) <= 1)
                targets.Add(candidate);
        }
        _runtime.PerformAreaAttack(State, targets, power);
    }
}

public class TGuardUnit
{
    protected readonly IObjMon2Runtime Runtime;
    protected IObjMon2RuntimeExtension? Extension => Runtime as IObjMon2RuntimeExtension;
    public MonsterActor State { get; }
    public TGuardUnit(IObjMon2Runtime runtime, MonsterActor? state = null) { Runtime = runtime; State = state ?? new MonsterActor(); }
    public virtual bool IsProperTarget(MonsterActor target) => IsGuardUnitTarget(target);
    protected bool IsGuardUnitTarget(MonsterActor target)
    {
        bool result = false;
        MonsterCastle? castle = State.Castle;
        if (castle is not null)
        {
            if (ReferenceEquals(State.LastHitter, target)) result = true;
            if (target.Bo2B0)
            {
                if (ObjMon2Rules.RawElapsed(target.Bo2B4Tick, Runtime.TickCount) < 120_000) result = true;
                else target.Bo2B0 = false;
                if (target.Castle is not null) { target.Bo2B0 = false; result = false; }
            }
            if (castle.UnderWar) result = true;
            MonsterGuild? guild = castle.MasterGuild;
            if (guild is not null)
            {
                MonsterActor? owner = target.Master;
                if (owner is null)
                {
                    if (IsRelatedGuild(guild, target.Guild) &&
                        !ReferenceEquals(State.LastHitter, target))
                        result = false;
                }
                else
                {
                    if (IsRelatedGuild(guild, owner.Guild) &&
                        !ReferenceEquals(State.LastHitter, owner) &&
                        !ReferenceEquals(State.LastHitter, target))
                        result = false;
                }
            }
            if (target.Admin || target.TemporaryAdmin || target.StoneMode || target.RaceServer is >= 10 and < 50 ||
                ReferenceEquals(target, State) || ReferenceEquals(target.Castle, castle)) result = false;
            return result;
        }
        if (ReferenceEquals(State.LastHitter, target)) result = true;
        if (target.Target?.RaceServer == ObjMon2Rules.ArcherGuard) result = true;
        if (ObjMon2Rules.IsSmartActor(target) && target.PkLevel >= 2) result = true;
        if (target.Admin || target.TemporaryAdmin || target.StoneMode || ReferenceEquals(target, State)) result = false;
        return result;
    }
    protected bool IsArcherGuardTarget(MonsterActor target, bool pkMode, int pkThreshold)
    {
        bool result = false;
        if (pkMode)
        {
            if (ReferenceEquals(State.LastHitter, target)) result = true;
            if (target.Target?.RaceServer == ObjMon2Rules.ArcherGuard) result = true;
            if (ObjMon2Rules.IsSmartActor(target) && target.PkPoint <= pkThreshold) result = true;
        }
        else
        {
            result = IsGuardUnitTarget(target);
        }
        if (target.Admin || target.TemporaryAdmin || target.StoneMode || ReferenceEquals(target, State)) result = false;
        return result;
    }
    public virtual void Struck(MonsterActor? hitter)
    {
        Runtime.BaseStruck(State, hitter);
        if (State.Castle is not null) { State.Bo2B0 = true; State.Bo2B4Tick = Runtime.TickCount; }
    }
    private bool IsRelatedGuild(MonsterGuild guild, MonsterGuild? other) =>
        other is not null && (ReferenceEquals(guild, other) || Runtime.IsAllyGuild(guild, other));
}

public class TArcherGuard : TGuardUnit
{
    public bool PkMode { get; set; }
    public int PkThreshold { get; set; }
    public TArcherGuard(IObjMon2Runtime runtime, MonsterActor? state = null) : base(runtime, state)
    {
        State.ViewRange = 12;
        State.WantRefMessage = true;
        State.Castle = null;
        State.GuardDirection = -1;
        State.RaceServer = ObjMon2Rules.ArcherGuard;
        PkMode = false;
        PkThreshold = 0;
    }
    public void Initialize() { }
    public void Initialize(bool pkMode, int threshold) { PkMode = pkMode; PkThreshold = threshold; }
    public void Initialize(Func<string, int, (bool PkMode, int PkThreshold)> resolvePkMon)
    {
        (bool pkMode, int pkThreshold) = resolvePkMon(State.Name, PkThreshold);
        Initialize(pkMode, pkThreshold);
    }
    public override bool IsProperTarget(MonsterActor target) =>
        IsArcherGuardTarget(target, PkMode, PkThreshold);
    public MonsterActor? AcquireTarget(IEnumerable<MonsterActor?> visible)
    {
        MonsterActor? target = SelectTarget(visible);
        if (target is null) ObjMon2Rules.ClearTargetCreat(Runtime, State);
        else Runtime.SetTarget(State, target);
        return target;
    }

    public virtual void Run()
    {
        int code = 0;
        try
        {
            if (!State.Dead && !State.Ghost && Runtime.CanMove(State))
            {
                code = 1;
                if (ObjMon2Rules.Elapsed(State.WalkTick, Runtime.TickCount) >=
                    unchecked(State.WalkSpeed + State.WalkDelay))
                {
                    code = 2;
                    State.WalkTick = Runtime.TickCount;
                    State.WalkDelay = 0;
                    code = 3;
                    MonsterActor? selected = null;
                    int bestDistance = 9_999;
                    code = 4;
                    foreach (MonsterActor? candidate in Runtime.VisibleActors(State))
                    {
                        code = 5;
                        code = 6;
                        if (candidate is null)
                            continue;
                        code = 7;
                        if (candidate.Dead || candidate.Ghost)
                            continue;
                        code = 8;
                        if (candidate.RaceServer is ObjMon2Rules.Truck or
                            ObjMon2Rules.ArcherGuard or ObjMon2Rules.MoveArcherGuard)
                            continue;
                        code = 9;
                        if (IsProperTarget(candidate))
                        {
                            code = 10;
                            int distance = ObjMon2Rules.ManhattanDistance32(State, candidate);
                            if (distance < bestDistance)
                            {
                                bestDistance = distance;
                                selected = candidate;
                            }
                        }
                    }
                    code = 11;
                    if (selected is not null)
                    {
                        code = 12;
                        Runtime.SetTarget(State, selected);
                    }
                    else
                    {
                        code = 13;
                        ObjMon2Rules.ClearTargetCreat(Runtime, State);
                    }
                }

                code = 14;
                if (State.Target is { } target)
                {
                    code = 15;
                    if (ObjMon2Rules.Elapsed(State.HitTick, Runtime.TickCount) >= State.NextHitTime)
                    {
                        code = 16;
                        State.HitTick = Runtime.TickCount;
                        code = 17;
                        PerformGuardAttack(target);
                    }
                }
                else
                {
                    code = 18;
                    if (State.GuardDirection >= 0 && State.Direction != State.GuardDirection)
                    {
                        code = 19;
                        Runtime.TurnTo(State, State.GuardDirection);
                    }
                }
            }
            code = 20;
            Runtime.BaseRun(State);
        }
        catch
        {
            Runtime.LogError($"[Exception] TArcherGuard:Run Error; Code={code}");
        }
    }

    protected MonsterActor? SelectTarget(IEnumerable<MonsterActor?> visible)
    {
        MonsterActor? selected = null;
        int bestDistance = 9_999;
        foreach (MonsterActor? candidate in visible)
        {
            if (candidate is null || candidate.Dead || candidate.Ghost)
                continue;
            if (candidate.RaceServer is ObjMon2Rules.Truck or ObjMon2Rules.ArcherGuard or ObjMon2Rules.MoveArcherGuard)
                continue;
            if (!IsProperTarget(candidate))
                continue;
            int distance = ObjMon2Rules.ManhattanDistance32(State, candidate);
            if (distance < bestDistance)
            {
                selected = candidate;
                bestDistance = distance;
            }
        }
        return selected;
    }

    protected void PerformGuardAttack(MonsterActor target)
    {
        State.Direction = ObjMon2Rules.GetNextDirection(State.Position, target.Position);
        Runtime.PerformAttack(State, target, (byte)State.Direction);
        Runtime.SendRef(State, ObjMon2Rules.RM_FLYAXE, State.Direction, State.Position, target.NativeId);
    }
}

public sealed class TArcherPolice : TArcherGuard
{
    public TArcherPolice(IObjMon2Runtime runtime, MonsterActor? state = null) : base(runtime, state)
    {
        State.RaceServer = ObjMon2Rules.ArcherPolice;
    }
}

public sealed class TMoveArcherGuard : TGuardUnit
{
    public bool PkMode { get; set; }
    public int PkThreshold { get; set; }
    public TMoveArcherGuard(IObjMon2Runtime runtime, MonsterActor? state = null) : base(runtime, state)
    {
        State.ViewRange = 12;
        State.WantRefMessage = true;
        State.Castle = null;
        State.GuardDirection = -1;
        State.RaceServer = ObjMon2Rules.ArcherGuard;
        PkMode = false;
        PkThreshold = 0;
        State.TargetPosition = new(-1, -1);
        State.PatrolIndex = 0;
        State.KeepCount = 0;
        State.KeepMaxCount = 0;
    }
    public void Initialize() { }
    public void Initialize(bool pkMode, int threshold) { PkMode = pkMode; PkThreshold = threshold; }
    public void Initialize(Func<string, int, (bool PkMode, int PkThreshold)> resolvePkMon)
    {
        (bool pkMode, int pkThreshold) = resolvePkMon(State.Name, PkThreshold);
        Initialize(pkMode, pkThreshold);
    }
    public override bool IsProperTarget(MonsterActor target) =>
        IsArcherGuardTarget(target, PkMode, PkThreshold);
    public bool AcquirePatrolTarget()
    {
        MonsterActor? candidate = SelectPatrolTarget(Runtime.VisibleActors(State));
        Runtime.SetTarget(State, candidate);
        return candidate is not null;
    }
    public void Run()
    {
        if (!State.Dead && !State.Ghost && Runtime.CanMove(State))
        {
            uint now = Runtime.TickCount;
            if (ObjMon2Rules.Elapsed(State.WalkTick, now) >=
                unchecked(State.WalkSpeed + State.WalkDelay))
            {
                State.WalkDelay = 0;
                Runtime.SetTarget(State, SelectPatrolTarget(Runtime.VisibleActors(State)));
            }

            if (State.Target is { } target)
            {
                now = Runtime.TickCount;
                if (ObjMon2Rules.Elapsed(State.HitTick, now) >= State.NextHitTime)
                {
                    State.HitTick = now;
                    PerformGuardAttack(target);
                }
            }
            else
            {
                RunPatrolStep();
            }
        }
        Runtime.BaseRun(State);
    }
    public void RunPatrolStep()
    {
        if (State.Target is not null) return;
        if (State.PatrolPoints.Count <= 1) return;
        if (State.WalkWaitLocked &&
            ObjMon2Rules.RawWaitElapsedGreater(State.WalkWaitTick, Runtime.TickCount, State.WalkWait))
            State.WalkWaitLocked = false;
        if (Runtime.MoveGuardPicksItems) Runtime.PickUpGuardItem(State);
        if (State.WalkWaitLocked) return;

        uint now = Runtime.TickCount;
        if (ObjMon2Rules.Elapsed(State.WalkTick, now) <=
            unchecked(State.WalkSpeed + State.WalkDelay))
            return;

        State.WalkTick = now;
        State.WalkDelay = 0;
        State.WalkCount = unchecked(State.WalkCount + 1);
        if (State.WalkCount > State.WalkStep)
        {
            State.WalkCount = 0;
            State.WalkWaitLocked = true;
            State.WalkWaitTick = now;
        }

        if (State.TargetPosition.X != -1 &&
            (State.Position == State.TargetPosition || State.KeepCount > State.KeepMaxCount))
            Runtime.SetTargetPoint(State, new MonsterPoint(-1, -1));

        if (State.TargetPosition.X == -1)
        {
            int nextIndex = unchecked(State.PatrolIndex + 1);
            int high = State.PatrolPoints.Count - 1;
            if (nextIndex > high) nextIndex = 0;
            if (nextIndex < 0) nextIndex = 0;
            State.PatrolIndex = nextIndex;
            MonsterPoint destination = State.PatrolPoints[nextIndex];
            Runtime.SetTargetPoint(State, destination);
            int keepMax = Math.Max(
                ObjMon2Rules.AbsDifference32(State.Position.X, destination.X),
                ObjMon2Rules.AbsDifference32(State.Position.Y, destination.Y));
            int extra = (int)Math.Round(keepMax * 0.5, MidpointRounding.ToEven);
            State.KeepMaxCount = unchecked(keepMax + extra);
            State.KeepCount = 0;
        }

        if (State.TargetPosition.X != -1)
        {
            Runtime.GotoTarget(State);
            State.KeepCount = unchecked(State.KeepCount + 1);
        }
    }

    private void PerformGuardAttack(MonsterActor target)
    {
        State.Direction = ObjMon2Rules.GetNextDirection(State.Position, target.Position);
        Runtime.PerformAttack(State, target, (byte)State.Direction);
        Runtime.SendRef(State, ObjMon2Rules.RM_FLYAXE, State.Direction, State.Position, target.NativeId);
    }

    private MonsterActor? SelectPatrolTarget(IEnumerable<MonsterActor?> visible)
    {
        MonsterActor? selected = null;
        int bestDistance = 9_999;
        foreach (MonsterActor? candidate in visible)
        {
            if (candidate is null || candidate.Dead)
                continue;
            if (candidate.RaceServer is ObjMon2Rules.Truck or ObjMon2Rules.Guard or
                ObjMon2Rules.ArcherGuard or ObjMon2Rules.MoveArcherGuard)
                continue;
            if (!IsProperTarget(candidate))
                continue;
            int distance = ObjMon2Rules.ManhattanDistance32(State, candidate);
            if (distance < bestDistance)
            {
                selected = candidate;
                bestDistance = distance;
            }
        }
        return selected;
    }
}

public sealed class TDevilkingArcherGuard : TGuardUnit
{
    public TDevilkingArcherGuard(IObjMon2Runtime runtime, MonsterActor? state = null) : base(runtime, state)
    {
        State.ViewRange = 12;
        State.WantRefMessage = true;
        State.Castle = null;
        State.GuardDirection = -1;
        State.RaceServer = ObjMon2Rules.DevilkingArcher;
    }
    public override bool IsProperTarget(MonsterActor target) =>
        target.RaceServer == ObjMon2Rules.DevilkingMonster ||
        (target.RaceServer == ObjMon2Rules.CustomDevilkingMonster && target.RaceImage == ObjMon2Rules.CustomDevilkingImage);

    public void Run()
    {
        if (State.Master is { } master && !ObjMon2Rules.SameMap(State, master))
        {
            Runtime.MakeGhost(State);
            return;
        }

        if (!State.Dead && !State.Ghost && Runtime.CanMove(State))
        {
            uint now = Runtime.TickCount;
            if (ObjMon2Rules.Elapsed(State.WalkTick, now) >=
                unchecked(State.WalkSpeed + State.WalkDelay))
            {
                State.WalkTick = now;
                State.WalkDelay = 0;
                MonsterActor? selected = SelectTarget(Runtime.VisibleActors(State));
                if (selected is null) ObjMon2Rules.ClearTargetCreat(Runtime, State);
                else Runtime.SetTarget(State, selected);
            }

            if (State.Target is { } target)
            {
                now = Runtime.TickCount;
                if (ObjMon2Rules.Elapsed(State.HitTick, now) >= State.NextHitTime)
                {
                    State.HitTick = now;
                    PerformGuardAttack(target);
                }
            }
            else if (State.GuardDirection >= 0 && State.Direction != State.GuardDirection)
            {
                Runtime.TurnTo(State, State.GuardDirection);
            }
        }
        Runtime.BaseRun(State);
    }

    private MonsterActor? SelectTarget(IEnumerable<MonsterActor?> visible)
    {
        MonsterActor? selected = null;
        int bestDistance = 9_999;
        foreach (MonsterActor? candidate in visible)
        {
            if (candidate is null || candidate.Dead ||
                ObjMon2Rules.IsOfflineSuppressed(candidate, Runtime) ||
                !IsProperTarget(candidate))
                continue;
            int distance = ObjMon2Rules.ManhattanDistance32(State, candidate);
            if (distance < bestDistance)
            {
                selected = candidate;
                bestDistance = distance;
            }
        }
        return selected;
    }

    private void PerformGuardAttack(MonsterActor target)
    {
        State.Direction = ObjMon2Rules.GetNextDirection(State.Position, target.Position);
        Runtime.PerformAttack(State, target, (byte)State.Direction);
        Runtime.SendRef(State, ObjMon2Rules.RM_FLYAXE, State.Direction, State.Position, target.NativeId);
    }
}

public sealed class TIcicleMonster : TGuardUnit
{
    public bool PkMode { get; set; }
    public int PkThreshold { get; set; }
    public TIcicleMonster(IObjMon2Runtime runtime, MonsterActor? state = null) : base(runtime, state)
    {
        State.ViewRange = 8;
        State.WantRefMessage = true;
        State.Castle = null;
        State.GuardDirection = -1;
        PkMode = false;
        PkThreshold = 0;
    }
    public void Initialize() { }
    public void Initialize(bool pkMode, int threshold) { PkMode = pkMode; PkThreshold = threshold; }
    public override bool IsProperTarget(MonsterActor target)
    {
        if (!ObjMon2Rules.IsImmuneTarget(target, State) &&
            (ReferenceEquals(State.LastHitter, target) || target.Target?.RaceServer == ObjMon2Rules.ArcherGuard || ObjMon2Rules.IsSmartActor(target)))
            return true;
        return false;
    }
    public MonsterActor? AcquireTarget()
    {
        MonsterActor? selected = SelectTarget(Runtime.VisibleActors(State));
        if (selected is null) ObjMon2Rules.ClearTargetCreat(Runtime, State);
        else Runtime.SetTarget(State, selected);
        return selected;
    }
    public void Run()
    {
        if (!State.Dead && !State.Ghost && Runtime.CanMove(State))
        {
            uint now = Runtime.TickCount;
            if (ObjMon2Rules.Elapsed(State.WalkTick, now) >=
                unchecked(State.WalkSpeed + State.WalkDelay))
            {
                State.WalkTick = now;
                State.WalkDelay = 0;
                MonsterActor? selected = SelectTarget(Runtime.VisibleActors(State));
                if (selected is null) ObjMon2Rules.ClearTargetCreat(Runtime, State);
                else Runtime.SetTarget(State, selected);
            }

            if (State.Target is { } target)
            {
                now = Runtime.TickCount;
                if (ObjMon2Rules.Elapsed(State.HitTick, now) >= State.NextHitTime)
                {
                    State.HitTick = now;
                    State.Direction = ObjMon2Rules.GetNextDirection(State.Position, target.Position);
                    Runtime.PerformAttack(State, target, (byte)State.Direction);
                    Runtime.SendRef(State, ObjMon2Rules.RM_LIGHTING, 1, State.Position, target.NativeId);
                }
            }
            else if (State.GuardDirection >= 0 && State.Direction != State.GuardDirection)
            {
                Runtime.TurnTo(State, State.GuardDirection);
            }
        }
        Runtime.BaseRun(State);
    }

    private MonsterActor? SelectTarget(IEnumerable<MonsterActor?> visible)
    {
        MonsterActor? selected = null;
        int bestDistance = 10;
        foreach (MonsterActor? candidate in visible)
        {
            if (candidate is null || candidate.Dead ||
                candidate.RaceServer == ObjMon2Rules.Truck ||
                ObjMon2Rules.IsOfflineSuppressed(candidate, Runtime) ||
                !IsProperTarget(candidate))
                continue;
            int distance = ObjMon2Rules.ManhattanDistance32(State, candidate);
            if (distance < bestDistance)
            {
                selected = candidate;
                bestDistance = distance;
            }
        }
        return selected;
    }
}

public sealed class TCastleDoor : TGuardUnit
{
    public TCastleDoor(IObjMon2Runtime runtime, MonsterActor? state = null)
        : base(runtime, state)
    {
        State.Animal = false;
        State.StickMode = true;
        State.Opened = false;
        State.AntiPoison = 200;
    }
    public void Initialize() { }
    public void SetMapFlags(int flag)
    {
        MonsterPoint p = State.Position;
        var alwaysBlocked = new[] { new MonsterPoint(p.X, p.Y - 2), new MonsterPoint(p.X + 1, p.Y - 1), new MonsterPoint(p.X + 1, p.Y - 2) };
        foreach (MonsterPoint q in alwaysBlocked) Runtime.SetMapFlag(State, q, true);
        bool closed = flag != 1;
        var footprint = new[] { p, new(p.X, p.Y - 1), new(p.X, p.Y - 2), new(p.X + 1, p.Y - 1), new(p.X + 1, p.Y - 2), new(p.X - 1, p.Y), new(p.X - 2, p.Y), new(p.X - 1, p.Y - 1), new(p.X - 1, p.Y + 1) };
        foreach (MonsterPoint q in footprint) Runtime.SetMapFlag(State, q, closed);
        if (flag == 0) foreach (MonsterPoint q in alwaysBlocked) Runtime.SetMapFlag(State, q, false);
    }
    public void Open()
    {
        if (State.Dead) return;
        State.Direction = 7; Runtime.SendRef(State, ObjMon2Rules.RM_DIGUP, State.Direction, State.Position);
        State.Opened = true; State.StoneMode = true; SetMapFlags(0);
        State.Bo2B9 = false;
    }
    public void Close()
    {
        if (State.Dead) return;
        State.Direction = unchecked((byte)ObjMon2Rules.StructureFrame(
            State.HitPoints, State.MaxHitPoints, 3));
        if (State.Direction - 3 >= 0) State.Direction = 0;
        Runtime.SendRef(State, ObjMon2Rules.RM_DIGDOWN, State.Direction, State.Position);
        State.Opened = false; State.StoneMode = false; SetMapFlags(1);
        State.Bo2B9 = true;
    }
    public void Die()
    {
        Runtime.BaseDie(State); State.DeathTick = Runtime.TickCount; SetMapFlags(2);
    }
    public void RefStatus()
    {
        int frame = ObjMon2Rules.StructureFrame(State.HitPoints, State.MaxHitPoints, 3);
        if (frame - 3 >= 0) frame = 0;
        State.Direction = unchecked((byte)frame);
        Runtime.SendRef(State, ObjMon2Rules.RM_ALIVE, State.Direction, State.Position);
    }
    public void Run()
    {
        if (State.Dead && State.Castle is not null) State.DeathTick = Runtime.TickCount;
        else State.HealthTick = 0;
        if (!State.Opened)
        {
            int frame = ObjMon2Rules.StructureFrame(State.HitPoints, State.MaxHitPoints, 3);
            if (State.Direction != frame && frame < 3)
            {
                State.Direction = unchecked((byte)frame);
                Runtime.SendRef(State, ObjMon2Rules.RM_TURN, State.Direction, State.Position);
            }
        }
        Runtime.BaseRun(State);
    }
}

public sealed class TWallStructure : TGuardUnit
{
    public TWallStructure(IObjMon2Runtime runtime, MonsterActor? state = null)
        : base(runtime, state)
    {
        State.Animal = false;
        State.StickMode = true;
        State.MapFlagSet = false;
        State.AntiPoison = 200;
    }
    public void Initialize() { State.Direction = 0; }
    public void RefStatus()
    {
        int frame = ObjMon2Rules.StructureFrame(State.HitPoints, State.MaxHitPoints, 4);
        if (frame >= 5) frame = 0;
        State.Direction = unchecked((byte)frame);
        Runtime.SendRef(State, ObjMon2Rules.RM_ALIVE, State.Direction, State.Position);
    }
    public void Die()
    {
        if (State.Direction != 4) { State.Direction = 4; Runtime.SendRef(State, ObjMon2Rules.RM_DIGUP, 4, State.Position); }
        Runtime.BaseDie(State); State.DeathTick = Runtime.TickCount;
    }
    public void Run()
    {
        if (State.Dead)
        {
            State.DeathTick = Runtime.TickCount;
            if (State.MapFlagSet) { Runtime.SetMapFlag(State, State.Position, true); State.MapFlagSet = false; }
        }
        else
        {
            State.HealthTick = 0;
            if (!State.MapFlagSet) { Runtime.SetMapFlag(State, State.Position, false); State.MapFlagSet = true; }
        }
        int frame = ObjMon2Rules.StructureFrame(State.HitPoints, State.MaxHitPoints, 4);
        if (State.Direction != frame && frame < 5)
        {
            State.Direction = unchecked((byte)frame);
            Runtime.SendRef(State, ObjMon2Rules.RM_DIGUP, State.Direction, State.Position);
        }
        Runtime.BaseRun(State);
    }
}

public sealed class TSoccerBall
{
    private readonly IObjMon2Runtime _runtime;
    public MonsterActor State { get; }
    public int RemainingSteps { get; private set; }
    public TSoccerBall(IObjMon2Runtime runtime, MonsterActor? state = null)
    { _runtime = runtime; State = state ?? new MonsterActor(); State.Animal = false; State.SuperMan = true; State.TargetPosition = new(-1, -1); }
    public void Struck(MonsterActor? hitter)
    {
        if (hitter is null) return;
        State.Direction = hitter.Direction;
        int nextSteps = unchecked(State.RandomSource.Next(4) + unchecked(RemainingSteps + 4));
        RemainingSteps = Math.Min(20, nextSteps);
        _runtime.GetNextPosition(State, State.Position, State.Direction, RemainingSteps, out MonsterPoint target);
        _runtime.SetTargetPoint(State, target);
    }
    public void Run()
    {
        try
        {
            if (RemainingSteps > 0 && _runtime.GetNextPosition(State, State.Position, State.Direction, 1, out MonsterPoint next) &&
                _runtime.CanWalk(State, next, false))
                State.Direction = (State.Direction + 4) & 7;
            else if (RemainingSteps <= 0)
                State.TargetPosition = new MonsterPoint(-1, State.TargetPosition.Y);
            if (State.TargetPosition.X != -1)
            {
                _runtime.GotoTarget(State);
                if (State.TargetPosition == State.Position) RemainingSteps = 0;
                if (RemainingSteps > 0) RemainingSteps--;
            }
        }
        catch
        {
            _runtime.LogError("TSoccerBall.Run");
        }
        _runtime.BaseRun(State);
    }
}

public sealed class TExperienceMon
{
    private readonly IObjMon2Runtime _runtime;
    public MonsterActor State { get; }
    public TExperienceMon(IObjMon2Runtime runtime, MonsterActor? state = null)
    { _runtime = runtime; State = state ?? new MonsterActor(); State.Animal = false; State.SuperMan = true; }
    public void GiveHitterExp(MonsterActor? hitter, bool isMagic)
    {
        uint fightExperience = unchecked((uint)State.FightExperience);
        if (fightExperience == 0 || hitter is null) return;
        bool awards = State.ExperienceMode == 0 ||
                      (State.ExperienceMode == 1 && !isMagic) ||
                      (State.ExperienceMode == 2 && isMagic);
        if (!awards) return;
        if (hitter.RaceServer == ObjMon2Rules.Player)
            ObjMon2Rules.AwardExperience(_runtime, hitter, fightExperience, false);
        else if (hitter.RaceServer == ObjMon2Rules.Hero && hitter.Master is { } master)
            ObjMon2Rules.AwardExperience(_runtime, master, fightExperience, true);
    }
    public void Struck(MonsterActor? hitter) => _runtime.BaseStruck(State, hitter);
}

public sealed class TGuardMonster
{
    private readonly IObjMon2Runtime _runtime;
    private IObjMon2RuntimeExtension? Extension => _runtime as IObjMon2RuntimeExtension;
    public MonsterActor State { get; }
    public TGuardMonster(IObjMon2Runtime runtime, MonsterActor? state = null)
    {
        _runtime = runtime;
        State = state ?? new MonsterActor();
        State.ViewRange = 7;
        State.CanMoveMode = false;
    }
    public bool IsProperTarget(MonsterActor target) =>
        ObjMon2Rules.IsTargetProper(_runtime, State, target);
    public bool AttackTarget()
    {
        MonsterActor? target = State.Target;
        if (target is null || target.ObjectGameKind != ObjMon2Rules.OBJ_ACTOR) return false;
        if (!ObjMon2Rules.SameMap(target, State))
        {
            ObjMon2Rules.ClearTargetCreat(_runtime, State);
            return false;
        }
        uint now = _runtime.TickCount;
        if (ObjMon2Rules.Elapsed(State.HitTick, now) >
            unchecked(State.NextHitTime + State.HitDelay))
        {
            State.HitTick = now; State.HitDelay = 0; State.TargetFocusTick = now;
            MonsterPoint old = State.Position; int oldDir = State.Direction;
            State.Position = _runtime.GetBackPosition(target);
            State.Direction = ObjMon2Rules.GetNextDirection(State.Position, target.Position);
            _runtime.SendRef(State, ObjMon2Rules.RM_HIT, State.Direction, State.Position);
            _runtime.PerformAttack(State, target, (byte)State.Direction);
            target.LastHitter = State;
            target.ExperienceHitter = null;
            State.Position = old; State.Direction = oldDir; _runtime.TurnTo(State, oldDir);
            Extension?.BreakHolySeizeMode(State);
        }
        return true;
    }
    public void Run()
    {
        _runtime.BaseRun(State);
        if (State.Dead || State.Ghost) return;
        if (State.Target is { } current &&
            (ObjMon2Rules.AbsDifference32(current.Position.X, State.Position.X) > 8 ||
             ObjMon2Rules.AbsDifference32(current.Position.Y, State.Position.Y) > 8 ||
             !ObjMon2Rules.SameMap(current, State)))
            ObjMon2Rules.ClearTargetCreat(_runtime, State);

        int errorCode = 0;
        try
        {
            if (State.Master is { } master)
            {
                if (!ObjMon2Rules.SameMap(State, master))
                {
                    if (Extension?.IsGuardianLevelMap(State) == true)
                    {
                        _runtime.MakeGhost(State);
                        return;
                    }
                    if (Extension?.IsMirrorMap(State) == true)
                    {
                        _runtime.SpaceMove(State, master.MapName, State.TargetPosition, 1);
                        return;
                    }
                }
                if (master.SlaveRelax) return;
            }

            uint now = _runtime.TickCount;
            if (State.WalkWaitLocked &&
                ObjMon2Rules.RawWaitElapsedGreater(State.WalkWaitTick, now, State.WalkWait))
                State.WalkWaitLocked = false;
            bool canWalkNow = ObjMon2Rules.Elapsed(State.WalkTick, now) >
                              unchecked(State.WalkSpeed + State.WalkDelay);
            if (!State.WalkWaitLocked && State.CanMoveMode)
            {
                if (canWalkNow)
                {
                    State.WalkTick = now; State.WalkDelay = 0;
                    State.WalkCount = unchecked(State.WalkCount + 1);
                    if (State.WalkCount > State.WalkStep)
                    { State.WalkCount = 0; State.WalkWaitLocked = true; State.WalkWaitTick = now; }
                }
                if (canWalkNow && State.Master is { } owner)
                {
                    if (State.Target is { } target &&
                        (ObjMon2Rules.AbsDifference32(target.Position.X, owner.Position.X) > 20 ||
                         ObjMon2Rules.AbsDifference32(target.Position.Y, owner.Position.Y) > 20 ||
                         !ObjMon2Rules.SameMap(target, owner)))
                        ObjMon2Rules.ClearTargetCreat(_runtime, State);
                    if (State.Target is null)
                    {
                        MonsterPoint p = _runtime.GetBackPosition(owner);
                        if (ObjMon2Rules.AbsDifference32(State.TargetPosition.X, p.X) > 1 ||
                            ObjMon2Rules.AbsDifference32(State.TargetPosition.Y, p.Y) > 1)
                            _runtime.SetTargetPoint(State, p);
                        if (ObjMon2Rules.AbsDifference32(State.Position.X, p.X) <= 2 &&
                            ObjMon2Rules.AbsDifference32(State.Position.Y, p.Y) <= 2 &&
                            State.Position.X != owner.Position.X &&
                            State.Position.Y != owner.Position.Y &&
                            Extension?.HasMovingObject(State, p, true) == true)
                        {
                            _runtime.SetTargetPoint(State, State.Position);
                        }
                    }
                    if ((!ObjMon2Rules.SameMap(State, owner) ||
                         ObjMon2Rules.AbsDifference32(State.Position.X, owner.Position.X) > 20 ||
                         ObjMon2Rules.AbsDifference32(State.Position.Y, owner.Position.Y) > 20) &&
                        State.TargetPosition.X != -1 && State.TargetPosition.Y != -1)
                        _runtime.SpaceMove(State, owner.MapName, State.TargetPosition, 1);
                }
                if (canWalkNow)
                {
                    if (State.TargetPosition.X != -1) _runtime.GotoTarget(State);
                    else if (State.Target is null) _runtime.Wonder(State);
                }
            }

            now = _runtime.TickCount;
            if (ObjMon2Rules.Elapsed(State.HitTick, now) >
                unchecked(State.NextHitTime + State.HitDelay))
            {
                errorCode = 0;
                State.HitDelay = 0;
                foreach (MonsterActor? candidate in _runtime.VisibleActors(State))
                {
                    if (candidate is null || candidate.Dead ||
                        candidate.RaceServer is ObjMon2Rules.Truck or ObjMon2Rules.ArcherGuard or ObjMon2Rules.MoveArcherGuard)
                        continue;
                    if (_runtime.GuardIgnoresPlayerMonsters &&
                        candidate.RaceServer == ObjMon2Rules.PlayerMonster)
                        continue;
                    if (candidate.IsGamePet &&
                        (_runtime.DisableGuardAttackPets || candidate.DisableAttackPet))
                        continue;
                    errorCode = 3;
                    if (!IsProperTarget(candidate))
                        continue;
                    errorCode = 4;
                    _runtime.SetTarget(State, candidate);
                    break;
                }
            }
            errorCode = 5;
            if (State.Target is not null) AttackTarget();
        }
        catch
        {
            _runtime.LogError($"TGuardMonster.Run Error, ErrCode = {errorCode}");
        }
    }
}

// Port coverage: TStickMonster/TBigHeartMonster/TBeeQueen/TSpiderHouseMonster/
// TExplosionSpider/TGuardUnit/TArcherGuard/TMoveArcherGuard/TDevilkingArcherGuard/
// TIcicleMonster/TCastleDoor/TWallStructure/TSoccerBall/TExperienceMon/TGuardMonster.
// Direct damage, absorption, rebound, paralysis rolls inside PerformAttack, native
// visible-list storage, and serialized combat packets remain host responsibilities.
