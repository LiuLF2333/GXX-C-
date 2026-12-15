using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

var env = new object();
var state = new AxeMonsterBehavior.SearchState(100, 100, 1000);
var hidden = new AxeMonsterBehavior.Actor(100, 101, IsHidden: true);
var dead = new AxeMonsterBehavior.Actor(100, 99, IsDead: true);
var farther = new AxeMonsterBehavior.Actor(105, 100);
var nearer = new AxeMonsterBehavior.Actor(101, 100);
var search = AxeMonsterBehavior.SearchTarget(
    state,
    new AxeMonsterBehavior.VisibleActor?[]
    {
        null,
        new(null),
        new(dead),
        new(hidden),
        new(farther),
        new(nearer)
    },
    4000,
    actor => true);
Check(search.Searched && ReferenceEquals(search.Target, nearer) && search.LastSearchTick == 4000,
    "target acquisition must skip invalid entries and pick the nearest valid actor");
Check(!AxeMonsterBehavior.SearchTarget(state, [], 3999, actor => true).Searched,
    "search must wait for the 3000ms interval");
Check(AxeMonsterBehavior.SearchTarget(state with { CoolEye = true }, [new(hidden)], 4000, actor => true).Target == hidden,
    "cool eye permits hidden targets");
Check(AxeMonsterBehavior.SearchTarget(state, [new(nearer)], 4000, actor => false).Target is null,
    "host proper-target rules must be honored");
Check(AxeMonsterBehavior.SearchTarget(state, [new(farther)], 4000, _ => true).Target == farther,
    "visible targets under the 9999 Manhattan sentinel are eligible");
Check(AxeMonsterBehavior.SearchTarget(state, [new(new AxeMonsterBehavior.Actor(7000, 5000))], 4000, _ => true).Target is null,
    "strict sentinel excludes distance 9999 and greater");
Check(AxeMonsterBehavior.SearchTarget(state with { IsGhost = true }, [new(nearer)], 4000, _ => true).Searched == false,
    "ghost monsters skip acquisition");

var baseTarget = new AxeMonsterBehavior.Actor(104, 105, Environment: env);
var attackState = new AxeMonsterBehavior.AttackState(baseTarget, 100, 100, env, 10, 100, 0, 0, 2, 0);
var early = AxeMonsterBehavior.AttackTarget(attackState, 110, 0, true);
Check(!early.Handled && early.State == attackState, "attack cadence gate preserves state before deadline");
var first = AxeMonsterBehavior.AttackTarget(attackState, 111, 0, true);
Check(first.Handled && first.Action == AxeMonsterBehavior.AttackAction.LaunchFlyAxe &&
      first.State.AttackCount == 1 && first.State.TargetFocusTick == 111 &&
      first.Direction == AxeMonsterBehavior.GetNextDirection(100, 100, 104, 105) &&
      first.State.Direction == first.Direction,
    "first in-range attack advances volley and records FlyAxeAttack direction");
var noFly = AxeMonsterBehavior.AttackTarget(attackState, 111, 0, false);
Check(noFly.Handled && noFly.Action == AxeMonsterBehavior.AttackAction.None && noFly.State.AttackCount == 1,
    "CanFly false still consumes an in-range attack slot");
Check(noFly.State.Direction == attackState.Direction,
    "direction is not changed when CanFly prevents FlyAxeAttack");
var volleyEnd = attackState with { AttackCount = 1 };
var keepCount = AxeMonsterBehavior.AttackTarget(volleyEnd, 111, 2, true);
var resetCount = AxeMonsterBehavior.AttackTarget(volleyEnd, 111, 0, true);
Check(keepCount.Handled && keepCount.State.AttackCount == 1 &&
      resetCount.Handled && resetCount.State.AttackCount == 0,
    "exhausted volley resets only on the one-in-three random outcome");
var safe = AxeMonsterBehavior.AttackTarget(attackState with { Target = baseTarget with { IsInSafeZone = true } }, 1000, 0, true);
Check(!safe.Handled && safe.State.HitTick == 10, "safe-zone target is ignored before changing hit tick");

var closeEnvTarget = new AxeMonsterBehavior.Actor(108, 100, Environment: env);
var chase = AxeMonsterBehavior.AttackTarget(attackState with { Target = closeEnvTarget }, 111, 0, true);
Check(!chase.Handled && chase.Action == AxeMonsterBehavior.AttackAction.MoveTowardTarget &&
      chase.State.HitTick == 111 && chase.State.HitDelay == 0,
    "same-environment target within 11 tiles updates target position");
var otherEnvTarget = new AxeMonsterBehavior.Actor(108, 100, Environment: new object());
var lost = AxeMonsterBehavior.AttackTarget(attackState with { Target = otherEnvTarget }, 111, 0, true);
Check(!lost.Handled && lost.Action == AxeMonsterBehavior.AttackAction.DeleteTarget && lost.State.Target is null,
    "cross-environment target is deleted");
var farSameEnv = AxeMonsterBehavior.AttackTarget(attackState with
{
    Target = new AxeMonsterBehavior.Actor(112, 100, Environment: env)
}, 111, 0, true);
Check(!farSameEnv.Handled && farSameEnv.Action == AxeMonsterBehavior.AttackAction.None &&
      farSameEnv.State.Target is not null,
    "same-environment target beyond chase threshold is retained without movement");

Check(AxeMonsterBehavior.TickDiff(uint.MaxValue - 5, 3) == 8,
    "Delphi tick_diff wrap edge must be retained");
Check(AxeMonsterBehavior.ShouldChooseBackPosition(100, 100, 104, 100, 10, 111, 100, 0, 2),
    "monster moves to back position at distance four after walk deadline");
Check(AxeMonsterBehavior.ShouldChooseBackPosition(100, 100, 102, 102, 10, 111, 100, 0, 0),
    "very close target uses one-in-three reposition chance");
Check(!AxeMonsterBehavior.ShouldChooseBackPosition(100, 100, 102, 102, 10, 111, 100, 0, 1),
    "very close target keeps position on other random outcomes");
Check(!AxeMonsterBehavior.ShouldChooseBackPosition(100, 100, 105, 100, 10, 111, 100, 0, 0),
    "target beyond four tiles does not trigger reposition");
Check(!AxeMonsterBehavior.ShouldChooseBackPosition(100, 100, 101, 101, 10, 110, 100, 0, 0),
    "walk speed threshold is strict");

Check(AxeMonsterBehavior.Profile.DualAxe == new AxeMonsterBehavior.Profile(5, 250, 3000, 2, 87),
    "base monster profile");
Check(AxeMonsterBehavior.Profile.ThornDark.AttackMax == 3 &&
      AxeMonsterBehavior.Profile.ThornDark.RaceServer == 93,
    "thorn dark profile");
Check(AxeMonsterBehavior.Profile.Archer.AttackMax == 6 &&
      AxeMonsterBehavior.Profile.Archer.RaceServer == 104,
    "archer profile");

Check(AxeMonsterBehavior.GetNextDirection(5, 5, 5, 4) == 0, "up direction");
Check(AxeMonsterBehavior.GetNextDirection(5, 5, 6, 5) == 2, "right direction");
Check(AxeMonsterBehavior.GetNextDirection(5, 5, 4, 6) == 5, "down-left direction");
Check(AxeMonsterBehavior.GetNextDirection(5, 5, 5, 5) == 4, "same-point default direction");

Console.WriteLine("ObjAxeMon behavior checks passed.");
