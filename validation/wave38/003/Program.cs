using System.Drawing;
using System.Threading;
using GameOfGeeM2.CSharp.M2Engine.HeroPathFinding;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var actor = new HeroActor(Permission: 0, InSafeZone: false);
var environment = new OpenEnvironment(5, 5);
using (var pathfinder = new TFindPath())
{
    pathfinder.BaseObject = actor;

    Point[]? singleton = pathfinder.FindPath(environment, 2, 2, 2, 2, run: false, flag: false);
    Check(singleton is { Length: 1 } && singleton[0] == new Point(2, 2),
        "equal start and destination returns the source singleton route");

    Point[]? runSingleton = pathfinder.FindPath(environment, 2, 2, 2, 2, run: true, flag: false);
    Check(runSingleton is { Length: 0 },
        "run compaction of a singleton route returns an empty route");

    Check(pathfinder.FindPath(environment, -1, 2, 2, 2, run: false, flag: false) is null,
        "negative start is rejected without indexing the map");
    Check(pathfinder.FindPath(environment, 2, 2, 5, 2, run: false, flag: false) is null,
        "destination immediately beyond the map returns no route");
    Check(pathfinder.FindPath(environment, 2, 2, 2, 2, run: false, flag: false) is { Length: 1 },
        "an invalid query leaves the next search usable");
    Check(pathfinder.FindPath(2, 2, run: false, flag: false) is null,
        "route reconstruction consumes the path map");
}

var blockingEnvironment = new FirstCostBlockingEnvironment(8, 8);
using (var pathfinder = new TFindPath())
{
    pathfinder.BaseObject = actor;
    Task<Point[]?> search = Task.Run(() => pathfinder.FindPath(
        blockingEnvironment, 1, 1, 6, 6, run: false, flag: false));
    Check(blockingEnvironment.Entered.Wait(TimeSpan.FromSeconds(5)),
        "the active search did not enter the fake collision host");

    using var queuedStarted = new ManualResetEventSlim();
    Task<Point[]?> queuedSearch = Task.Run(() =>
    {
        queuedStarted.Set();
        return pathfinder.FindPath(
            blockingEnvironment, 1, 1, 6, 6, run: false, flag: false);
    });
    Check(queuedStarted.Wait(TimeSpan.FromSeconds(5)),
        "the second search task did not start");
    // Give the second caller time to read the cancellation generation and
    // block behind the active search's state lock.
    Thread.Sleep(100);

    Task stop = Task.Run(pathfinder.Stop);
    bool cancellationPublished = SpinWait.SpinUntil(
        () => !pathfinder.StartFind, TimeSpan.FromSeconds(5));
    bool cleanupWaitedForSearchLock = !stop.Wait(TimeSpan.FromMilliseconds(100));

    // Always release and observe both workers before asserting to avoid leaving a
    // blocked test process behind when a regression changes Stop's ordering.
    blockingEnvironment.Release.Set();
    Point[]? canceledPath = await search.WaitAsync(TimeSpan.FromSeconds(10));
    Point[]? queuedPath = await queuedSearch.WaitAsync(TimeSpan.FromSeconds(10));
    await stop.WaitAsync(TimeSpan.FromSeconds(10));

    Check(cancellationPublished,
        "Stop must publish StartFind=false while the search still owns the state lock");
    Check(cleanupWaitedForSearchLock,
        "Stop must defer destructive state cleanup until the in-flight search releases the lock");
    Check(canceledPath is null,
        "the search observes Stop's cancellation and does not publish a route");
    Check(queuedPath is null,
        "a search queued before Stop must not start after Stop publishes cancellation");
    Check(!pathfinder.StartFind && pathfinder.BeginX == -1 && pathfinder.BeginY == -1 &&
          pathfinder.EndX == -1 && pathfinder.EndY == -1 &&
          pathfinder.FindPath(6, 6, run: false, flag: false) is null,
        "Stop clears coordinates and the completed search leaves no reusable path map");
}

Console.WriteLine("PathFind_Hero cancellation, bounds, singleton, and map-consumption checks passed.");

sealed record HeroActor(int Permission, bool InSafeZone) : IHeroPathActor;

class OpenEnvironment(int width, int height) : IHeroPathEnvironment
{
    public int Width { get; } = width;
    public int Height { get; } = height;

    public virtual bool CanWalkEx(int x, int y, bool pathFlag) => true;
    public virtual bool CanWalkEx(IHeroPathActor actor, int x, int y, bool allowRun) => true;
}

sealed class FirstCostBlockingEnvironment(int width, int height) : OpenEnvironment(width, height)
{
    private int _firstCall = 1;
    public ManualResetEventSlim Entered { get; } = new();
    public ManualResetEventSlim Release { get; } = new();

    public override bool CanWalkEx(IHeroPathActor actor, int x, int y, bool allowRun)
    {
        if (Interlocked.Exchange(ref _firstCall, 0) == 1)
        {
            Entered.Set();
            if (!Release.Wait(TimeSpan.FromSeconds(10)))
                throw new TimeoutException("The test did not release the blocked collision lookup.");
        }
        return true;
    }
}
