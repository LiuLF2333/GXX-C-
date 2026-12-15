using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
using GameOfGeeM2.CSharp.M2Engine;

var hero = new HeroState { IsTargetMode = true };
var runtime = new Runtime(10, 20, 30);
var attacker = new Actor("attacker");
HeroLastHiterPolicy.SetLastHiter(hero, attacker, runtime);
Require(ReferenceEquals(hero.LastHiter, attacker), "special branch records attacker");
Require(hero.LastHiterTick == 10 && hero.ExpHitterTick == 20, "special branch takes two independent ticks");
Require(hero.ExpHitter is null, "special branch does not assign ExpHitter");
Require(runtime.ProperTargetChecks == 0, "special branch bypasses inherited ownership/range eligibility");
Require(hero.Trace.SequenceEqual(new[] { "last:attacker", "lastTick:10", "expTick:20" }), "special branch side-effect order");

// Same attacker as the current target takes the inherited path, not the override's special branch.
hero = new HeroState { IsTargetMode = true, TargetCreature = attacker };
runtime = new Runtime(41, 42);
HeroLastHiterPolicy.SetLastHiter(hero, attacker, runtime);
Require(ReferenceEquals(hero.LastHiter, attacker) && hero.LastHiterTick == 41, "same-target attacker is recorded by inherited behavior");
Require(ReferenceEquals(hero.ExpHitter, attacker) && hero.ExpHitterTick == 42, "eligible first ExpHitter is assigned and timestamped");
Require(runtime.ProperTargetChecks == 1, "inherited path consults ownership/range target eligibility");
Require(hero.Trace.SequenceEqual(new[] { "last:attacker", "lastTick:41", "proper:attacker", "exp:attacker", "expTick:42" }), "inherited side-effect order");

// If the inherited attacker is outside the host's owner/range rule, only last-hitter bookkeeping changes.
hero = new HeroState { IsTargetMode = false, ProperTargetAllowed = false };
runtime = new Runtime(51);
var foreign = new Actor("foreign");
HeroLastHiterPolicy.SetLastHiter(hero, foreign, runtime);
Require(ReferenceEquals(hero.LastHiter, foreign) && hero.LastHiterTick == 51, "ineligible attacker still becomes LastHiter");
Require(hero.ExpHitter is null && hero.ExpHitterTick == 0, "ineligible attacker does not become ExpHitter");
Require(hero.Trace.SequenceEqual(new[] { "last:foreign", "lastTick:51", "proper:foreign" }), "ineligible inherited side-effect order");

// Existing ExpHitter ownership is sticky; only the same attacker refreshes its tick.
hero = new HeroState { IsTargetMode = false, ExpHitter = attacker };
runtime = new Runtime(61, 62);
HeroLastHiterPolicy.SetLastHiter(hero, attacker, runtime);
Require(ReferenceEquals(hero.ExpHitter, attacker) && hero.ExpHitterTick == 62, "same ExpHitter only refreshes time");
Require(hero.Trace.SequenceEqual(new[] { "last:attacker", "lastTick:61", "expTick:62" }), "same ExpHitter does not replace owner");

// A different attacker cannot steal an existing ExpHitter and does not refresh its timestamp.
var owner = new Actor("owner");
hero = new HeroState { IsTargetMode = false, ExpHitter = owner };
runtime = new Runtime(71);
HeroLastHiterPolicy.SetLastHiter(hero, attacker, runtime);
Require(ReferenceEquals(hero.ExpHitter, owner) && hero.ExpHitterTick == 0, "different attacker leaves ExpHitter ownership and tick unchanged");
Require(runtime.ProperTargetChecks == 0, "existing different ExpHitter skips eligibility query");
Require(hero.Trace.SequenceEqual(new[] { "last:attacker", "lastTick:71" }), "no-op ExpHitter branch side effects");

Console.WriteLine("HeroLastHiterPolicy checks passed.");

var map = new object();
var heroPosition = new HeroPosition(8, 9, map);
var hitterPosition = new HeroPosition(18, 19, map);
Require(!HeroBehavior.CheckLastHitterRange(null, heroPosition, null, checkMaster: false),
    "nil hitter is outside the hero range");
Require(!HeroBehavior.CheckLastHitterRange(null, heroPosition, heroPosition, checkMaster: true),
    "nil hitter is outside the master range");
Require(HeroBehavior.CheckLastHitterRange(hitterPosition, heroPosition, null, checkMaster: false),
    "non-null hitter still uses the hero range rule");

var noChecks = new HeroMagicUseCondition(
    new(false, HeroCompareSymbol.Equal, HeroLevelCompareType.FixedLevel, 0),
    new(false, HeroCompareSymbol.Equal, HeroHpCompareType.Number, 0),
    new(true, HeroCompareSymbol.Less, HeroHpCompareType.Percentage, 1),
    new(false, HeroCompareSymbol.Equal, HeroHpCompareType.Number, 0),
    new(false, HeroCompareSymbol.Equal, HeroHpCompareType.Number, 0),
    new(), new(false, 0, 0), new(false, 0, 0), false);
var target = new HeroTarget(1, 100, 100, 0, 0, 0, 0, new());
var world = new ConditionWorld();
Require(HeroBehavior.CheckHeroMagicUseCondition(noChecks,
    new HeroVitals(1, 100, 100, 50, 0, 0, 0), target, world),
    "MaxMP <= 0 gates the hero MP percentage check to zero even when MaxHP is positive");
var positiveMpGuard = noChecks with
{
    HeroMpCheck = new(true, HeroCompareSymbol.Equal, HeroHpCompareType.Percentage, 50)
};
Require(HeroBehavior.CheckHeroMagicUseCondition(positiveMpGuard,
    new HeroVitals(1, 100, 100, 50, 1, 0, 0), target, world),
    "positive MaxMP enables the percentage calculation while its denominator remains MaxHP");

Console.WriteLine("Hero behavior edge checks passed.");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed record Actor(string Name);

sealed class HeroState : IHeroLastHiterState
{
    public bool IsTargetMode { get; init; }
    public object? TargetCreature { get; init; }
    public object? LastHiter { get; private set; }
    public uint LastHiterTick { get; private set; }
    public object? ExpHitter { get; set; }
    public uint ExpHitterTick { get; private set; }
    public bool ProperTargetAllowed { get; init; } = true;
    public List<string> Trace { get; } = [];
    public void SetLastHiter(object? attacker) { LastHiter = attacker; Trace.Add($"last:{(attacker as Actor)?.Name ?? "null"}"); }
    public void SetLastHiterTick(uint tick) { LastHiterTick = tick; Trace.Add($"lastTick:{tick}"); }
    public void SetExpHitter(object attacker) { ExpHitter = attacker; Trace.Add($"exp:{((Actor)attacker).Name}"); }
    public void SetExpHitterTick(uint tick) { ExpHitterTick = tick; Trace.Add($"expTick:{tick}"); }
}

sealed class Runtime(params uint[] ticks) : IHeroLastHiterRuntime
{
    private int _tickIndex;
    public int ProperTargetChecks { get; private set; }
    public uint GetTickCount() => _tickIndex < ticks.Length ? ticks[_tickIndex++] : throw new InvalidOperationException("Unexpected extra clock read.");
    public bool IsProperTarget(object attacker, IHeroLastHiterState hero)
    {
        ProperTargetChecks++;
        (hero as HeroState)?.Trace.Add($"proper:{((Actor)attacker).Name}");
        return ((HeroState)hero).ProperTargetAllowed;
    }
}

sealed class ConditionWorld : IHeroConditionWorld
{
    public int CountFriends(HeroTarget center, int range) => 0;
    public int CountEnemies(HeroVitals hero, HeroTarget center, int range) => 0;
}
