using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string objGuard = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjGuard.pas"));
string m2Share = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Share.pas"));
string config = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Server.cfg"));
Check(config.Contains("-$Q-", StringComparison.Ordinal), "M2Server disables integer overflow checks");
Check(objGuard.Contains("Inc(nIdx)", StringComparison.Ordinal) && objGuard.Contains("if nIdx < 0 then", StringComparison.Ordinal),
    "Delphi wraps the waypoint index and resets negative results");
Check(objGuard.Contains("MAX(abs(m_nCurrX - m_nTargetX), abs(m_nCurrY - m_nTargetY))", StringComparison.Ordinal) &&
      objGuard.Contains("nKeepMaxCount := nKeepMaxCount + Round(nKeepMaxCount * 0.5)", StringComparison.Ordinal),
    "patrol keep-count uses unchecked integer distance and addition");
Check(m2Share.Contains("Result := High(Cardinal) - tick_start + tick_end", StringComparison.Ordinal),
    "guard cooldowns use the source tick-difference wrap formula");
Check(objGuard.Contains("BaseObject := TBaseObject(VisibleBaseObject.BaseObject)", StringComparison.Ordinal) &&
      objGuard.Contains("m_VisibleActors[I].Item", StringComparison.Ordinal) &&
      objGuard.Contains("m_TargetCret.m_PEnvir = m_PEnvir", StringComparison.Ordinal),
    "visible-actor list order and same-map check are explicit in the source");

Check(MoveGuardPatrolRules.NextWaypointIndex(0, 3) == 1 &&
      MoveGuardPatrolRules.NextWaypointIndex(2, 3) == 0 &&
      MoveGuardPatrolRules.NextWaypointIndex(int.MaxValue, 3) == 0 &&
      MoveGuardPatrolRules.NextWaypointIndex(-2, 3) == 0,
    "waypoint increment wraps and negative Delphi index is reset even in a checked build");
Check(MoveGuardPatrolRules.MaxKeepCount(10, 0, 0, 0) == 15 &&
      MoveGuardPatrolRules.MaxKeepCount(1_500_000_000, 0, 0, 0) == unchecked(1_500_000_000 + 750_000_000) &&
      MoveGuardPatrolRules.MaxKeepCount(int.MinValue, 0, 0, 0) == 0,
    "patrol Manhattan components preserve unchecked Abs and count addition");
Check(GuardAttackSequence.TickDiff(uint.MaxValue - 3, 1) == 4,
    "guard tick_diff preserves the Delphi High(Cardinal) wrap expression");

var map = new object();
var actor = new FakeActor(map) { HitTick = 0, HitDelay = 0 };
var target = new FakeTarget(map) { X = 22, Y = 31, Actor = actor };
uint[] samples = [10, 11, 12];
int sampleIndex = 0;
Check(GuardAttackSequence.TrySuperGuardAttack(actor, target, () => samples[sampleIndex++]),
    "same-map actor target is retained");
Check(sampleIndex == 3 && actor.HitTick == 11 && actor.TargetFocusTick == 12 && actor.HitDelay == 0,
    "Delphi samples time independently for gate, hit tick, and focus tick");
Check(actor.Events.SequenceEqual(new[] { "back", "direction", "hit", "attack", "last-hiter", "clear-exp", "turn", "break" }),
    "guard hit callbacks retain Delphi ordering");
Check(actor.X == 20 && actor.Y == 30 && actor.Direction == 5,
    "guard position and direction restore after hit dispatch");

var otherMapActor = new FakeActor(new object());
var otherMapTarget = new FakeTarget(new object());
Check(!GuardAttackSequence.TrySuperGuardAttack(otherMapActor, otherMapTarget, 100) && otherMapActor.DeleteCount == 1,
    "a map mismatch deletes the stale target and stops the attack");
var dead = new FakeTarget(map) { IsDead = true };
Check(GuardAttackSequence.TrySuperGuardAttack(new FakeActor(map), dead, 0),
    "stationary SuperGuard AttackTarget itself does not filter dead state");
Check(!GuardAttackSequence.TryMoveSuperGuardAttack(new FakeActor(map), dead, 0),
    "moving guard rejects dead targets before map or cooldown handling");

var policy = new GuardTargetPolicy(MoveGuardAttackOwnedMonsters: false, MoveGuardAttackWildMonsters: true);
Check(GuardTargetRules.ShouldSuperGuardTarget(new GuardTargetCandidate(GuardRace.Player, PkLevel: 2), new()) &&
      !GuardTargetRules.ShouldSuperGuardTarget(new GuardTargetCandidate(GuardRace.Player, PkLevel: 1), new()),
    "stationary guards target player-class actors only at PK level two or above");
Check(!GuardTargetRules.ShouldSuperGuardTarget(new GuardTargetCandidate(GuardRace.Monster, IsMission: true), new()) &&
      !GuardTargetRules.ShouldSuperGuardTarget(new GuardTargetCandidate(GuardRace.CopyMonExcludedRace), new()) &&
      !GuardTargetRules.ShouldSuperGuardTarget(new GuardTargetCandidate(GuardRace.Monster, IsGamePet: true, DisableAllAttackPet: 1), new()),
    "stationary guard mission, race 157, and pet exclusions are preserved");
Check(GuardTargetRules.ShouldMoveSuperGuardTarget(new GuardTargetCandidate(GuardRace.Monster, HasMaster: false), policy) &&
      !GuardTargetRules.ShouldMoveSuperGuardTarget(new GuardTargetCandidate(GuardRace.Monster, HasMaster: true), policy) &&
      !GuardTargetRules.ShouldMoveSuperGuardTarget(new GuardTargetCandidate(GuardRace.Monster, IsMission: true), policy),
    "moving guard distinguishes wild and owned monsters and skips mission monsters");

Console.WriteLine("Wave 37 / 023 ObjGuard checked arithmetic and attack-boundary checks passed.");

sealed class FakeActor(object? map) : IGuardCombatActor
{
    public object? Map { get; } = map;
    public int X { get; set; } = 20;
    public int Y { get; set; } = 30;
    public byte Direction { get; set; } = 5;
    public uint HitTick { get; set; }
    public uint TargetFocusTick { get; set; }
    public int NextHitTime { get; } = 0;
    public int HitDelay { get; set; }
    public int DeleteCount { get; private set; }
    public List<string> Events { get; } = [];
    public byte DirectionTo(int x, int y) { Events.Add("direction"); return 7; }
    public void SendHit(byte direction, int x, int y) => Events.Add("hit");
    public void Attack(IGuardCombatTarget target) => Events.Add("attack");
    public void TurnTo(byte direction) => Events.Add("turn");
    public void BreakHolySeizeMode() => Events.Add("break");
    public void DeleteTarget() => DeleteCount++;
}

sealed class FakeTarget(object? map) : IGuardCombatTarget
{
    public object? Map { get; } = map;
    public int X { get; set; } = 21;
    public int Y { get; set; } = 30;
    public int ObjectGame { get; } = GuardAttackSequence.ActorObjectGame;
    public bool IsDead { get; set; }
    public bool IsGhost { get; set; }
    public FakeActor? Actor { get; set; }
    public GuardPoint GetBackPosition(int currentX, int currentY) { Actor?.Events.Add("back"); return new(currentX + 1, currentY + 1); }
    public void SetLastHiter(IGuardCombatActor actor) { Actor = (FakeActor)actor; Actor.Events.Add("last-hiter"); }
    public void ClearExpHitter() => Actor!.Events.Add("clear-exp");
}
