// First-pass managed port of the self-contained behavior in ObjMon2.pas.
// The Delphi unit contains thirteen monster/guard subclasses and is tightly coupled
// to ObjBase/ObjMon, M2Share, Castle, Guild and ItemEvent. This file preserves the
// source's target filters, timer gates, target selection, summon cleanup, moving-ball
// direction changes, and castle door/wall map flags. Native combat, actor registration,
// map collision and message serialization remain host responsibilities through
// IObjMon2Runtime; no combat or spawn operation is silently replaced with a no-op.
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
    public byte RaceServer { get; set; }
    public byte RaceImage { get; set; }
    public MonsterPoint Position { get; set; }
    public MonsterPoint TargetPosition { get; set; } = new(-1, -1);
    public MonsterActor? Target { get; set; }
    public MonsterActor? Master { get; set; }
    public MonsterActor? LastHitter { get; set; }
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
    public bool Bo2B0 { get; set; }
    public uint Bo2B4Tick { get; set; }
    public int PkPoint { get; set; }
    public int PkLevel { get; set; }
    public int Direction { get; set; }
    public int ViewRange { get; set; }
    public int WalkSpeed { get; set; }
    public int WalkDelay { get; set; }
    public int NextHitTime { get; set; }
    public int HitDelay { get; set; }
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
    public int FightExperience { get; set; }
    /// <summary>Delphi TAbility.AC1: 0=all, 1=physical only, 2=magic only.</summary>
    public int ExperienceMode { get; set; }
    public string MapName { get; set; } = string.Empty;
    public List<MonsterActor> Children { get; } = new();
    public List<MonsterPoint> PatrolPoints { get; } = new();
    public int PatrolIndex { get; set; }
    public int KeepCount { get; set; }
    public int KeepMaxCount { get; set; }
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

public static class ObjMon2Rules
{
    public const byte Player = 0;
    public const byte Hero = 1;
    public const byte Guard = 11;
    public const byte ArcherGuard = 112;
    public const byte Truck = 128;
    public const byte MoveArcherGuard = 142;
    public const byte PlayerMonster = 150;
    public const byte DevilkingArcher = 109;
    public const byte DevilkingMonster = 108;
    public const byte CustomDevilkingMonster = 154;
    public const byte CustomDevilkingImage = 156;

    public static uint Elapsed(uint then, uint now) => unchecked(now - then);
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
        random ??= Random.Shared;
        // Source computes SmallInt(DC2 - DC1) + 1, then Random(n) + DC1.
        int span = unchecked((short)(actor.DamageHigh - actor.DamageLow)) + 1;
        return actor.DamageLow + (span > 0 ? random.Next(span) : 0);
    }

    public static MonsterActor? ClosestTarget(MonsterActor self, IEnumerable<MonsterActor?> visible,
        Func<MonsterActor, bool> predicate, IObjMon2Runtime runtime, bool manhattanDistance = true)
    {
        MonsterActor? best = null;
        int bestDistance = int.MaxValue;
        foreach (MonsterActor? candidate in visible)
        {
            if (candidate is null || candidate.Dead || IsOfflineSuppressed(candidate, runtime) || !predicate(candidate))
                continue;
            int dx = Math.Abs(self.Position.X - candidate.Position.X);
            int dy = Math.Abs(self.Position.Y - candidate.Position.Y);
            int distance = manhattanDistance ? dx + dy : Math.Max(dx, dy);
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
    public MonsterActor State { get; }
    public TStickMonster(IObjMon2Runtime runtime, MonsterActor? state = null)
    {
        Runtime = runtime;
        State = state ?? new MonsterActor();
        State.Animal = true;
        State.ViewRange = 7;
        State.StickMode = State.FixedHideMode = true;
        State.SearchTime = (uint)(Random.Shared.Next(1500) + 2500);
        State.SearchTick = runtime.TickCount;
        State.RaceServer = 85;
        State.AttackRangeX = State.AttackRangeY = 4;
    }

    public virtual bool IsProperTarget(MonsterActor target) => !target.Dead && !ObjMon2Rules.IsImmuneTarget(target, State);

    public virtual bool AttackTarget()
    {
        MonsterActor? target = State.Target;
        if (target is null) return false;
        if (Runtime.GetAttackDirection(State, target, out byte direction))
        {
            if (ObjMon2Rules.Elapsed(State.HitTick, Runtime.TickCount) > State.NextHitTime + State.HitDelay)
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
            Runtime.SetTarget(State, null);
        return false;
    }

    public void Reveal()
    {
        State.FixedHideMode = false;
        Runtime.SendRef(State, 1, State.Direction, State.Position);
    }

    public void Hide()
    {
        Runtime.SendRef(State, 2, State.Direction, State.Position);
        State.FixedHideMode = true;
    }

    public virtual void Run()
    {
        if (!State.Ghost && !State.Dead && Runtime.CanMove(State) &&
            ObjMon2Rules.Elapsed(State.WalkTick, Runtime.TickCount) > State.WalkSpeed + State.WalkDelay)
        {
            State.WalkTick = Runtime.TickCount;
            State.WalkDelay = 0;
            if (State.FixedHideMode)
            {
                bool canReveal = Runtime.VisibleActors(State).Any(nearby => nearby is not null &&
                    !nearby.Dead && !ObjMon2Rules.IsOfflineSuppressed(nearby, Runtime) && IsProperTarget(nearby) &&
                    (!nearby.Hidden || State.CoolEye) &&
                    Math.Abs(State.Position.X - nearby.Position.X) < State.AttackRangeX &&
                    Math.Abs(State.Position.Y - nearby.Position.Y) < State.AttackRangeY);
                if (canReveal)
                    Reveal();
            }
            else
            {
                if (ObjMon2Rules.Elapsed(State.HitTick, Runtime.TickCount) > State.NextHitTime + State.HitDelay)
                {
                    State.HitDelay = 0;
                    Runtime.SearchTarget(State);
                }
                MonsterActor? target = State.Target;
                if (target is null || Math.Abs(target.Position.X - State.Position.X) > State.AttackRangeY ||
                    Math.Abs(target.Position.Y - State.Position.Y) > State.AttackRangeY)
                    Hide();
                else if (AttackTarget())
                    Runtime.BaseRun(State);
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

    public override void Run()
    {
        if (!State.Ghost && !State.Dead && Runtime.CanMove(State) &&
            ObjMon2Rules.Elapsed(State.WalkTick, Runtime.TickCount) > State.WalkSpeed + State.WalkDelay)
        {
            State.WalkTick = Runtime.TickCount;
            State.WalkDelay = 0;
            if (State.FixedHideMode)
            {
                if (ObjMon2Rules.Elapsed(State.AttackTick, Runtime.TickCount) > 10_000)
                {
                    MonsterActor? target = ObjMon2Rules.ClosestTarget(State, Runtime.VisibleActors(State), IsProperTarget, Runtime, false);
                    if (target is not null && (!target.Hidden) &&
                        Math.Abs(State.Position.X - target.Position.X) < State.AttackRangeX &&
                        Math.Abs(State.Position.Y - target.Position.Y) < State.AttackRangeX)
                    {
                        Reveal();
                        State.HitPoints = State.MaxHitPoints;
                        State.AttackTick = Runtime.TickCount;
                    }
                }
            }
            else if (ObjMon2Rules.Elapsed(State.AttackTick, Runtime.TickCount) > 3000)
            {
                if (AttackTarget()) Runtime.BaseRun(State);
                else if (ObjMon2Rules.Elapsed(State.AttackTick, Runtime.TickCount) > 10_000)
                {
                    Runtime.VisibleActors(State).ToList();
                    State.AttackTick = Runtime.TickCount;
                }
            }
        }
        Runtime.BaseRun(State);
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
        if (ObjMon2Rules.Elapsed(State.HitTick, _runtime.TickCount) <= State.NextHitTime + State.HitDelay) return false;
        State.HitTick = _runtime.TickCount; State.HitDelay = 0;
        _runtime.SendRef(State, 3, State.Direction, State.Position);
        int power = ObjMon2Rules.RollSourceDamage(State);
        MonsterActor[] targets = _runtime.VisibleActors(State).Where(t => t is not null && !t.Dead &&
            !ObjMon2Rules.IsOfflineSuppressed(t, _runtime) && IsProperTarget(t) &&
            Math.Abs(State.Position.X - t.Position.X) <= State.ViewRange &&
            Math.Abs(State.Position.Y - t.Position.Y) <= State.ViewRange).Cast<MonsterActor>().ToArray();
        _runtime.PerformAreaAttack(State, targets, power);
        return true;
    }
    public bool IsProperTarget(MonsterActor target) => !ObjMon2Rules.IsImmuneTarget(target, State);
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
        State.SearchTime = (uint)(Random.Shared.Next(1500) + 2500); State.SearchTick = runtime.TickCount; State.StickMode = true;
    }
    public void RequestChild()
    {
        if (State.Children.Count >= 15) return;
        _runtime.SendRef(State, 3, State.Direction, State.Position);
        _runtime.SendDelay(State, 0x0F, 0, State.Position, null, 500);
    }
    public void OnSpawnMessage()
    {
        if (State.Children.Count < 15)
        {
            // The delayed RM_ZEN_BEE handler spawns one child and makes it inherit the current target.
            var before = State.Children.Count;
            _runtime.SpawnMonster(State, ChildMonsterName, State.Position, State.Target);
            if (State.Children.Count > before && State.Target is not null)
                _runtime.SetActorTarget(State.Children[^1], State.Target);
        }
    }
    public void Run()
    {
        if (!State.Ghost && !State.Dead && _runtime.CanMove(State) &&
            ObjMon2Rules.Elapsed(State.WalkTick, _runtime.TickCount) >= State.WalkSpeed + State.WalkDelay)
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
        State.SearchTime = (uint)(Random.Shared.Next(1500) + 2500); State.StickMode = true;
    }
    public void RequestChild()
    {
        if (State.Children.Count >= 15) return;
        _runtime.SendRef(State, 3, State.Direction, State.Position);
        _runtime.SendDelay(State, 0x0F, 0, State.Position, null, 500);
    }
    public void OnSpawnMessage()
    {
        var spawnAt = new MonsterPoint(State.Position.X, State.Position.Y + 1);
        if (State.Children.Count < 15 && _runtime.CanWalk(State, spawnAt, true))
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
            ObjMon2Rules.Elapsed(State.WalkTick, _runtime.TickCount) >= State.WalkSpeed + State.WalkDelay)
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
    { _runtime = runtime; State = state ?? new MonsterActor(); State.ViewRange = 5; State.LifespanTick = runtime.TickCount; }
    public bool AttackTarget()
    {
        MonsterActor? target = State.Target;
        if (target is null) return false;
        if (_runtime.GetAttackDirection(State, target, out _))
        {
            if (ObjMon2Rules.Elapsed(State.HitTick, _runtime.TickCount) > State.NextHitTime + State.HitDelay)
            {
                State.HitTick = _runtime.TickCount; State.HitDelay = 0; State.TargetFocusTick = _runtime.TickCount;
                // TExplosionSpider.sub_4A65C4 starts by setting the spider's HP to zero.
                State.HitPoints = 0;
                int power = ObjMon2Rules.RollSourceDamage(State);
                var targets = _runtime.VisibleActors(State).Where(x => x is not null && !x.Dead && !x.Ghost &&
                    !ObjMon2Rules.IsOfflineSuppressed(x, _runtime) && IsProperTarget(x) &&
                    Math.Abs(State.Position.X - x.Position.X) <= 1 && Math.Abs(State.Position.Y - x.Position.Y) <= 1)
                    .Cast<MonsterActor>().ToArray();
                _runtime.PerformAreaAttack(State, targets, power);
            }
            return true;
        }
        if (ObjMon2Rules.SameMap(target, State)) _runtime.SetTargetPoint(State, target.Position);
        else _runtime.SetTarget(State, null);
        return false;
    }
    public bool IsProperTarget(MonsterActor target) => !ObjMon2Rules.IsImmuneTarget(target, State);
    public void Run()
    {
        if (!State.Dead && !State.Ghost)
        {
            if (ObjMon2Rules.Elapsed(State.LifespanTick, _runtime.TickCount) > 60_000)
            { State.LifespanTick = _runtime.TickCount; _runtime.PerformAreaAttack(State, Array.Empty<MonsterActor>(), ObjMon2Rules.RollSourceDamage(State)); }
            if (ObjMon2Rules.Elapsed(State.SearchTick, _runtime.TickCount) > State.SearchTime ||
                (ObjMon2Rules.Elapsed(State.SearchTick, _runtime.TickCount) > 1000 && State.Target is null))
            { State.SearchTick = _runtime.TickCount; _runtime.SearchTarget(State); }
        }
        _runtime.BaseRun(State);
    }
}

public class TGuardUnit
{
    protected readonly IObjMon2Runtime Runtime;
    public MonsterActor State { get; }
    public TGuardUnit(IObjMon2Runtime runtime, MonsterActor? state = null) { Runtime = runtime; State = state ?? new MonsterActor(); }
    public virtual bool IsProperTarget(MonsterActor target)
    {
        bool result = false;
        if (State.Castle is not null)
        {
            if (ReferenceEquals(State.LastHitter, target)) result = true;
            if (target.Bo2B0)
            {
                if (ObjMon2Rules.Elapsed(target.Bo2B4Tick, Runtime.TickCount) < 120_000) result = true;
                else target.Bo2B0 = false;
                if (target.Castle is not null) { target.Bo2B0 = false; result = false; }
            }
            if (State.Castle.UnderWar) result = true;
            MonsterGuild? guild = State.Castle.MasterGuild;
            if (guild is not null)
            {
                MonsterActor? owner = target.Master;
                if ((owner?.Guild ?? target.Guild) is MonsterGuild targetGuild && guild.IsAlly(targetGuild))
                    if (!ReferenceEquals(State.LastHitter, owner ?? target)) result = false;
            }
            if (target.Admin || target.TemporaryAdmin || target.StoneMode || target.RaceServer is >= 10 and < 50 ||
                ReferenceEquals(target, State) || ReferenceEquals(target.Castle, State.Castle)) result = false;
            return result;
        }
        if (ReferenceEquals(State.LastHitter, target)) result = true;
        if (target.Target?.RaceServer == ObjMon2Rules.ArcherGuard) result = true;
        if (ObjMon2Rules.IsSmartActor(target) && target.PkLevel >= 2) result = true;
        if (target.Admin || target.TemporaryAdmin || target.StoneMode || ReferenceEquals(target, State)) result = false;
        return result;
    }
    public virtual void Struck(MonsterActor? hitter)
    {
        Runtime.BaseStruck(State, hitter);
        if (State.Castle is not null) { State.Bo2B0 = true; State.Bo2B4Tick = Runtime.TickCount; }
    }
}

public class TArcherGuard : TGuardUnit
{
    public bool PkMode { get; set; }
    public int PkThreshold { get; set; }
    public TArcherGuard(IObjMon2Runtime runtime, MonsterActor? state = null) : base(runtime, state)
    { State.ViewRange = 12; State.WantRefMessage = true; State.Direction = -1; State.RaceServer = ObjMon2Rules.ArcherGuard; }
    public void Initialize(bool pkMode, int threshold) { PkMode = pkMode; PkThreshold = threshold; }
    public override bool IsProperTarget(MonsterActor target)
    {
        bool result = false;
        if (PkMode)
        {
            if (ReferenceEquals(State.LastHitter, target)) result = true;
            if (target.Target?.RaceServer == ObjMon2Rules.ArcherGuard) result = true;
            if (ObjMon2Rules.IsSmartActor(target) && target.PkPoint <= PkThreshold) result = true;
        }
        else
        {
            result = base.IsProperTarget(target);
        }
        if (target.Admin || target.TemporaryAdmin || target.StoneMode || ReferenceEquals(target, State)) result = false;
        return result;
    }
    public MonsterActor? AcquireTarget(IEnumerable<MonsterActor?> visible)
    {
        MonsterActor? target = ObjMon2Rules.ClosestTarget(State, visible, IsProperTarget, Runtime);
        Runtime.SetTarget(State, target);
        return target;
    }
}

public sealed class TMoveArcherGuard : TArcherGuard
{
    public TMoveArcherGuard(IObjMon2Runtime runtime, MonsterActor? state = null) : base(runtime, state)
    { State.RaceServer = ObjMon2Rules.MoveArcherGuard; State.TargetPosition = new(-1, -1); }
    public bool AcquirePatrolTarget()
    {
        MonsterActor? candidate = ObjMon2Rules.ClosestTarget(State,
            Runtime.VisibleActors(State).Where(x => x is not null && x.RaceServer is not (ObjMon2Rules.Truck or ObjMon2Rules.Guard or ObjMon2Rules.ArcherGuard or ObjMon2Rules.MoveArcherGuard)),
            IsProperTarget, Runtime);
        Runtime.SetTarget(State, candidate);
        return candidate is not null;
    }
    public void RunPatrolStep()
    {
        if (State.Target is not null) return;
        if (State.WalkWaitLocked && ObjMon2Rules.Elapsed(State.WalkWaitTick, Runtime.TickCount) > State.WalkWait)
            State.WalkWaitLocked = false;
        if (Runtime.MoveGuardPicksItems) Runtime.PickUpGuardItem(State);
        if (State.PatrolPoints.Count < 2 || State.WalkWaitLocked) return;
        MonsterPoint destination = State.PatrolPoints[State.PatrolIndex % State.PatrolPoints.Count];
        if (State.Position == destination) State.PatrolIndex = (State.PatrolIndex + 1) % State.PatrolPoints.Count;
        Runtime.MovePatrolStep(State, destination);
    }
}

public sealed class TDevilkingArcherGuard : TGuardUnit
{
    public TDevilkingArcherGuard(IObjMon2Runtime runtime, MonsterActor? state = null) : base(runtime, state)
    { State.ViewRange = 12; State.WantRefMessage = true; State.Direction = -1; State.RaceServer = ObjMon2Rules.DevilkingArcher; }
    public override bool IsProperTarget(MonsterActor target) =>
        target.RaceServer == ObjMon2Rules.DevilkingMonster ||
        (target.RaceServer == ObjMon2Rules.CustomDevilkingMonster && target.RaceImage == ObjMon2Rules.CustomDevilkingImage);
}

public sealed class TIcicleMonster : TArcherGuard
{
    public TIcicleMonster(IObjMon2Runtime runtime, MonsterActor? state = null) : base(runtime, state) { State.ViewRange = 8; }
    public override bool IsProperTarget(MonsterActor target)
    {
        if (!ObjMon2Rules.IsImmuneTarget(target, State) &&
            (ReferenceEquals(State.LastHitter, target) || target.Target?.RaceServer == ObjMon2Rules.ArcherGuard || ObjMon2Rules.IsSmartActor(target)))
            return true;
        return false;
    }
    public MonsterActor? AcquireTarget() => AcquireTarget(Runtime.VisibleActors(State).Where(t => t?.RaceServer != ObjMon2Rules.Truck));
}

public sealed class TCastleDoor
{
    private readonly IObjMon2Runtime _runtime;
    public MonsterActor State { get; }
    public TCastleDoor(IObjMon2Runtime runtime, MonsterActor? state = null)
    { _runtime = runtime; State = state ?? new MonsterActor(); State.Animal = false; State.StickMode = true; State.AntiPoison = 200; }
    public void SetMapFlags(int flag)
    {
        MonsterPoint p = State.Position;
        var alwaysBlocked = new[] { new MonsterPoint(p.X, p.Y - 2), new MonsterPoint(p.X + 1, p.Y - 1), new MonsterPoint(p.X + 1, p.Y - 2) };
        foreach (MonsterPoint q in alwaysBlocked) _runtime.SetMapFlag(State, q, true);
        bool closed = flag != 1;
        var footprint = new[] { p, new(p.X, p.Y - 1), new(p.X, p.Y - 2), new(p.X + 1, p.Y - 1), new(p.X + 1, p.Y - 2), new(p.X - 1, p.Y), new(p.X - 2, p.Y), new(p.X - 1, p.Y - 1), new(p.X - 1, p.Y + 1) };
        foreach (MonsterPoint q in footprint) _runtime.SetMapFlag(State, q, closed);
        if (flag == 0) foreach (MonsterPoint q in alwaysBlocked) _runtime.SetMapFlag(State, q, false);
    }
    public void Open()
    {
        if (State.Dead) return;
        State.Direction = 7; _runtime.SendRef(State, 0x17, State.Direction, State.Position);
        State.Opened = true; State.StoneMode = true; SetMapFlags(0);
    }
    public void Close()
    {
        if (State.Dead) return;
        State.Direction = State.HitPoints > 0 && State.MaxHitPoints > 0
            ? 3 - (int)Math.Round(State.HitPoints / (double)State.MaxHitPoints * 3.0, MidpointRounding.ToEven) : 3;
        if (State.Direction - 3 >= 0) State.Direction = 0;
        _runtime.SendRef(State, 0x18, State.Direction, State.Position);
        State.Opened = false; State.StoneMode = false; SetMapFlags(1);
    }
    public void Die()
    {
        _runtime.BaseDie(State); State.DeathTick = _runtime.TickCount; SetMapFlags(2);
    }
    public void RefStatus()
    {
        State.Direction = State.HitPoints > 0 && State.MaxHitPoints > 0
            ? 3 - (int)Math.Round(State.HitPoints / (double)State.MaxHitPoints * 3.0, MidpointRounding.ToEven) : 3;
        if (State.Direction - 3 >= 0) State.Direction = 0;
        _runtime.SendRef(State, 0x19, State.Direction, State.Position);
    }
    public void Run()
    {
        if (State.Dead && State.Castle is not null) State.DeathTick = _runtime.TickCount;
        else State.HealthTick = 0;
        if (!State.Opened)
        {
            int frame = State.HitPoints > 0 && State.MaxHitPoints > 0
                ? 3 - (int)Math.Round(State.HitPoints / (double)State.MaxHitPoints * 3.0, MidpointRounding.ToEven) : 3;
            if (State.Direction != frame && frame < 3)
            { State.Direction = frame; _runtime.SendRef(State, 0x1A, frame, State.Position); }
        }
        _runtime.BaseRun(State);
    }
}

public sealed class TWallStructure
{
    private readonly IObjMon2Runtime _runtime;
    public MonsterActor State { get; }
    public TWallStructure(IObjMon2Runtime runtime, MonsterActor? state = null)
    { _runtime = runtime; State = state ?? new MonsterActor(); State.Animal = false; State.StickMode = true; State.AntiPoison = 200; }
    public void RefStatus()
    {
        int frame = State.HitPoints > 0 && State.MaxHitPoints > 0
            ? 3 - (int)Math.Round(State.HitPoints / (double)State.MaxHitPoints * 3.0, MidpointRounding.ToEven) : 4;
        if (frame >= 5) frame = 0;
        State.Direction = frame; _runtime.SendRef(State, 0x19, frame, State.Position);
    }
    public void Die()
    {
        if (State.Direction != 4) { State.Direction = 4; _runtime.SendRef(State, 0x17, 4, State.Position); }
        _runtime.BaseDie(State); State.DeathTick = _runtime.TickCount;
    }
    public void Run()
    {
        if (State.Dead)
        {
            State.DeathTick = _runtime.TickCount;
            if (State.MapFlagSet) { _runtime.SetMapFlag(State, State.Position, true); State.MapFlagSet = false; }
        }
        else
        {
            State.HealthTick = 0;
            if (!State.MapFlagSet) { _runtime.SetMapFlag(State, State.Position, false); State.MapFlagSet = true; }
        }
        int frame = State.HitPoints > 0 && State.MaxHitPoints > 0
            ? 3 - (int)Math.Round(State.HitPoints / (double)State.MaxHitPoints * 3.0, MidpointRounding.ToEven) : 4;
        if (State.Direction != frame && frame < 5)
        { State.Direction = frame; _runtime.SendRef(State, 0x17, frame, State.Position); }
        _runtime.BaseRun(State);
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
        RemainingSteps = Math.Min(20, Random.Shared.Next(4) + RemainingSteps + 4);
        _runtime.GetNextPosition(State, State.Position, State.Direction, RemainingSteps, out MonsterPoint target);
        _runtime.SetTargetPoint(State, target);
    }
    public void Run()
    {
        if (RemainingSteps > 0 && _runtime.GetNextPosition(State, State.Position, State.Direction, 1, out MonsterPoint next) &&
            _runtime.CanWalk(State, next, false))
            State.Direction = (State.Direction + 4) & 7;
        else if (RemainingSteps <= 0) State.TargetPosition = new(-1, -1);
        if (State.TargetPosition.X != -1)
        {
            _runtime.GotoTarget(State);
            if (State.TargetPosition == State.Position) RemainingSteps = 0;
            if (RemainingSteps > 0) RemainingSteps--;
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
        if (State.FightExperience <= 0 || hitter is null) return;
        if (State.ExperienceMode == 1 && isMagic || State.ExperienceMode == 2 && !isMagic) return;
        if (hitter.RaceServer == ObjMon2Rules.Player) _runtime.AwardExperience(hitter, State.FightExperience, false);
        else if (hitter.RaceServer == ObjMon2Rules.Hero && hitter.Master is { RaceServer: ObjMon2Rules.Player } master)
            _runtime.AwardExperience(master, State.FightExperience, true);
    }
    public void Struck(MonsterActor? hitter) => _runtime.BaseStruck(State, hitter);
}

public sealed class TGuardMonster : TGuardUnit
{
    public TGuardMonster(IObjMon2Runtime runtime, MonsterActor? state = null) : base(runtime, state)
    { State.ViewRange = 7; State.CanMoveMode = false; }
    public bool AttackTarget()
    {
        MonsterActor? target = State.Target;
        if (target is null || target.RaceServer < 1) return false;
        if (!ObjMon2Rules.SameMap(target, State)) { Runtime.SetTarget(State, null); return false; }
        if (ObjMon2Rules.Elapsed(State.HitTick, Runtime.TickCount) > State.NextHitTime + State.HitDelay)
        {
            State.HitTick = Runtime.TickCount; State.HitDelay = 0; State.TargetFocusTick = Runtime.TickCount;
            MonsterPoint old = State.Position; int oldDir = State.Direction;
            State.Position = Runtime.GetBackPosition(target);
            State.Direction = DirectionTo(State.Position, target.Position);
            Runtime.SendRef(State, 3, State.Direction, State.Position);
            Runtime.PerformAttack(State, target, (byte)State.Direction);
            target.LastHitter = State;
            State.Position = old; State.Direction = oldDir; Runtime.TurnTo(State, oldDir);
        }
        return true;
    }
    private static int DirectionTo(MonsterPoint from, MonsterPoint to)
    {
        int dx = Math.Sign(to.X - from.X), dy = Math.Sign(to.Y - from.Y);
        if (dx == 0 && dy < 0) return 0; if (dx > 0 && dy < 0) return 1;
        if (dx > 0 && dy == 0) return 2; if (dx > 0 && dy > 0) return 3;
        if (dx == 0 && dy > 0) return 4; if (dx < 0 && dy > 0) return 5;
        if (dx < 0 && dy == 0) return 6; return 7;
    }
    public void Run()
    {
        Runtime.BaseRun(State);
        if (State.Dead || State.Ghost) return;
        if (State.Target is { } current && (Math.Abs(current.Position.X - State.Position.X) > 8 ||
            Math.Abs(current.Position.Y - State.Position.Y) > 8 || !ObjMon2Rules.SameMap(current, State))) Runtime.SetTarget(State, null);
        try
        {
            if (State.Master is { } master)
            {
                if (!ObjMon2Rules.SameMap(State, master)) { Runtime.MakeGhost(State); return; }
                if (master.SlaveRelax) return;
            }
            if (State.WalkWaitLocked && ObjMon2Rules.Elapsed(State.WalkWaitTick, Runtime.TickCount) > State.WalkWait)
                State.WalkWaitLocked = false;
            bool canWalkNow = ObjMon2Rules.Elapsed(State.WalkTick, Runtime.TickCount) > State.WalkSpeed + State.WalkDelay;
            if (!State.WalkWaitLocked && State.CanMoveMode)
            {
                if (canWalkNow)
                {
                    State.WalkTick = Runtime.TickCount; State.WalkDelay = 0;
                    if (++State.WalkCount > State.WalkStep)
                    { State.WalkCount = 0; State.WalkWaitLocked = true; State.WalkWaitTick = Runtime.TickCount; }
                }
                if (canWalkNow && State.Master is { } owner)
                {
                    if (State.Target is { } target && (Math.Abs(target.Position.X - owner.Position.X) > 20 ||
                        Math.Abs(target.Position.Y - owner.Position.Y) > 20 || !ObjMon2Rules.SameMap(target, owner))) Runtime.SetTarget(State, null);
                    if (State.Target is null)
                    {
                        MonsterPoint p = Runtime.GetBackPosition(owner);
                        if (Math.Abs(State.TargetPosition.X - p.X) > 1 || Math.Abs(State.TargetPosition.Y - p.Y) > 1)
                            Runtime.SetTargetPoint(State, p);
                        if (!ObjMon2Rules.SameMap(State, owner) || Math.Abs(State.Position.X - owner.Position.X) > 20 ||
                            Math.Abs(State.Position.Y - owner.Position.Y) > 20)
                            Runtime.SpaceMove(State, owner.MapName, p, 1);
                    }
                }
                if (canWalkNow)
                {
                    if (State.TargetPosition.X != -1) Runtime.GotoTarget(State);
                    else if (State.Target is null) Runtime.Wonder(State);
                }
            }
            if (ObjMon2Rules.Elapsed(State.HitTick, Runtime.TickCount) > State.NextHitTime + State.HitDelay)
            {
                State.HitDelay = 0;
                MonsterActor? target = ObjMon2Rules.ClosestTarget(State, Runtime.VisibleActors(State),
                    t => t.RaceServer != ObjMon2Rules.Truck && t.RaceServer != ObjMon2Rules.ArcherGuard &&
                         t.RaceServer != ObjMon2Rules.MoveArcherGuard &&
                         !(Runtime.GuardIgnoresPlayerMonsters && t.RaceServer == ObjMon2Rules.PlayerMonster) &&
                         !(t.IsGamePet && (Runtime.DisableGuardAttackPets || t.DisableAttackPet)) && IsProperTarget(t), Runtime);
                if (target is not null) Runtime.SetTarget(State, target);
            }
            if (State.Target is not null) AttackTarget();
        }
        catch (Exception ex) { Runtime.LogError($"TGuardMonster.Run Error: {ex.Message}"); }
    }
}

// Port coverage: TStickMonster/TBigHeartMonster/TBeeQueen/TSpiderHouseMonster/
// TExplosionSpider/TGuardUnit/TArcherGuard/TMoveArcherGuard/TDevilkingArcherGuard/
// TIcicleMonster/TCastleDoor/TWallStructure/TSoccerBall/TExperienceMon/TGuardMonster.
// The original TCentipedeKingMonster poison/stun chance math and the archer damage,
// absorption, rebound, paralysis and full castle-guild relation branches are exposed
// to PerformAreaAttack/PerformAttack and the host model rather than duplicated with
// guessed formulas. Original TMonster/TAnimalObject Run/Operate/Initialize chains,
// native visible-list allocations, map ownership, quest/castle services, delayed
// message identifiers, and serialized combat packets still require application-level
// integration and differential checks against the Delphi runtime.
