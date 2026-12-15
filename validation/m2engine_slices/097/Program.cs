using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

VerifySourceMapCenterPriorityAndOrder();
VerifySourceMapFallbackAndFirstDuplicate();
VerifyNameBasedSourceAndDestinationOutputBranches();
VerifySentinelOutputsAndExactNameMatching();
VerifyTableErrorsPropagateAtThePointOfAccess();
Console.WriteLine("M2Engine slice 097 MapRoutePolicy checks passed.");

static void VerifySourceMapCenterPriorityAndOrder()
{
    var fallbackEarlier = new MapRouteEntry("West", "MapA", 1, 2, "Fallback", 30, 40, IsCenter: false);
    var centerLater = new MapRouteEntry("West", "MapA", 5, 6, "Center", 50, 60, IsCenter: true);
    var table = new TestRouteTable(fallbackEarlier, centerLater);

    MapRouteInfo result = MapRoutePolicy.GetMapGateInfoBySourceMap(table, "West", "MapA");

    Equal(new MapRouteInfo("Center", 5, 6, 50, 60), result,
        "center pass wins over an earlier fallback route");
    EqualIndexes(new[] { 0, 1 }, table.ReadIndexes, "center pass scans in order and returns before fallback scan");
}

static void VerifySourceMapFallbackAndFirstDuplicate()
{
    var first = new MapRouteEntry("West", "MapA", 7, 8, "First", 70, 80, IsCenter: false);
    var duplicate = new MapRouteEntry("West", "MapA", 9, 10, "Second", 90, 100, IsCenter: false);
    var wrongMap = new MapRouteEntry("West", "MapB", 11, 12, "WrongMap", 110, 120, IsCenter: true);
    var table = new TestRouteTable(first, duplicate, wrongMap);

    MapRouteInfo result = MapRoutePolicy.GetMapGateInfoBySourceMap(table, "West", "MapA");

    Equal(new MapRouteInfo("First", 7, 8, 70, 80), result,
        "when there is no matching center, first matching route supplies output");
    EqualIndexes(new[] { 0, 1, 2, 0 }, table.ReadIndexes,
        "first pass scans all routes before fallback starts from list index zero");
}

static void VerifyNameBasedSourceAndDestinationOutputBranches()
{
    var nonCenter = new MapRouteEntry("Gate", "MapOld", 1, 2, "DestOld", 11, 12, IsCenter: false);
    var center = new MapRouteEntry("Gate", "MapCenter", 3, 4, "DestCenter", 13, 14, IsCenter: true);
    var table = new TestRouteTable(nonCenter, center);

    MapRouteEndpointInfo source = MapRoutePolicy.GetMapGateInfoByName(table, "Gate", isSource: true);
    Equal(new MapRouteEndpointInfo("MapCenter", 3, 4), source,
        "source=true selects source map and coordinates from the first center");
    EqualIndexes(new[] { 0, 1 }, table.ReadIndexes, "name center lookup reads only through first center");

    table.ResetReads();
    MapRouteEndpointInfo destination = MapRoutePolicy.GetMapGateInfoByName(table, "Gate", isSource: false);
    Equal(new MapRouteEndpointInfo("DestCenter", 13, 14), destination,
        "source=false selects destination map and coordinates from the same center route");
    EqualIndexes(new[] { 0, 1 }, table.ReadIndexes, "destination lookup uses same center-first route choice");

    table = new TestRouteTable(nonCenter);
    MapRouteEndpointInfo fallbackDestination = MapRoutePolicy.GetMapGateInfoByName(table, "Gate", isSource: false);
    Equal(new MapRouteEndpointInfo("DestOld", 11, 12), fallbackDestination,
        "destination branch falls back to first route when center is absent");
    EqualIndexes(new[] { 0, 0 }, table.ReadIndexes, "no-center route is read once in each ordered pass");
}

static void VerifySentinelOutputsAndExactNameMatching()
{
    var table = new TestRouteTable(new MapRouteEntry("Gate", "Map", 1, 2, "Other", 3, 4, IsCenter: false));
    Equal(MapRouteInfo.Empty, MapRoutePolicy.GetMapGateInfoBySourceMap(table, "gate", "Map"),
        "case-mismatched name returns empty map and -1 coordinate sentinels");
    EqualIndexes(new[] { -1, -1, -1, -1 },
        new[] { MapRouteInfo.Empty.SourceX, MapRouteInfo.Empty.SourceY, MapRouteInfo.Empty.DestinationX, MapRouteInfo.Empty.DestinationY },
        "not-found output sentinel coordinate values");
    table.ResetReads();
    MapRouteEndpointInfo absent = MapRoutePolicy.GetMapGateInfoByName(table, "Missing", isSource: true);
    Equal(MapRouteEndpointInfo.Empty, absent, "name-only lookup returns initialized sentinels when absent");
    EqualIndexes(new[] { 0, 0 }, table.ReadIndexes, "both center and fallback scans occur on a miss");
}

static void VerifyTableErrorsPropagateAtThePointOfAccess()
{
    var expected = new InvalidOperationException("route table failure");
    var table = new TestRouteTable(new MapRouteEntry("Gate", "Map", 1, 2, "Dest", 3, 4, IsCenter: false))
    {
        ThrowAtIndex = 0,
        ExceptionToThrow = expected
    };
    bool sameException = false;
    string destinationMapName = "unchanged";
    int sourceX = 101, sourceY = 102, destinationX = 103, destinationY = 104;
    try { MapRoutePolicy.GetMapGateInfoBySourceMap(table, "Gate", "Map", ref destinationMapName,
        ref sourceX, ref sourceY, ref destinationX, ref destinationY); }
    catch (InvalidOperationException error) { sameException = ReferenceEquals(expected, error); }
    IsTrue(sameException, "adapter exception propagates unchanged rather than being swallowed");
    EqualIndexes(new[] { 0 }, table.ReadIndexes, "no fallback scan begins after failed first access");
    Equal(MapRouteInfo.Empty, new MapRouteInfo(destinationMapName, sourceX, sourceY, destinationX, destinationY),
        "ref outputs already contain source sentinel initialization when the first map access throws");

    table.ResetReads();
    string mapName = "unchanged";
    int x = 201, y = 202;
    sameException = false;
    try { MapRoutePolicy.GetMapGateInfoByName(table, "Gate", isSource: false, ref mapName, ref x, ref y); }
    catch (InvalidOperationException error) { sameException = ReferenceEquals(expected, error); }
    IsTrue(sameException, "name lookup adapter failure propagates");
    Equal(MapRouteEndpointInfo.Empty, new MapRouteEndpointInfo(mapName, x, y),
        "endpoint var outputs are initialized before an adapter error");
}

static void IsTrue(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
}

static void EqualIndexes(IReadOnlyList<int> expected, IReadOnlyList<int> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: expected [{string.Join(",", expected)}], got [{string.Join(",", actual)}]");
}

sealed class TestRouteTable(params MapRouteEntry[] entries) : IMapRouteTable
{
    private readonly MapRouteEntry[] _entries = entries;
    public List<int> ReadIndexes { get; } = new();
    public int? ThrowAtIndex { get; init; }
    public Exception? ExceptionToThrow { get; init; }
    public int Count => _entries.Length;
    public MapRouteEntry GetAt(int index)
    {
        ReadIndexes.Add(index);
        if (ThrowAtIndex == index) throw ExceptionToThrow ?? new InvalidOperationException("requested route table error");
        return _entries[index];
    }
    public void ResetReads() => ReadIndexes.Clear();
}
