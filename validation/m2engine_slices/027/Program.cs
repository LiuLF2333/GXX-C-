using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var self = new MonsterAttackCandidate("self", 50, 10, 10);
var farther = new MonsterAttackCandidate("farther", 1, 11, 12);
var nearer = new MonsterAttackCandidate("nearer", 2, 12, 10);
var selected = MonsterAttackTargetPolicy.SelectTarget(10, 10,
    [null, new("dead", 1, 10, 10, Dead: true), new("ghost", 1, 10, 10, Ghost: true), farther, nearer],
    ignoreOfflinePlayers: false, _ => true);
Check(ReferenceEquals(selected, nearer), "nearest Manhattan target wins after invalid entries");

var tieFirst = new MonsterAttackCandidate("first", 1, 11, 10);
var tieSecond = new MonsterAttackCandidate("second", 1, 10, 11);
selected = MonsterAttackTargetPolicy.SelectTarget(10, 10, [tieFirst, tieSecond], false, _ => true);
Check(ReferenceEquals(selected, tieFirst), "equal priority preserves visible-list order");

var excluded = new MonsterAttackCandidate?[]
{
    new("truck", MonsterTargetRace.Truck, 10, 10),
    new("guard", MonsterTargetRace.Guard, 10, 10),
    new("archer", MonsterTargetRace.ArcherGuard, 10, 10),
    new("moving-archer", MonsterTargetRace.MovingArcherGuard, 10, 10),
    new("offline-player", MonsterTargetRace.Player, 10, 10, Offline: true)
};
selected = MonsterAttackTargetPolicy.SelectTarget(10, 10, excluded, ignoreOfflinePlayers: true, _ => true);
Check(selected?.Id == "guard", "source excludes transport/archer guards and optionally offline players");
selected = MonsterAttackTargetPolicy.SelectTarget(10, 10, [excluded[^1]], ignoreOfflinePlayers: false, _ => true);
Check(selected?.Id == "offline-player", "offline player remains eligible when switch is off");
Check(MonsterAttackTargetPolicy.SelectTarget(0, 0, [new("at-limit", 1, 9999, 0)], false, _ => true) is null,
    "strict initial priority excludes distance 9999");
Check(MonsterAttackTargetPolicy.SelectTarget(0, 0, [nearer], false, candidate => candidate.Id == "never") is null,
    "IsProperTarget false excludes otherwise closest actor");

var events = new List<string>();
var noMoveTarget = new MonsterAttackCandidate("old", 1, 8, 8);
var gatedState = new MonsterAttackTargetState
{
    X = 10, Y = 10, WalkTick = 90, WalkSpeed = 15, HitTick = 90, NextHitTime = 10, Target = noMoveTarget
};
var effects = new FakeEffects(gatedState, events);
var pass = MonsterAttackTargetPolicy.Process(gatedState, 100, [nearer], false, _ => true, effects);
Check(pass.Active && !pass.AcquiredTarget && !pass.TargetCleared && pass.AttackIssued, "attack timer may expire before the next acquisition pass");
Check(events.SequenceEqual(["attack:old"]) && gatedState.WalkTick == 90 && gatedState.HitTick == 100,
    "hit callback order and tick update on non-acquisition pass");

events.Clear();
var dueState = new MonsterAttackTargetState
{
    X = 10, Y = 10, WalkTick = 80, WalkSpeed = 10, WalkDelay = 5, HitTick = 89, NextHitTime = 11, Target = noMoveTarget
};
effects = new FakeEffects(dueState, events);
pass = MonsterAttackTargetPolicy.Process(dueState, 100, [tieFirst, tieSecond], false, _ => true, effects);
Check(pass.AcquiredTarget && pass.AttackIssued && ReferenceEquals(pass.Target, tieFirst), "walk pass applies first tied target then attacks it");
Check(events.SequenceEqual(["set:first", "attack:first"]), "target assignment precedes attack callback");
Check(dueState.WalkTick == 100 && dueState.WalkDelay == 0 && dueState.HitTick == 100, "source state mutation order and reset");

events.Clear();
var invalidState = new MonsterAttackTargetState
{
    X = 10, Y = 10, WalkTick = 80, WalkSpeed = 10, HitTick = 0, NextHitTime = 50, Target = noMoveTarget
};
effects = new FakeEffects(invalidState, events);
pass = MonsterAttackTargetPolicy.Process(invalidState, 100,
    [new("dead", 1, 10, 10, Dead: true), new("ghost", 1, 10, 10, Ghost: true)], false, _ => true, effects);
Check(pass.TargetCleared && invalidState.Target is null && !pass.AttackIssued, "invalid candidate set clears previous target without attacking");
Check(events.SequenceEqual(["clear"]), "invalid selection invokes only clear callback");

events.Clear();
var inactive = new MonsterAttackTargetState { Dead = true, Target = noMoveTarget };
effects = new FakeEffects(inactive, events);
pass = MonsterAttackTargetPolicy.Process(inactive, 100, [nearer], false, _ => true, effects);
Check(!pass.Active && events.Count == 0, "dead monster exits without target or attack callbacks");

Console.WriteLine("Monster attack target policy checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

sealed class FakeEffects(MonsterAttackTargetState state, List<string> events) : IMonsterAttackTargetEffects
{
    public void SetTarget(MonsterAttackCandidate target)
    {
        if (!ReferenceEquals(state.Target, target)) throw new InvalidOperationException("state target is updated before set callback");
        events.Add("set:" + target.Id);
    }

    public void ClearTarget()
    {
        if (state.Target is not null) throw new InvalidOperationException("state target is cleared before clear callback");
        events.Add("clear");
    }

    public void AttackTarget(MonsterAttackCandidate target)
    {
        if (!ReferenceEquals(state.Target, target)) throw new InvalidOperationException("attack receives current target");
        if (state.HitTick != 100) throw new InvalidOperationException("hit tick updated before attack callback");
        events.Add("attack:" + target.Id);
    }
}
