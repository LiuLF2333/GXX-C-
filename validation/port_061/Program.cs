using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var defaultPolicy = new GuardTargetPolicy();
Check(GuardTargetRules.ShouldSuperGuardTarget(new(GuardRace.Player, PkLevel: 2), defaultPolicy), "PK player target");
Check(!GuardTargetRules.ShouldSuperGuardTarget(new(GuardRace.Player, PkLevel: 1), defaultPolicy), "non-PK player excluded");
Check(GuardTargetRules.ShouldSuperGuardTarget(new(GuardRace.Monster, IsMission: false), defaultPolicy), "ordinary monster target");
Check(!GuardTargetRules.ShouldSuperGuardTarget(new(GuardRace.Monster, IsMission: true), defaultPolicy), "mission monster excluded");
Check(!GuardTargetRules.ShouldSuperGuardTarget(new(GuardRace.CopyMonExcludedRace), defaultPolicy), "race 157 excluded");
Check(!GuardTargetRules.ShouldSuperGuardTarget(new(GuardRace.Monster, IsDead: true), defaultPolicy), "dead target excluded");
Check(!GuardTargetRules.ShouldSuperGuardTarget(new(GuardRace.Truck), defaultPolicy), "truck excluded");
Check(!GuardTargetRules.ShouldSuperGuardTarget(new(GuardRace.ArcherGuard), defaultPolicy), "archer guard excluded");
Check(!GuardTargetRules.ShouldSuperGuardTarget(new(GuardRace.Monster, IsCopyMon: true), defaultPolicy), "copy monster excluded from stationary guard");
Check(!GuardTargetRules.ShouldSuperGuardTarget(new(GuardRace.PlayMonster, PkLevel: 2), defaultPolicy with { GuardNotAttackPlayMonster = true }), "configured play monster exclusion");
Check(!GuardTargetRules.ShouldSuperGuardTarget(new(GuardRace.Monster, IsGamePet: true), defaultPolicy with { DisableAllAttackPet = true }), "global pet exclusion");
Check(!GuardTargetRules.ShouldSuperGuardTarget(new(GuardRace.Monster, IsGamePet: true, DisableAllAttackPet: 1), defaultPolicy), "per-pet exclusion");

Check(GuardTargetRules.ShouldMoveSuperGuardTarget(new(GuardRace.Player, PkLevel: 2), defaultPolicy), "moving guard targets PK player");
Check(!GuardTargetRules.ShouldMoveSuperGuardTarget(new(GuardRace.Monster), defaultPolicy), "moving guard default does not target wild monster");
Check(GuardTargetRules.ShouldMoveSuperGuardTarget(new(GuardRace.Monster), defaultPolicy with { MoveGuardAttackWildMonsters = true }), "wild monster option");
Check(!GuardTargetRules.ShouldMoveSuperGuardTarget(new(GuardRace.Monster, HasMaster: true), defaultPolicy with { MoveGuardAttackWildMonsters = true }), "owned monster uses separate option");
Check(GuardTargetRules.ShouldMoveSuperGuardTarget(new(GuardRace.Monster, HasMaster: true), defaultPolicy with { MoveGuardAttackOwnedMonsters = true }), "owned monster option");
Check(!GuardTargetRules.ShouldMoveSuperGuardTarget(new(GuardRace.Monster, IsMission: true), defaultPolicy with { MoveGuardAttackWildMonsters = true }), "mission monster excluded");
Check(GuardTargetRules.ShouldMoveSuperGuardTarget(new(GuardRace.Monster, IsCopyMon: true), defaultPolicy with { MoveGuardAttackWildMonsters = true }), "moving guard source does not exclude TCopyMon class");

Check(MoveGuardPatrolRules.NextWaypointIndex(0, 3) == 1, "patrol advances");
Check(MoveGuardPatrolRules.NextWaypointIndex(2, 3) == 0, "patrol wraps");
Check(MoveGuardPatrolRules.MaxKeepCount(10, 10, 14, 12) == 6, "patrol allowance");
Check(MoveGuardPatrolRules.MaxKeepCount(0, 0, 1, 0) == 1, "banker's rounding and allowance");
Check(GuardAttackSequence.TickDiff(uint.MaxValue - 3, 2) == 5, "Delphi tick wrap");

var map = new object();
var actor = new FakeActor(map) { X = 10, Y = 11, Direction = 3, HitTick = 900, HitDelay = 20, NextHitTime = 80 };
var target = new FakeTarget(map) { X = 15, Y = 18, ObjectGame = GuardAttackSequence.ActorObjectGame };
target.CurrentActor = actor;
Check(GuardAttackSequence.TrySuperGuardAttack(actor, target, 1000), "same map valid attack target retained");
Check(actor.Events.Count == 0, "hit timer uses strict > comparison");
Check(GuardAttackSequence.TrySuperGuardAttack(actor, target, 1001), "attack due");
Check(string.Join(",", actor.Events) == "face,send,attack,last-hit,clear-exp,turn,break-holy", "attack callback order");
Check(target.BackPositionCalls == 1, "target back-position callback");
Check((actor.X, actor.Y, actor.Direction) == (10, 11, 3), "position and direction restored after hit");
Check(actor.HitTick == 1001 && actor.HitDelay == 0 && actor.TargetFocusTick == 1001, "attack ticks updated");

var wrongMapActor = new FakeActor(map);
Check(!GuardAttackSequence.TryMoveSuperGuardAttack(wrongMapActor, new FakeTarget(new object()), 1), "different map target discarded");
Check(wrongMapActor.Events.Single() == "delete", "different map clears target");
Check(!GuardAttackSequence.TryMoveSuperGuardAttack(new FakeActor(map), new FakeTarget(map) { IsDead = true }, 1), "moving guard rejects dead target");
Check(!GuardAttackSequence.TryMoveSuperGuardAttack(new FakeActor(map), new FakeTarget(map) { IsGhost = true }, 1), "moving guard rejects ghost target");
Check(!GuardAttackSequence.TrySuperGuardAttack(new FakeActor(map), new FakeTarget(map) { ObjectGame = 2 }, 1), "stationary guard requires actor object kind");

var sampledTicks = new Queue<uint>([1001, 1002, 1003]);
var sampledActor = new FakeActor(map) { HitTick = 900, HitDelay = 20, NextHitTime = 80 };
var sampledTarget = new FakeTarget(map) { ObjectGame = GuardAttackSequence.ActorObjectGame };
Check(GuardAttackSequence.TrySuperGuardAttack(sampledActor, sampledTarget, () => sampledTicks.Dequeue()), "clock-injected guard attack runs");
Check(sampledActor.HitTick == 1002 && sampledActor.TargetFocusTick == 1003 && sampledTicks.Count == 0,
    "guard samples clock independently for gate, hit tick, and focus tick");

Console.WriteLine("ObjGuard target policy, attack order, tick and patrol checks passed.");

sealed class FakeActor(object map) : IGuardCombatActor
{
    public object? Map { get; } = map;
    public int X { get; set; }
    public int Y { get; set; }
    public byte Direction { get; set; }
    public uint HitTick { get; set; }
    public uint TargetFocusTick { get; set; }
    public int NextHitTime { get; set; }
    public int HitDelay { get; set; }
    public List<string> Events { get; } = [];
    public byte DirectionTo(int x, int y) { Events.Add("face"); return 7; }
    public void SendHit(byte direction, int x, int y) => Events.Add("send");
    public void Attack(IGuardCombatTarget target) => Events.Add("attack");
    public void TurnTo(byte direction) => Events.Add("turn");
    public void BreakHolySeizeMode() => Events.Add("break-holy");
    public void DeleteTarget() => Events.Add("delete");
}

sealed class FakeTarget(object? map) : IGuardCombatTarget
{
    public object? Map { get; } = map;
    public int X { get; set; }
    public int Y { get; set; }
    public int ObjectGame { get; set; }
    public bool IsDead { get; set; }
    public bool IsGhost { get; set; }
    public GuardPoint GetBackPosition(int currentX, int currentY)
    {
        BackPositionCalls++;
        return new(currentX - 1, currentY - 1);
    }
    public object? CurrentActor { get; set; }
    public int BackPositionCalls { get; private set; }
    public void SetLastHiter(IGuardCombatActor actor) { CurrentActor = actor; ((FakeActor)actor).Events.Add("last-hit"); }
    public void ClearExpHitter() => ((FakeActor)CurrentActor!).Events.Add("clear-exp");
}
