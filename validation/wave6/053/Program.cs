using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new TestHost();
var rawEnvironment = new object();
var resolvedEnvironment = new object();

host.Maps["$MAP"] = rawEnvironment;
host.Maps["Forest"] = resolvedEnvironment;
host.Counts[rawEnvironment] = 6;
host.Counts[resolvedEnvironment] = 3;

var fixedVar = new MapHumanCountCondition(6, "=extra", false, true, "$MAP", "Forest");
Check(MapHumanCountConditionPolicy.Evaluate(fixedVar, new object(), host), "first comparison character is used");
Check(host.Events.SequenceEqual(["map:$MAP", "count:$MAP"]), "fixed variable raw map lookup wins and short circuits fallback");

host.Events.Clear();
var complete = fixedVar with { CompleteFormat1 = true };
Check(!MapHumanCountConditionPolicy.Evaluate(complete, null, host), "complete format uses parsed map only");
Check(host.Events.SequenceEqual(["map:Forest", "count:Forest"]), "complete format skips raw-token lookup");

host.Events.Clear();
host.Maps.Remove("$MAP");
var fallback = fixedVar with { RequiredCount = 3 };
Check(MapHumanCountConditionPolicy.Evaluate(fallback, null, host), "raw map miss falls back to resolved name");
Check(host.Events.SequenceEqual(["map:$MAP", "map:Forest", "count:Forest"]), "fallback query and count order");

host.Events.Clear();
var parsedNoFixed = fixedVar with { FirstParameterIsFixedVariable = false, RequiredCount = 4, Comparison = "?" };
Check(!MapHumanCountConditionPolicy.Evaluate(parsedNoFixed, null, host), "unknown operator uses greater-than-or-equal and can fail");
Check(host.Events.SequenceEqual(["map:Forest", "count:Forest"]), "non-fixed first parameter skips raw lookup");

var comparisons = new (string Op, int Threshold, bool Expected)[]
{
    ("=", 3, true), (">", 2, true), (">", 3, false), ("<", 4, true), ("<", 3, false), ("x", 3, true)
};
foreach (var (op, threshold, expected) in comparisons)
{
    var c = new MapHumanCountCondition(threshold, op, true, false, "unused", "Forest");
    Check(MapHumanCountConditionPolicy.Evaluate(c, null, host) == expected, $"comparison {op} {threshold}");
}

host.Events.Clear();
var badOperator = new MapHumanCountCondition(0, "", true, false, "", "Forest");
Check(!MapHumanCountConditionPolicy.Evaluate(badOperator, new object(), host), "empty comparison rejected");
Check(host.Events.SequenceEqual(["error"]), "invalid input reports script error before map lookup");
host.Events.Clear();
var negative = badOperator with { Comparison = ">", RequiredCount = -1 };
Check(!MapHumanCountConditionPolicy.Evaluate(negative, null, host), "negative count rejected");
Check(host.Events.SequenceEqual(["error"]), "negative count reports error before map lookup");

host.Events.Clear();
var missing = new MapHumanCountCondition(0, "=", true, false, "", "missing");
Check(!MapHumanCountConditionPolicy.Evaluate(missing, null, host), "missing map returns false");
Check(host.Events.SequenceEqual(["map:missing"]), "missing map does not query human count or report condition error");

host.ThrowOnLookup = true;
bool propagated = false;
try { MapHumanCountConditionPolicy.Evaluate(missing, null, host); }
catch (InvalidOperationException ex) when (ex.Message == "map lookup") { propagated = true; }
Check(propagated, "map lookup exceptions propagate unchanged");

Console.WriteLine("MapHumanCountConditionPolicy checks passed.");

sealed class TestHost : IMapHumanCountConditionHost
{
    public Dictionary<string, object> Maps { get; } = new(StringComparer.Ordinal);
    public Dictionary<object, int> Counts { get; } = new(ReferenceEqualityComparer.Instance);
    public List<string> Events { get; } = [];
    public bool ThrowOnLookup { get; set; }

    public object? FindMap(string mapName)
    {
        Events.Add("map:" + mapName);
        if (ThrowOnLookup) throw new InvalidOperationException("map lookup");
        return Maps.TryGetValue(mapName, out var value) ? value : null;
    }

    public int GetMapHumanCount(object environment)
    {
        var name = ReferenceEquals(environment, Maps.GetValueOrDefault("$MAP")) ? "$MAP" : "Forest";
        Events.Add("count:" + name);
        return Counts[environment];
    }

    public void ScriptConditionError(object? baseObject, MapHumanCountCondition condition) => Events.Add("error");
}
