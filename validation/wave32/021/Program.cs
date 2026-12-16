using GameOfGeeM2.CSharp.M2Engine;
using System.Threading;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

string sourcePath = Path.Combine(AppContext.BaseDirectory, "M2Engine.PathFind.pas");
string source = File.ReadAllText(sourcePath);
Check(source.Contains("if nX1 >= Length(Result) then", StringComparison.Ordinal) &&
      source.Contains("nY1 >= Length(Result[0])", StringComparison.Ordinal),
    "Delphi source contains the row/column-swapped start bounds guard");
Check(source.Contains("FCriticalSection.LockW(1)", StringComparison.Ordinal) &&
      source.Contains("FCriticalSection.LockW(2)", StringComparison.Ordinal) &&
      source.Contains("FCriticalSection.LockW(3)", StringComparison.Ordinal) &&
      source.Contains("FCriticalSection.LockW(5)", StringComparison.Ordinal),
    "Delphi protects FindPath2, FindPath1, Stop, and SetStartPos with one critical section when multithreading is active");

var map = new OpenPathMap();
PathPoint[]? wideRoute = map.Find(6, 3, 5, 1, 4, 1);
Check(wideRoute is { Length: 2 } && wideRoute[0] == new PathPoint(5, 1) &&
      wideRoute[1] == new PathPoint(4, 1),
    "wide non-square map accepts a valid start in the rightmost column");

PathPoint[]? tallRoute = map.Find(3, 6, 1, 5, 1, 4);
Check(tallRoute is { Length: 2 } && tallRoute[0] == new PathPoint(1, 5) &&
      tallRoute[1] == new PathPoint(1, 4),
    "tall non-square map accepts a valid start in the bottom row");

Check(map.Find(6, 3, -1, 0, 1, 0) is null &&
      map.Find(6, 3, 0, -1, 0, 0) is null &&
      map.Find(6, 3, 6, 0, 5, 0) is null &&
      map.Find(6, 3, 0, 3, 0, 2) is null,
    "invalid start coordinates return no route without indexing outside the map");
Check(map.Find(6, 3, 1, 1, 6, 1) is null,
    "out-of-map target returns no route");

var environment = new OpenEnvironment(6, 3);
using var finder = new TFindPath { StartFind = true };
finder.Envir = environment;
finder.Width = environment.Width;
finder.Height = environment.Height;
finder.SetStartPos(1, 1);
PathPoint[]? precomputedRoute = finder.FindPath2(4, 1, run: false, flag: false);
Check(precomputedRoute is { Length: 4 } && precomputedRoute[0] == new PathPoint(1, 1) &&
      precomputedRoute[^1] == new PathPoint(4, 1),
    "SetStartPos flood map can be reconstructed through FindPath2");

using var enteredCostCheck = new ManualResetEventSlim();
using var releaseCostCheck = new ManualResetEventSlim();
var blockingEnvironment = new BlockingEnvironment(6, 3, enteredCostCheck, releaseCostCheck);
using var concurrentFinder = new TFindPath();
Task<PathPoint[]?> searchTask = Task.Run(() =>
    concurrentFinder.FindPath1(blockingEnvironment, 1, 1, 4, 1, run: false, flag: false));
Check(enteredCostCheck.Wait(TimeSpan.FromSeconds(3)), "search entered the injected collision callback");
using var stopStarted = new ManualResetEventSlim();
Task stopTask = Task.Run(() =>
{
    stopStarted.Set();
    concurrentFinder.Stop();
});
Check(stopStarted.Wait(TimeSpan.FromSeconds(3)), "concurrent Stop worker started");
Check(!SpinWait.SpinUntil(() => stopTask.IsCompleted, TimeSpan.FromMilliseconds(150)),
    "Stop waits while FindPath1 owns the source-equivalent search lock");
releaseCostCheck.Set();
await Task.WhenAll(searchTask, stopTask);
Check(!concurrentFinder.StartFind && concurrentFinder.BeginX == -1 && concurrentFinder.EndX == -1,
    "Stop clears finder state after the in-flight search exits");

Console.WriteLine("M2Engine PathFind boundary and precomputed-map checks passed.");

sealed class OpenPathMap : TPathMap
{
    public PathPoint[]? Find(int width, int height, int startX, int startY, int targetX, int targetY)
    {
        Width = width;
        Height = height;
        StartFind = true;
        PathMapArray = FillPathMap(startX, startY, targetX, targetY, flag: false, minRange: true);
        return FindPathOnMap(targetX, targetY, run: false);
    }

    protected override int GetCost(int x, int y, int direction, bool flag) => 4;
}

sealed class OpenEnvironment(int width, int height) : IPathEnvironment
{
    public int Width { get; } = width;
    public int Height { get; } = height;
    public bool CanWalkEx2(PathActor? actor, int x, int y, bool flag) => true;
    public bool CanWalkEx(PathActor? actor, int x, int y, bool disableRun) => true;
}

sealed class BlockingEnvironment(
    int width,
    int height,
    ManualResetEventSlim entered,
    ManualResetEventSlim release) : IPathEnvironment
{
    private int _blockedOnce;
    public int Width { get; } = width;
    public int Height { get; } = height;
    public bool CanWalkEx2(PathActor? actor, int x, int y, bool flag) => true;
    public bool CanWalkEx(PathActor? actor, int x, int y, bool disableRun)
    {
        if (Interlocked.Exchange(ref _blockedOnce, 1) == 0)
        {
            entered.Set();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("The test did not release the collision callback.");
        }
        return true;
    }
}
