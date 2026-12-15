using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var targetHuman = new PowerRateTarget(PowerRatePolicy.PlayerRace, null);
var targetHero = new PowerRateTarget(PowerRatePolicy.HeroRace, null);
var targetMonster = new PowerRateTarget(80, null);
var config = new PowerRateConfig(HumanAttackHeroPowerRate: 200, MonsterAttackHeroPowerRate: 75);

// Direct human and target-master human classification.
Equal(152, Apply(new(PowerRatePolicy.PlayerRace, false, 150, 50, 100), targetHuman, 101, config), "human ties-to-even");
Equal(150, Apply(new(PowerRatePolicy.PlayerRace, false, 150, 50, 100), new(80, PowerRatePolicy.HeroRace), 100, config), "target master is human");

// Non-positive player rates are ignored, while the source's separate hero-target
// factor still applies to player/hero and player-monster branches.
Equal(200, Apply(new(PowerRatePolicy.PlayerRace, false, 0, -5, 100), targetHero, 100, config), "nonpositive rate skipped");
Equal(150, Apply(new(PowerRatePolicy.PlayerMonsterRace, true, 150, 20, 50), targetHero, 100, config), "ordered player-monster factors");

// Other summoned creatures use the slave human rate, including a human's hero;
// they do not also receive HumanAttackHeroPowerRate.
Equal(75, Apply(new(80, true, 999, 999, 75), targetHero, 100, config), "summoned monster hero rate branch");
Equal(75, Apply(new(80, false, 0, 0, 0), targetHero, 100, config), "unowned monster versus hero");
Equal(100, Apply(new(80, false, 0, 0, 0), targetMonster, 100, config), "ordinary monster target unchanged");

// Only upper saturation exists in Delphi. Negative results are not clamped and
// narrow using unchecked 32-bit conversion, matching the source assignment.
Equal(int.MaxValue, Apply(new(0, false, int.MaxValue, 0, 0), targetHuman, int.MaxValue, config), "upper cap");
Equal(-150, Apply(new(0, false, 150, 0, 0), targetHuman, -100, config), "negative arithmetic retained");

// Checked Delphi Round-to-Int64 overflow behavior is surfaced on pathological
// compounded rates rather than silently wrapping a floating conversion.
Throws<OverflowException>(() => Apply(
    new(PowerRatePolicy.PlayerMonsterRace, true, int.MaxValue, 100, int.MaxValue),
    targetHero,
    int.MaxValue,
    new(int.MaxValue, int.MaxValue)));

Console.WriteLine("ObjBase power-rate policy checks passed.");

static int Apply(PowerRateAttacker attacker, PowerRateTarget target, int power, PowerRateConfig config) =>
    PowerRatePolicy.Apply(attacker, target, power, config);

static void Equal(int expected, int actual, string name)
{
    if (expected != actual) throw new Exception($"{name}: expected {expected}, got {actual}");
}

static void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new Exception($"Expected {typeof(T).Name}.");
}
