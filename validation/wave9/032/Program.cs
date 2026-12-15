using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var environment = new object();
var target = new AxeMonsterBehavior.Actor(4, 4, Environment: environment);
var baseline = new AxeMonsterBehavior.AttackState(target, 0, 0, environment, 100, 50, 3, 0, 2, 77);
int reads = 0;

var noTarget = AxeMonsterBehavior.AttackTarget(
    baseline with { Target = null }, () => { reads++; return 999; }, 0, true);
Check(!noTarget.Handled && reads == 0 && noTarget.State == baseline with { Target = null },
    "nil target exits before sampling time");

var safeTarget = AxeMonsterBehavior.AttackTarget(
    baseline with { Target = target with { IsInSafeZone = true } }, () => { reads++; return 999; }, 0, true);
Check(!safeTarget.Handled && reads == 0,
    "safe-zone target exits before sampling time");

uint[] waitingTicks = [152];
int waitingIndex = 0;
var waiting = AxeMonsterBehavior.AttackTarget(baseline, () => waitingTicks[waitingIndex++], 0, true);
Check(!waiting.Handled && waitingIndex == 1 && waiting.State == baseline,
    "hit gate uses one clock sample and leaves state unchanged before the delay expires");

uint[] attackTicks = [154, 155, 158];
int attackIndex = 0;
var attack = AxeMonsterBehavior.AttackTarget(baseline, () => attackTicks[attackIndex++], 2, true);
Check(attack.Handled && attack.Action == AxeMonsterBehavior.AttackAction.LaunchFlyAxe && attackIndex == 3,
    "available in-range volley samples gate, HitTick, and focus tick independently");
Check(attack.State.HitTick == 155 && attack.State.TargetFocusTick == 158 &&
      attack.State.HitDelay == 0 && attack.State.AttackCount == 1,
    "separate tick reads are stored in their Delphi fields in source order");

uint[] noFlyTicks = [154, 155, 158];
int noFlyIndex = 0;
var noFly = AxeMonsterBehavior.AttackTarget(
    baseline, () => noFlyTicks[noFlyIndex++], 2, false);
Check(noFly.Handled && noFly.Action == AxeMonsterBehavior.AttackAction.None,
    "in-range volley remains handled when the host cannot launch the axe");
Check(noFlyIndex == 3 && noFly.State.HitTick == 155 && noFly.State.TargetFocusTick == 158,
    "non-launching volley retains the source's three-sample clock sequence");

var chaseTarget = target with { X = 10 };
uint[] outOfRangeTicks = [154, 156];
int outOfRangeIndex = 0;
var outOfRange = AxeMonsterBehavior.AttackTarget(
    baseline with { Target = chaseTarget }, () => outOfRangeTicks[outOfRangeIndex++], 2, true);
Check(!outOfRange.Handled && outOfRange.Action == AxeMonsterBehavior.AttackAction.MoveTowardTarget &&
      outOfRangeIndex == 2 && outOfRange.State.HitTick == 156 &&
      outOfRange.State.TargetFocusTick == baseline.TargetFocusTick,
    "out-of-window chase updates HitTick without sampling or changing target focus time");

uint[] exhaustedTicks = [154, 156];
int exhaustedIndex = 0;
var exhausted = AxeMonsterBehavior.AttackTarget(
    baseline with { AttackCount = 1 }, () => exhaustedTicks[exhaustedIndex++], 0, true);
Check(exhausted.Handled && exhausted.Action == AxeMonsterBehavior.AttackAction.None &&
      exhaustedIndex == 2 && exhausted.State.AttackCount == 0 &&
      exhausted.State.TargetFocusTick == baseline.TargetFocusTick,
    "exhausted volley samples no focus tick and only resets count on random zero");

Console.WriteLine("Wave9/032 dual-axe production tick sampling checks passed.");
