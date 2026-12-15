using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var condition = new CheckMonMapCountArguments(
    CompleteFormat1: false,
    FirstParameterIsFixedVariable: true,
    RawMapToken: "$MAP",
    ResolvedMapName: "MapB",
    RequiredCount: 2,
    ExcludeBoundMonsters: true);
var host = new FakeHost();
object mapA = new();
object mapB = new();
host.Maps["$MAP"] = mapA;
host.Maps["MapB"] = mapB;
host.Monsters =
[
    new(49, false),                  // race below RC_ANIMAL
    new(112, false),                 // archer guard
    new(50, true),                   // mastered/bound monster
    new(10, false),                  // NPC
    new(50, false),                  // counts
    new(51, false)                   // counts
];
Check(NpcCommandRule68.CheckMonMapCount(condition, new object(), 0, host), "filtered monster count meets threshold");
Check(host.Calls.SequenceEqual(new[] { "map:$MAP", "monsters:A" }), "raw fixed map token resolves first, then world query");
Check(ReferenceEquals(host.LastMap, mapA), "raw token map is used when found");

host.ClearCalls();
host.Maps.Remove("$MAP");
host.Monsters = [new(50, false)];
Check(!NpcCommandRule68.CheckMonMapCount(condition, new object(), 0, host), "resolved-name fallback counts insufficient monsters");
Check(host.Calls.SequenceEqual(new[] { "map:$MAP", "map:MapB", "monsters:B" }), "fixed map token fallback order");

host.ClearCalls();
var completeFormat = condition with { CompleteFormat1 = true, RequiredCount = 0 };
Check(NpcCommandRule68.CheckMonMapCount(completeFormat, new object(), 0, host), "zero threshold succeeds for existing map");
Check(host.Calls.SequenceEqual(new[] { "map:MapB", "monsters:B" }), "complete format skips raw-token lookup");

host.ClearCalls();
Check(!NpcCommandRule68.CheckMonMapCount(condition with { RequiredCount = -1 }, new object(), 0, host), "negative threshold fails");
Check(host.Errors == 1 && host.Calls.SequenceEqual(new[] { "map:$MAP", "map:MapB", "error" }), "negative count calls script error without enumerating monsters");

host.ClearCalls();
host.Errors = 0;
Check(!NpcCommandRule68.CheckMonMapCount(condition, baseObject: null, 0, host), "null base object returns false");
Check(host.Errors == 0 && host.Calls.SequenceEqual(new[] { "map:$MAP", "map:MapB" }), "map resolution precedes null check and suppresses errors");

host.ClearCalls();
host.Errors = 0;
host.Maps.Clear();
Check(!NpcCommandRule68.CheckMonMapCount(condition, new object(), 0, host), "unknown map returns false");
Check(host.Errors == 1 && host.Calls.SequenceEqual(new[] { "map:$MAP", "map:MapB", "error" }), "unknown map reports error and skips list query");

host.ClearCalls();
host.Errors = 0;
host.Maps["MapB"] = mapB;
host.Monsters = [new(50, false), new(60, false)];
Check(!NpcCommandRule68.CheckMonMapCount(completeFormat with { RequiredCount = 1 }, new object(), NpcCommandRule68.RacePeaceNpc, host),
    "peace NPC base object excludes every map monster");
Check(host.Calls.SequenceEqual(new[] { "map:MapB", "monsters:B" }), "peace NPC still performs world enumeration");

Console.WriteLine("M2Engine slice 068 checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost : ICheckMonMapCountHost
{
    public Dictionary<string, object> Maps { get; } = new(StringComparer.Ordinal);
    public List<string> Calls { get; } = new();
    public IReadOnlyList<CheckMonMapObject> Monsters { get; set; } = Array.Empty<CheckMonMapObject>();
    public int Errors { get; set; }
    public object? LastMap { get; private set; }

    public object? FindMap(string mapName)
    {
        Calls.Add("map:" + mapName);
        if (!Maps.TryGetValue(mapName, out object? map)) return null;
        LastMap = map;
        return map;
    }

    public IReadOnlyList<CheckMonMapObject> GetMapMonsters(object environment)
    {
        string suffix = ReferenceEquals(environment, Maps.GetValueOrDefault("MapB")) ? "B" : "A";
        Calls.Add("monsters:" + suffix);
        return Monsters;
    }

    public void ScriptConditionError(object? baseObject, CheckMonMapCountArguments arguments)
    {
        Calls.Add("error");
        Errors++;
    }

    public void ClearCalls()
    {
        Calls.Clear();
        LastMap = null;
    }
}
