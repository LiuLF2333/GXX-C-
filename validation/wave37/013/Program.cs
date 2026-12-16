using System.Drawing;
using System.Threading;
using GameOfGeeM2.CSharp.M2Engine.ClientPathFinding;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var host = new FirstLookupBlockingHost();
var map = new TLegendMap(host);
map.Find(0, 0, 99, 99);
Task canceledFind = map.PendingFind ?? throw new InvalidOperationException("Find did not retain its task.");
Check(host.Entered.Wait(TimeSpan.FromSeconds(5)), "The active search did not enter collision lookup.");

TPathMap baseReference = map;
Task stop = Task.Run(baseReference.Stop);
Check(SpinWait.SpinUntil(() => !map.StartFind, TimeSpan.FromSeconds(5)),
    "Stop through TPathMap did not signal the active LegendMap search.");
host.Release.Set();
await stop.WaitAsync(TimeSpan.FromSeconds(10));
try
{
    await canceledFind.WaitAsync(TimeSpan.FromSeconds(10));
    throw new InvalidOperationException("Stop through TPathMap did not cancel the active find task.");
}
catch (OperationCanceledException)
{
}

Check(!map.StartFind && map.FindCount == 0 &&
      map.BeginX == -1 && map.BeginY == -1 && map.EndX == -1 && map.EndY == -1 &&
      map.FindX == -1 && map.FindY == -1 && map.PathPoisonIndex == 0 &&
      map.Path is null && map.RunPath is null && map.PathMapArray.Length == 0 &&
      map.PendingFind is null,
    "Stop through TPathMap must cancel the active task and reset all legend-map state.");

// A subsequent operation must be independent of the completed Stop and publish its own route.
map.Find(0, 0, 12, 8);
Task newerFind = map.PendingFind ?? throw new InvalidOperationException("The newer find task was not retained.");
Check(!ReferenceEquals(canceledFind, newerFind), "The newer find reused the canceled task.");
await newerFind.WaitAsync(TimeSpan.FromSeconds(10));
Check(!newerFind.IsCanceled && !map.StartFind && map.PendingFind == newerFind &&
      map.FindCount == 1 && map.FindX == 12 && map.FindY == 8 &&
      map.Path is { Length: > 1 } path && path[0] == new Point(0, 0) && path[^1] == new Point(12, 8),
    "The newer operation was disturbed by the earlier Stop or did not publish its route.");

Console.WriteLine("TLegendMap base-dispatch Stop cancellation, reset, and subsequent-operation checks passed.");

sealed class FirstLookupBlockingHost : IM2ClientPathfindingHost
{
    private int _firstLookup = 1;

    public ManualResetEventSlim Entered { get; } = new();
    public ManualResetEventSlim Release { get; } = new();
    public int MapWidth => 100;
    public int MapHeight => 100;
    public bool IsMounted => false;
    public bool HorseRun3GridEnabled => false;

    public bool NewCanWalk(int mapX, int mapY)
    {
        if (Interlocked.Exchange(ref _firstLookup, 0) == 1)
        {
            Entered.Set();
            if (!Release.Wait(TimeSpan.FromSeconds(10)))
                throw new TimeoutException("The test did not release the blocked search.");
        }
        return true;
    }

    public bool NewCanWalkIgnoringMonsters(int mapX, int mapY) => NewCanWalk(mapX, mapY);
}
