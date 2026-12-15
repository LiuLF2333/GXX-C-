using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var random = new ScriptedRandom(20, 30);
var calls = new List<string>();
var notifications = new List<BlastHitNotification>();
var target = new BlastHitTarget(new object(), Direction: 6, X: 120, Y: 321);
var attacker = new BlastHitAttacker(
    Race: BlastHitPolicy.PlayerRace,
    BlastHitRate: 30,
    FatalBlowRate: 30,
    FatalBlowPower: 200,
    HasTimedBlastHitRate: true,
    TimedBlastHitRateValue: 150);
var config = new BlastHitConfig(
    CritAttackHurtRate: 100,
    FatalBlowBasePower: 100,
    FatalBlowNeedPower1: 120,
    FatalBlowNeedPower2: 150,
    FatalBlowNeedPower3: 200);

var result = BlastHitPolicy.Apply(100, attacker, target, config,
    upper => { calls.Add("random"); return random.Next(upper); }, t => { calls.Add("crit-defense"); return 10; },
    t => { calls.Add("fatal-defense"); return 25; },
    notice => { calls.Add("notice"); notifications.Add(notice); }, delayTime: 37);
Assert(result == new BlastHitResult(750, BlastHitType.FatalBlow4), "ordered normal critical then partial-defense fatal blow");
Assert(random.Requests.SequenceEqual(new[] { 100, 100 }), "two independent inclusive chance checks");
Assert(calls.SequenceEqual(new[] { "crit-defense", "random", "notice", "random", "fatal-defense" }),
    "defense/random/notification callback branch order");
Assert(notifications.Count == 1 && notifications[0].Damage == 300 && notifications[0].DelayTime == 37,
    "normal blast notification carries pre-fatal damage and requested delay");
Assert(ReferenceEquals(notifications[0].Target.Identity, target.Identity) && notifications[0].Target.Direction == 6 &&
       notifications[0].Target.X == 120 && notifications[0].Target.Y == 321,
    "notification retains target direction and coordinates");

// Inclusive chance boundary: a draw exactly equal to adjusted rate succeeds.
var inclusiveRandom = new ScriptedRandom(20);
var inclusiveNotices = new List<BlastHitNotification>();
var inclusive = BlastHitPolicy.Apply(10,
    new BlastHitAttacker(BlastHitPolicy.HeroRace, 25, 0, 0, false, 100), target,
    new BlastHitConfig(100, 100, 120, 150, 200), inclusiveRandom.Next,
    _ => 5, _ => throw new InvalidOperationException("fatal defense should not be read"), inclusiveNotices.Add);
Assert(inclusive == new BlastHitResult(20, BlastHitType.BlastHit) && inclusiveRandom.Requests.SequenceEqual(new[] { 100 }),
    "draw equal to adjusted chance passes the inclusive comparison");
Assert(inclusiveNotices.Count == 1 && inclusiveNotices[0].Damage == 20, "accepted critical emits a notification");

// Target resistance reduces a chance to zero and suppresses Random(100) entirely.
var noChanceRandom = new ScriptedRandom();
var noChanceCalls = new List<string>();
var noChance = BlastHitPolicy.Apply(10,
    new BlastHitAttacker(BlastHitPolicy.PlayerMonsterRace, 15, 0, 0, false, 100), target,
    new BlastHitConfig(100, 100, 120, 150, 200), noChanceRandom.Next,
    _ => { noChanceCalls.Add("crit"); return 15; }, _ => throw new InvalidOperationException(),
    _ => throw new InvalidOperationException());
Assert(noChance == new BlastHitResult(10, BlastHitType.None), "resistance can reduce adjusted chance to zero");
Assert(noChanceRandom.Requests.Count == 0 && noChanceCalls.SequenceEqual(new[] { "crit" }), "no random draw for non-positive adjusted chance");

// Fatal blow works on non-player race too, is not blocked by fatal defense >=100,
// and threshold comparisons are strict (<), so exact 120/150/200 boundaries move up.
var fatalRandom = new ScriptedRandom(0);
var fatalOnly = BlastHitPolicy.Apply(100,
    new BlastHitAttacker(Race: 2, BlastHitRate: 80, FatalBlowRate: 0, FatalBlowPower: 0,
        HasTimedBlastHitRate: false, TimedBlastHitRateValue: 100), target,
    new BlastHitConfig(500, 100, 120, 150, 200), fatalRandom.Next,
    _ => throw new InvalidOperationException("ineligible attacker should not query crit resistance"),
    _ => throw new InvalidOperationException("fatal branch disabled"),
    _ => throw new InvalidOperationException());
Assert(fatalOnly == new BlastHitResult(100, BlastHitType.None) && fatalRandom.Requests.Count == 0,
    "normal critical is limited to the three listed races");

var boundaryCases = new[]
{
    (FatalPower: 20, ExpectedDamage: 120, Expected: BlastHitType.FatalBlow2),
    (FatalPower: 50, ExpectedDamage: 150, Expected: BlastHitType.FatalBlow3),
    (FatalPower: 100, ExpectedDamage: 200, Expected: BlastHitType.FatalBlow4)
};
foreach (var (fatalPower, expectedDamage, expected) in boundaryCases)
{
    var boundary = BlastHitPolicy.Apply(100,
        new BlastHitAttacker(2, 0, 100, fatalPower, false, 100), target,
        new BlastHitConfig(100, 100, 120, 150, 200), new ScriptedRandom(99).Next,
        _ => throw new InvalidOperationException(), _ => 0,
        _ => throw new InvalidOperationException());
    Assert(boundary.Type == expected && boundary.Damage == expectedDamage,
        $"strict fatal threshold boundary {fatalPower}");
}

// A defense of 100 or more negates all added fatal power. Classification then
// uses the original (pre-fatal) damage ratio, which reaches threshold 1 exactly.
var fullyDefended = BlastHitPolicy.Apply(100,
    new BlastHitAttacker(2, 0, 100, 200, false, 100), target,
    new BlastHitConfig(100, 100, 120, 150, 200), new ScriptedRandom(0).Next,
    _ => throw new InvalidOperationException(), _ => 100,
    _ => throw new InvalidOperationException());
Assert(fullyDefended == new BlastHitResult(100, BlastHitType.FatalBlow1), "fatal defense >=100 cancels added damage");

// Overflow/narrowing: a full-scale critical percentage makes Round(...) exceed
// UInt32; Delphi's LongWord cast wraps before the signed-Integer cap (4294967395 -> 99).
var overflowedCrit = BlastHitPolicy.Apply(100,
    new BlastHitAttacker(BlastHitPolicy.PlayerRace, 100, 0, 0, false, 100), null,
    new BlastHitConfig(uint.MaxValue, 100, 120, 150, 200), new ScriptedRandom(0).Next,
    _ => throw new InvalidOperationException("no target means no critical resistance read"),
    _ => throw new InvalidOperationException(),
    _ => throw new InvalidOperationException());
Assert(overflowedCrit == new BlastHitResult(99, BlastHitType.BlastHit), "LongWord wrap occurs before High(Integer) cap");

// Critical chance above 99 still follows the exact <= comparison and must use
// only Random(100); a value of 100 succeeds for chance 100, while 101 cannot appear.
var alwaysRandom = new ScriptedRandom(99);
var noTargetCrit = BlastHitPolicy.Apply(7,
    new BlastHitAttacker(BlastHitPolicy.PlayerRace, 100, 0, 0, false, 100), null,
    new BlastHitConfig(0, 100, 120, 150, 200), alwaysRandom.Next,
    _ => throw new InvalidOperationException(), _ => throw new InvalidOperationException(),
    _ => throw new InvalidOperationException());
Assert(noTargetCrit.Type == BlastHitType.BlastHit && alwaysRandom.Requests.SequenceEqual(new[] { 100 }),
    "no-target critical still rolls and suppresses target notification");

// Required delegates are validated even when branch conditions would not call them.
Expect<ArgumentNullException>(() => BlastHitPolicy.Apply(0, default, null, default,
    null!, _ => 0, _ => 0, _ => { }));
Expect<ArgumentNullException>(() => BlastHitPolicy.Apply(0, default, null, default,
    _ => 0, null!, _ => 0, _ => { }));
Expect<ArgumentNullException>(() => BlastHitPolicy.Apply(0, default, null, default,
    _ => 0, _ => 0, null!, _ => { }));
Expect<ArgumentNullException>(() => BlastHitPolicy.Apply(0, default, null, default,
    _ => 0, _ => 0, _ => 0, null!));
Console.WriteLine("BlastHitPolicy behavior checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Failed: " + message);
}

static void Expect<TException>(Action action) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
}

sealed class ScriptedRandom(params int[] values)
{
    private readonly Queue<int> _values = new(values);
    public List<int> Requests { get; } = new();
    public int Next(int exclusiveUpperBound)
    {
        Requests.Add(exclusiveUpperBound);
        if (exclusiveUpperBound != 100) throw new InvalidOperationException("Unexpected random bound.");
        if (_values.Count == 0) throw new InvalidOperationException("Unexpected random draw.");
        int value = _values.Dequeue();
        if ((uint)value >= (uint)exclusiveUpperBound) throw new InvalidOperationException("Fixture random out of range.");
        return value;
    }
}
