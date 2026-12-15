using GameOfGeeM2.CSharp.M2Engine;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var runtime = new Runtime { TickCount = 100 };
var map = new EnvironmentState();
var otherMap = new EnvironmentState();
using var manager = new ItemManager(runtime);
var origin = NewItem(runtime, map, 0, 0);
var diagonal = NewItem(runtime, map, 2, 2);
var edge = NewItem(runtime, map, -2, 0);
var outside = NewItem(runtime, map, 2, 3);
var foreign = NewItem(runtime, otherMap, 1, 1);
var ghost = NewItem(runtime, map, 1, 0);
ghost.MakeGhost();
foreach (var item in new[] { origin, diagonal, edge, outside, foreign, ghost }) manager.AddItem(item);

var preexisting = NewItem(runtime, otherMap, 100, 100);
var matches = new List<ItemObject> { preexisting };
int count = manager.FindItems(map, 0, 0, 2, matches);
Require(count == 3, "inclusive square bounds count diagonal and edge items but exclude out-of-range, foreign-map and ghost items");
Require(ReferenceEquals(matches[0], preexisting), "caller-owned result list is appended to rather than cleared");
Require(matches.Skip(1).SequenceEqual(new[] { origin, diagonal, edge }), "matching results preserve manager insertion order");
Require(manager.FindItems(map, 0, 0, -1) == 0, "negative range yields no matches");
Require(manager.FindItems(map, 0, 0, 0) == 1, "zero range matches the exact coordinate only");

Require(ReferenceEquals(manager.FindItem(map, diagonal), diagonal), "identity lookup returns exact live map item");
Require(manager.FindItem(map, outside.MapX, outside.MapY) == outside, "coordinate lookup returns first live item at coordinate");
Require(ReferenceEquals(manager.FindItem(map, 2, 2, diagonal), diagonal), "identity-plus-coordinate overload returns argument identity");
Require(manager.FindItem(map, 2, 3, diagonal) is null, "identity-plus-coordinate overload requires argument coordinates to match");
Require(manager.FindItem(otherMap, diagonal) is null, "identity lookup also requires exact environment identity");

Console.WriteLine("ItemEvent residual lookup checks passed.");

static ItemObject NewItem(Runtime runtime, IItemEnvironment environment, int x, int y) => new(runtime)
{
    Environment = environment,
    MapX = x,
    MapY = y
};

sealed class Runtime : IItemEventRuntime
{
    public uint TickCount { get; set; }
    public uint ClearDropOnFloorItemTime => uint.MaxValue;
    public uint FloorItemCanPickUpTime => uint.MaxValue;
    public IItemStandardRecord? GetStandardItem(ushort itemIndex) => null;
    public void LogItemDisappear(string mapName, int x, int y, string itemName, int makeIndex, string description) { }
    public void ReportItemManagerException(Exception exception) => throw exception;
}

sealed class EnvironmentState : IItemEnvironment
{
    public bool IsInstanceMap => false;
    public bool IsInstanceMapCreated => true;
    public string MapName => "test";
    public bool DeleteFromMap(int x, int y, ItemObject item) => true;
}
