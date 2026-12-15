using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var runtime = new TestRuntime();
HeroInitializationPolicy.Initialize(runtime);
Check(runtime.Events.SequenceEqual(["base.initialize", "level.recalculate:false", "ability.recalculate"]),
    "THeroObject.Initialize preserves inherited/recalc ordering and False argument");

var throwing = new TestRuntime { ThrowDuringBaseInitialize = true };
bool propagated = false;
try { HeroInitializationPolicy.Initialize(throwing); }
catch (InvalidOperationException) { propagated = true; }
Check(propagated, "inherited initialization exceptions propagate");
Check(throwing.Events.SequenceEqual(["base.initialize"]), "later recalculation is skipped after inherited exception");

Console.WriteLine("Hero initialization policy checks passed.");

sealed class TestRuntime : IHeroInitializationRuntime
{
    public List<string> Events { get; } = [];
    public bool ThrowDuringBaseInitialize { get; init; }

    public void InitializeBaseActor()
    {
        Events.Add("base.initialize");
        if (ThrowDuringBaseInitialize) throw new InvalidOperationException("synthetic base initialization failure");
    }

    public void RecalculateLevelAbilities(bool initialize) => Events.Add($"level.recalculate:{initialize.ToString().ToLowerInvariant()}");
    public void RecalculateAbilities() => Events.Add("ability.recalculate");
}
