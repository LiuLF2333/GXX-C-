using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new FakeHost { RandomValue = 0 };
WealthAnimalDamagePolicy.Apply(12, false, false, host);
Check(host.Events.SequenceEqual(["damage:12", "random:100", "crazy:100", "broadcast"]),
    "normal successful roll damages then opens crazy mode then broadcasts");
Check(host.Messages.Single() == WealthAnimalDamagePolicy.CrazyModeMessage, "source broadcast text is exact");

host = new FakeHost { RandomValue = 7 };
WealthAnimalDamagePolicy.Apply(5, false, false, host);
Check(host.Events.SequenceEqual(["damage:5", "random:100"]), "nonzero roll only applies damage");

host = new FakeHost { RandomValue = 0 };
WealthAnimalDamagePolicy.Apply(5, false, true, host);
Check(host.Events.SequenceEqual(["damage:5"]), "existing crazy mode skips RNG and broadcast");

host = new FakeHost { RandomValue = 0 };
WealthAnimalDamagePolicy.Apply(0, false, false, host);
WealthAnimalDamagePolicy.Apply(-1, false, false, host);
WealthAnimalDamagePolicy.Apply(3, true, false, host);
Check(host.Events.Count == 0, "nonpositive damage and dead state short circuit all effects");

host = new FakeHost { RandomValue = 0, DamageError = new InvalidOperationException("damage") };
try { WealthAnimalDamagePolicy.Apply(1, false, false, host); throw new InvalidOperationException("expected damage error"); }
catch (InvalidOperationException ex) when (ex.Message == "damage") { }
Check(host.Events.SequenceEqual(["damage:1"]), "damage exception prevents RNG and later effects");

host = new FakeHost { RandomValue = 0, BroadcastError = new InvalidOperationException("broadcast") };
try { WealthAnimalDamagePolicy.Apply(1, false, false, host); throw new InvalidOperationException("expected broadcast error"); }
catch (InvalidOperationException ex) when (ex.Message == "broadcast") { }
Check(host.Events.SequenceEqual(["damage:1", "random:100", "crazy:100", "broadcast"]),
    "broadcast failure follows damage and crazy-mode mutation");
Console.WriteLine("Wealth animal damage checks passed.");

sealed class FakeHost : IWealthAnimalDamageHost
{
    public int RandomValue { get; init; }
    public Exception? DamageError { get; init; }
    public Exception? BroadcastError { get; init; }
    public List<string> Events { get; } = [];
    public List<string> Messages { get; } = [];
    public void DamageHealth(int damage) { Events.Add($"damage:{damage}"); if (DamageError is not null) throw DamageError; }
    public int Random(int exclusiveUpperBound) { Events.Add($"random:{exclusiveUpperBound}"); return RandomValue; }
    public void OpenCrazyMode(int seconds) => Events.Add($"crazy:{seconds}");
    public void Broadcast(string message) { Events.Add("broadcast"); Messages.Add(message); if (BroadcastError is not null) throw BroadcastError; }
}
