using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

object mapA = new();
object mapB = new();

// The target is one tile behind the master's facing direction; protected mode uses
// the explicit protect coordinates instead.
Check(HeroFollowPolicy.PositionBehindMaster(new HeroFollowMaster
{
    MapIdentity = mapA, MapName = "A", X = 10, Y = 20, Direction = 2
}) == new HeroFollowPoint(9, 20), "right-facing master target is behind to the west");

var noMove = State(mapA, 1, 1, 1000, mode: 0, hasTarget: false);
noMove.LoggedOut = true;
var noMoveHost = new FakeRuntime();
Check(!HeroFollowPolicy.Execute(noMove, noMoveHost) && noMoveHost.Calls.Count == 0,
    "logged-out hero exits before resolving master or touching runtime");

var sleepNoMove = State(mapA, 1, 1, 0, mode: 2, hasTarget: false);
sleepNoMove.NoMoveOnSleep = true;
var sleepNoMoveHost = new FakeRuntime();
Check(!HeroFollowPolicy.Execute(sleepNoMove, sleepNoMoveHost) && sleepNoMoveHost.Calls.Count == 0,
    "sleep no-move configuration short-circuits before dereferencing a missing master");

// Sleep mode transfers only if the owner map differs and movement is allowed.
var sleeping = State(mapB, 4, 5, 1000, mode: 2, hasTarget: true);
sleeping.NoMoveOnSleep = false;
sleeping.Master = Master(mapA, 15, 15, direction: 4);
var sleepHost = new FakeRuntime { BackPoint = new(15, 16) };
sleepHost.Walkable.Add(new(14, 15));
sleepHost.NextPoints[0] = new(14, 15);
Check(HeroFollowPolicy.Execute(sleeping, sleepHost), "sleep hero transfers to owner map");
Check(sleepHost.Calls.SequenceEqual(new[] { "back", "walk:15,16", "next:0", "walk:14,15", "delete", "space:A:14,15:1", "reset" }),
    "sleep map transfer preserves landing search and side-effect order");
Check(sleeping.TargetX == 14 && sleeping.TargetY == 15 && sleeping.MovePointIndex == 1 &&
      sleeping.MovePoints[0] == new HeroFollowPoint(14, 15) && sleeping.LastDirection == 6 && sleeping.LastMovementDirection == 7,
    "transfer target and movement history");

var sleepBlocked = State(mapB, 1, 1, 0, mode: 2, hasTarget: false);
sleepBlocked.Master = Master(mapA, 7, 8, direction: 0);
var blockedHost = new FakeRuntime { BackPoint = new(7, 9) };
blockedHost.NextPoints[0] = new(7, 8);
blockedHost.NextPoints[1] = new(8, 8);
blockedHost.Walkable.Add(new(8, 8));
Check(HeroFollowPolicy.Execute(sleepBlocked, blockedHost), "blocked landing selects next walkable candidate");
Check(blockedHost.Calls.Contains("next:0") && blockedHost.Calls.Contains("next:1") &&
      !blockedHost.Calls.Contains("next:2") && sleepBlocked.TargetX == 8 && sleepBlocked.TargetY == 8,
    "landing search checks candidates in increasing direction order and stops at first open tile");

var allBlocked = State(mapB, 2, 3, 10, mode: 2, hasTarget: false);
allBlocked.Master = Master(mapA, 30, 31, direction: 0);
var blockedAllHost = new FakeRuntime { BackPoint = new(30, 32) };
blockedAllHost.NextPoints[0] = new(29, 32);
blockedAllHost.NextPoints[2] = new(30, 31);
Check(HeroFollowPolicy.Execute(allBlocked, blockedAllHost), "no path still transfers using last valid GetNextPosition result");
Check(allBlocked.TargetX == 30 && allBlocked.TargetY == 31 &&
      blockedAllHost.Calls.Contains("next:7"), "all-blocked fallback retains final enumerated candidate");

// If transfer path throws after target cleanup, the method catches it, logs code 6,
// returns the current result, and does not record the ring/reset that follow SpaceMove.
var throwsAtMove = State(mapB, 8, 9, 100, mode: 0, hasTarget: false);
throwsAtMove.Master = Master(mapA, 40, 41, direction: 2);
throwsAtMove.FollowMasterWithDifferentScreen = true;
var moveThrowHost = new FakeRuntime { BackPoint = new(39, 41), ThrowOnSpaceMove = true };
Check(!HeroFollowPolicy.Execute(throwsAtMove, moveThrowHost) && moveThrowHost.LoggedErrors.SequenceEqual(new[] { 6 }),
    "space-move exception logs exact error code and returns prior result");
Check(moveThrowHost.Calls.TakeLast(2).SequenceEqual(new[] { "delete", "space:A:39,41:1" }) &&
      throwsAtMove.MovePointIndex == 0 && !moveThrowHost.Calls.Contains("reset"),
    "exception preserves source side-effect prefix");

// On the same map, target exactly at the 20-tile boundary requests the forced transfer;
// 19 tiles does not. The threshold is >= and is evaluated against behind-master target.
var range19 = State(mapA, 0, 0, 100, mode: 0, hasTarget: false);
range19.Master = Master(mapA, 20, 0, direction: 2); // target=(19,0)
var range19Host = new FakeRuntime { BackPoint = new(19, 1) };
range19Host.RouteResult = false;
Check(!HeroFollowPolicy.Execute(range19, range19Host) && !range19Host.Calls.Any(c => c.StartsWith("space:", StringComparison.Ordinal)),
    "19-tile behind-target distance does not transfer");

var range20 = State(mapA, 0, 0, 100, mode: 0, hasTarget: false);
range20.Master = Master(mapA, 21, 0, direction: 2); // target=(20,0)
var range20Host = new FakeRuntime { BackPoint = new(20, 1) };
Check(HeroFollowPolicy.Execute(range20, range20Host) && range20Host.Calls.Any(c => c.StartsWith("space:A:", StringComparison.Ordinal)),
    "20-tile behind-target distance triggers transfer");

// Protect status selects its explicit point rather than the owner-behind point.
var protectedHero = State(mapA, 0, 0, 100, mode: 1, hasTarget: true);
protectedHero.ProtectStatus = true;
protectedHero.ProtectTargetX = 4;
protectedHero.ProtectTargetY = 5;
protectedHero.Master = Master(mapA, 50, 50, direction: 2);
protectedHero.FollowMasterWithDifferentScreen = true;
var protectedHost = new FakeRuntime { RouteResult = false };
Check(!HeroFollowPolicy.Execute(protectedHero, protectedHost) && protectedHost.Calls.Contains("pickup-disabled"),
    "protected target with tracking enters pickup path without substituting master-facing target");

// Pickup order: ranged pickup first, then StartPickUpItem; successful ranged pickup
// clears MoveIndex and prevents subsequent pickup/movement service calls.
var pickupHero = State(mapA, 3, 3, 100, mode: 0, hasTarget: false);
pickupHero.Master = Master(mapA, 4, 3, direction: 2);
pickupHero.SelfAutoPickup = true;
pickupHero.SelfAutoPickupRange = 2;
pickupHero.SelfAutoPickAll = true;
pickupHero.SelfAutoPickPlayerDrop = false;
pickupHero.SelfAutoPickPlayerScatter = true;
pickupHero.SelfAutoPickScatterTime = 77;
pickupHero.MoveIndex = 4;
pickupHero.MovePathCount = 3;
var pickupHost = new FakeRuntime { RangePickupResult = true };
Check(!HeroFollowPolicy.Execute(pickupHero, pickupHost) && pickupHero.MoveIndex == -1 && pickupHero.MovePathCount == 0,
    "successful ranged pickup clears movement path and returns false");
Check(pickupHost.Calls.SequenceEqual(new[] { "pickup-disabled", "range:True:False:True:77" }),
    "ranged pickup occurs before generic pickup/movement");

// Non-self auto pickup uses the source's unconditional True/True/0 call.
var defaultPickup = State(mapA, 1, 1, 100, mode: 0, hasTarget: false);
defaultPickup.Master = Master(mapA, 2, 1, direction: 2);
defaultPickup.HeroPickupEnabled = true;
var defaultPickupHost = new FakeRuntime { StartPickupResult = true };
Check(!HeroFollowPolicy.Execute(defaultPickup, defaultPickupHost) &&
      defaultPickupHost.Calls.Contains("start:True:True:0"), "global pickup uses player drop/scatter with zero delay");

// A strict timer gate: elapsed == move time does not call routing; elapsed > does.
var timerHero = State(mapA, 0, 0, 50, mode: 1, hasTarget: true);
timerHero.Master = Master(mapA, 5, 5, direction: 2);
timerHero.MoveTimeTick = 100;
timerHero.TickCount = 150;
var timerHost = new FakeRuntime { RouteResult = true, MoveTime = 50 };
Check(!HeroFollowPolicy.Execute(timerHero, timerHost) && !timerHost.Calls.Contains("route"),
    "equal elapsed movement timer is not ready");
timerHero.TickCount = 151;
Check(HeroFollowPolicy.Execute(timerHero, timerHost) && timerHost.Calls.Contains("route"),
    "strictly greater elapsed timer executes route fallback");

// In-range target is set before path movement and chooses run only beyond one tile.
var routeHero = State(mapA, 1, 1, 1, mode: 1, hasTarget: true);
routeHero.Master = Master(mapA, 5, 5, direction: 2);
var routeHost = new FakeRuntime { RouteResult = true, RoutePoint = new(4, 4) };
Check(HeroFollowPolicy.Execute(routeHero, routeHost) &&
      routeHost.Calls.TakeLast(4).SequenceEqual(new[] { "route", "target:4,4", "run", "reset" }),
    "route result sets destination before choosing run");

// If routed destination is adjacent, source uses HeroGotoTargetXY instead.
routeHero = State(mapA, 1, 1, 1, mode: 1, hasTarget: true);
routeHero.Master = Master(mapA, 5, 5, direction: 2);
routeHost = new FakeRuntime { RouteResult = true, RoutePoint = new(2, 2) };
Check(HeroFollowPolicy.Execute(routeHero, routeHost) && routeHost.Calls.Contains("goto") && !routeHost.Calls.Contains("run"),
    "adjacent routed destination uses one-step goto");

// If the nested route finder fails, exactly-three range has a dedicated direction branch;
// larger separation enumerates candidate directions 0..7 until the first step succeeds.
var exactThree = State(mapA, 0, 0, 1, mode: 1, hasTarget: true);
exactThree.Master = Master(mapA, 3, 1, direction: 2);
var exactThreeHost = new FakeRuntime { RouteResult = false, StepAtDirection = 3 };
Check(HeroFollowPolicy.Execute(exactThree, exactThreeHost) && exactThree.LastDirection == 3 &&
      exactThreeHost.Calls.Contains("step:3"), "exact-three range uses direct direction and goto");

var farther = State(mapA, 0, 0, 1, mode: 1, hasTarget: true);
farther.Master = Master(mapA, 6, 0, direction: 2);
var fartherHost = new FakeRuntime { RouteResult = false, StepAtDirection = 4 };
Check(HeroFollowPolicy.Execute(farther, fartherHost) && farther.LastDirection == 4 &&
      fartherHost.Calls.SequenceEqual(new[] { "move-time", "route", "step:0", "step:1", "step:2", "step:3", "step:4", "target:1,1", "goto", "reset" }),
    "farther fallback tests directions in order and stops at first valid step");

// Unsigned Delphi tick subtraction wraps. Route callback exceptions are caught at error 512.
Check(HeroFollowPolicy.Elapsed(uint.MaxValue - 2, 3) == 6, "tick subtraction wraps as Cardinal");
var routeException = State(mapA, 0, 0, 1, mode: 1, hasTarget: true);
routeException.Master = Master(mapA, 5, 5, direction: 2);
var routeExceptionHost = new FakeRuntime { ThrowOnRoute = true };
Check(!HeroFollowPolicy.Execute(routeException, routeExceptionHost) &&
      routeExceptionHost.LoggedErrors.SequenceEqual(new[] { 512 }), "nested route exception is caught and logged with current code");

Console.WriteLine("HeroFollowPolicy order, boundaries, blocked tiles and exception checks passed.");

static HeroFollowState State(object map, int x, int y, uint elapsed, int mode, bool hasTarget)
{
    return new HeroFollowState
    {
        MapIdentity = map, X = x, Y = y, Direction = 7,
        TickCount = elapsed, MoveTimeTick = 0,
        AttackMode = mode, HasTarget = hasTarget, HasTargetMode = hasTarget,
        LastDirection = 6
    };
}

HeroFollowMaster Master(object map, int x, int y, byte direction) =>
    new() { MapIdentity = map, MapName = ReferenceEquals(map, mapA) ? "A" : "B", X = x, Y = y, Direction = direction };

sealed class FakeRuntime : IHeroFollowRuntime
{
    public List<string> Calls { get; } = new();
    public List<int> LoggedErrors { get; } = new();
    public HashSet<HeroFollowPoint> Walkable { get; } = new();
    public Dictionary<int, HeroFollowPoint> NextPoints { get; } = new();
    public HeroFollowPoint BackPoint { get; set; }
    public HeroFollowPoint RoutePoint { get; set; } = new(1, 1);
    public bool RouteResult { get; set; }
    public bool ThrowOnRoute { get; set; }
    public bool ThrowOnSpaceMove { get; set; }
    public bool RangePickupResult { get; set; }
    public bool StartPickupResult { get; set; }
    public int StepAtDirection { get; set; } = -1;
    public uint MoveTime { get; set; }

    public bool IsRangePickupDisabled(HeroFollowState hero) { Calls.Add("pickup-disabled"); return false; }
    public HeroFollowPoint GetMasterBackPosition(HeroFollowMaster master) { Calls.Add("back"); return BackPoint; }
    public bool CanWalk(object mapIdentity, HeroFollowPoint point, bool ignoreOccupants)
    { Calls.Add($"walk:{point.X},{point.Y}"); return Walkable.Contains(point); }
    public bool TryGetNextPosition(HeroFollowMaster master, int direction, out HeroFollowPoint point)
    {
        Calls.Add($"next:{direction}");
        return NextPoints.TryGetValue(direction, out point);
    }
    public void DeleteTarget(HeroFollowState hero) => Calls.Add("delete");
    public void SpaceMove(HeroFollowState hero, string mapName, HeroFollowPoint point, int range)
    {
        Calls.Add($"space:{mapName}:{point.X},{point.Y}:{range}");
        if (ThrowOnSpaceMove) throw new InvalidOperationException("move failure");
        hero.MapIdentity = hero.Master!.MapIdentity;
        hero.X = point.X;
        hero.Y = point.Y;
    }
    public void ResetTemporaryMoveStatus(HeroFollowState hero) => Calls.Add("reset");
    public bool PickRangeItem(HeroFollowState hero, bool pickAll, bool playerDrop, bool playerScatter, uint scatterTime)
    { Calls.Add($"range:{pickAll}:{playerDrop}:{playerScatter}:{scatterTime}"); return RangePickupResult; }
    public bool StartPickUpItem(HeroFollowState hero, bool playerDrop, bool playerScatter, uint scatterTime)
    { Calls.Add($"start:{playerDrop}:{playerScatter}:{scatterTime}"); return StartPickupResult; }
    public uint GetMoveTime(HeroFollowState hero) { Calls.Add("move-time"); return MoveTime; }
    public bool TryGotoMasterPath(HeroFollowState hero, ref HeroFollowPoint target)
    {
        Calls.Add("route");
        if (ThrowOnRoute) throw new InvalidOperationException("route failure");
        if (RouteResult) target = RoutePoint;
        return RouteResult;
    }
    public bool TryGetGotoStep(HeroFollowState hero, int direction, out HeroFollowPoint target)
    {
        Calls.Add($"step:{direction}");
        target = new HeroFollowPoint(hero.X + 1, hero.Y + 1);
        return direction == StepAtDirection;
    }
    public void SetTargetPosition(HeroFollowState hero, HeroFollowPoint target) => Calls.Add($"target:{target.X},{target.Y}");
    public void HeroRunToTarget(HeroFollowState hero) => Calls.Add("run");
    public void HeroGoToTarget(HeroFollowState hero) => Calls.Add("goto");
    public void LogFollowError(int errorCode) => LoggedErrors.Add(errorCode);
}
