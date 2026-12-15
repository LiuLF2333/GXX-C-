using GameOfGeeM2.CSharp.M2Engine.MapEnvironment;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
using GameOfGeeM2.CSharp.M2Engine;

static void Require(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var mapBytes = new byte[52 + 4 * 12];
mapBytes[0] = 2; // legacy width
mapBytes[2] = 2; // legacy height
// Cell (1,0) has background high bit set, marking it blocked.
mapBytes[52 + (1 * 2 + 0) * 12 + 1] = 0x80;
var map = EnvirMapDecoder.Decode(mapBytes);
var scene = new MapSceneAdapter(map, (x, y) => x == 0 && y == 1,
    (seeker, x, y, excludeDead) => (seeker, x, y, excludeDead),
    (x, y) => $"event:{x},{y}");

Require(scene.Width == 2 && scene.Height == 2, "decoded map bounds were not exposed");
Require(scene.CanWalk(0, 0, false), "open cell should be walkable");
Require(!scene.CanWalk(1, 0, true), "terrain blockage must remain blocked even when actors are ignored");
Require(!scene.CanWalk(0, 1, false), "live scene occupancy should block normal movement");
Require(scene.CanWalk(0, 1, true), "Delphi boFlag should bypass actor occupancy");
Require(!scene.CanWalk(-1, 0, true), "out-of-bounds cell should be blocked");
Require(scene.TryGetNextPosition(0, 0, 2, 1, out var x, out var y) && x == 1 && y == 0,
    "DR_RIGHT should advance one cell");
Require(!scene.TryGetNextPosition(1, 0, 2, 1, out x, out y) && x == 1 && y == 0,
    "DR_RIGHT at map edge should preserve the source point");
Require(scene.TryGetNextPosition(1, 1, 7, 1, out x, out y) && x == 0 && y == 0,
    "DR_UPLEFT should move diagonally");
Require(!scene.TryGetNextPosition(0, 0, 99, 1, out x, out y) && x == 0 && y == 0,
    "unknown Delphi directions must preserve the source point");
Require(!scene.TryGetNextPosition(0, 0, 2, 0, out x, out y) && x == 0 && y == 0,
    "zero distance must preserve the source point");
Require(scene.TryGetNextPosition(1, 0, 2, -1, out x, out y) && x == 0 && y == 0,
    "negative distance must retain Delphi's unchecked arithmetic semantics");
var seeker = new object();
Require(Equals(scene.GetMovingObject(seeker, 1, 1, true), (seeker, 1, 1, true)),
    "moving-object callback arguments should pass through unchanged");
Require((string?)scene.GetEvent(1, 0) == "event:1,0", "event callback should pass through");
Require(scene.GetMovingObject(seeker, -1, 0, false) is null,
    "invalid moving-object coordinates must short-circuit before the host callback");
Require(scene.GetEvent(2, 0) is null,
    "invalid event coordinates must short-circuit before the host callback");
Console.WriteLine("M2 map/scene adapter checks passed");

// The production dummy boundary must be backed by the decoded map adapter and
// typed live callbacks.  Verify those callbacks are forwarded without creating
// an implicit empty-map fallback.
var actor = new TBaseObject();
var gameEvent = new TGameEvent();
var typedScene = new MapSceneAdapter(map,
    (_, _) => false,
    (_, _, _, _) => actor,
    (_, _) => gameEvent);
var dummy = new TDummyObject();
var runtime = new DummyMapRuntimeAdapter(typedScene, _ => actor);
Require(runtime.GetMovingObjectEx(dummy, 0, 0, true) == actor,
    "typed moving-object callback should be returned by the dummy runtime");
Require(runtime.GetEvent(0, 0) == gameEvent,
    "typed event callback should be returned by the dummy runtime");
Require(runtime.SearchTarget(dummy) == actor,
    "target search callback should be returned by the dummy runtime");
Require(runtime.CanWalk(0, 0, false),
    "decoded terrain should remain authoritative through the dummy runtime");

// TAnimalObject.SearchTarget leaves the current target untouched when the map
// contains no replacement, and routes a discovered candidate through
// SetTargetCreat so the shared dead/ghost/name gates and target ticks run.
TBaseObject? searchResult = null;
var searchRuntime = new DummyMapRuntimeAdapter(typedScene, _ => searchResult);
dummy.m_PEnvir = new TDummyMapEnvironment(searchRuntime);
var existingTarget = new TBaseObject();
dummy.m_TargetCret = existingTarget;
var searchMethod = typeof(TDummyObject).GetMethod("SearchTarget",
    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
    ?? throw new InvalidOperationException("private dummy SearchTarget method is missing");
searchMethod.Invoke(dummy, null);
Require(ReferenceEquals(dummy.m_TargetCret, existingTarget),
    "a valid empty target search should not throw or clear the current target");
var replacementTarget = new TBaseObject();
searchResult = replacementTarget;
searchMethod.Invoke(dummy, null);
Require(ReferenceEquals(dummy.m_TargetCret, replacementTarget) && dummy.SetTargetCount == 1,
    "found targets should pass through SetTargetCreat");
Console.WriteLine("Dummy map runtime adapter checks passed");
