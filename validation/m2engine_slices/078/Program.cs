using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

VerifySourceCoordinateBranchAndFirstMatch();
VerifyDestinationCoordinateSentinelBranch();
VerifyOnlyMinusOneSelectsDestinationLookup();
VerifyNameAndCoordinateMatchingAreExact();
VerifyScanStopsAtFirstMatch();
VerifyEmptyTableReturnsNull();
Console.WriteLine("M2Engine slice 078 MapGateLookupPolicy checks passed.");

static void VerifySourceCoordinateBranchAndFirstMatch()
{
    var first = new MapGateRoute("Gate", 100, 200, 900, 901);
    var second = new MapGateRoute("Gate", 100, 200, 902, 903);
    var table = new TestGateTable(first, second);

    MapGateRoute? result = MapGateLookupPolicy.GetGate(table, "Gate",
        sourceX: 100, sourceY: 200, destinationX: -700, destinationY: 800);

    Same(first, result, "source lookup returns first matching gate even when destination arguments differ");
    Equal(new[] { 0 }, table.ReadIndexes, "source lookup stops after first match");
}

static void VerifyDestinationCoordinateSentinelBranch()
{
    var sourceCoordinatesWouldMatch = new MapGateRoute("Gate", 100, 200, 11, 12);
    var destinationMatch = new MapGateRoute("Gate", 301, 302, 700, 800);
    var table = new TestGateTable(sourceCoordinatesWouldMatch, destinationMatch);

    MapGateRoute? result = MapGateLookupPolicy.GetGate(table, "Gate",
        sourceX: -1, sourceY: 200, destinationX: 700, destinationY: 800);

    Same(destinationMatch, result, "source X sentinel switches to destination coordinate match");
    Equal(new[] { 0, 1 }, table.ReadIndexes, "destination lookup scans in list order");
}

static void VerifyOnlyMinusOneSelectsDestinationLookup()
{
    var gate = new MapGateRoute("Gate", -2, 15, 31, 32);
    var table = new TestGateTable(gate);

    Same(gate, MapGateLookupPolicy.GetGate(table, "Gate",
        sourceX: -2, sourceY: 15, destinationX: 31, destinationY: 32),
        "minus two is a source coordinate, not the sentinel");

    table.ResetReads();
    MapGateRoute? result = MapGateLookupPolicy.GetGate(table, "Gate",
        sourceX: -2, sourceY: 16, destinationX: 31, destinationY: 32);
    IsNull(result, "non-sentinel source lookup ignores matching destination pair");
}

static void VerifyNameAndCoordinateMatchingAreExact()
{
    var gate = new MapGateRoute("Gate", 1, 2, 3, 4);
    var table = new TestGateTable(gate);

    IsNull(MapGateLookupPolicy.GetGate(table, "gate", 1, 2, 3, 4), "gate name comparison is case-sensitive");
    IsNull(MapGateLookupPolicy.GetGate(table, "Gate", 1, 3, 3, 4), "source branch requires both source coordinates");
    IsNull(MapGateLookupPolicy.GetGate(table, "Gate", -1, 2, 3, 5), "destination branch requires both destination coordinates");
}

static void VerifyScanStopsAtFirstMatch()
{
    var first = new MapGateRoute("Gate", 4, 5, 7, 8);
    var unreachableAfterMatch = new MapGateRoute("Gate", 4, 5, 7, 8);
    var table = new TestGateTable(first, unreachableAfterMatch);

    Same(first, MapGateLookupPolicy.GetGate(table, "Gate", 4, 5, 7, 8), "same-key duplicate returns first route object");
    Equal(new[] { 0 }, table.ReadIndexes, "later duplicate is never read after match");
}

static void VerifyEmptyTableReturnsNull()
{
    IsNull(MapGateLookupPolicy.GetGate(new TestGateTable(), "Gate", -1, -1, 0, 0), "empty map gate table");
}

static void IsNull(object? actual, string message)
{
    if (actual is not null) throw new InvalidOperationException($"{message}: expected null, got {actual}");
}

static void Same(object? expected, object? actual, string message)
{
    if (!ReferenceEquals(expected, actual)) throw new InvalidOperationException($"{message}: route identity changed");
}

static void Equal<T>(IReadOnlyList<T> expected, IReadOnlyList<T> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: expected [{string.Join(",", expected)}], got [{string.Join(",", actual)}]");
}

sealed class TestGateTable(params MapGateRoute[] gates) : IMapGateTable
{
    private readonly MapGateRoute[] _gates = gates;
    public List<int> ReadIndexes { get; } = new();
    public int Count => _gates.Length;
    public MapGateRoute GetAt(int index)
    {
        ReadIndexes.Add(index);
        return _gates[index];
    }
    public void ResetReads() => ReadIndexes.Clear();
}
