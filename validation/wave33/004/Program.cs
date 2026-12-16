using System.Drawing;
using System.Threading;
using GameOfGeeM2.CSharp.M2Engine.ClientPathFinding;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var host = new BlockingHost();
var map = new TLegendMap(host);
Task active = map.FindPathAsync(0, 0, 99, 99);
Check(host.Entered.Wait(TimeSpan.FromSeconds(5)), "The first path search did not enter collision lookup.");

using var queuedCancellation = new CancellationTokenSource();
Task queued = map.FindPathAsync(0, 0, 20, 20, cancellationToken: queuedCancellation.Token);
queuedCancellation.Cancel();
Check(map.StartFind,
    "Canceling a queued search must not call Stop on the search that currently owns the shared core.");

host.Release.Set();
await active.WaitAsync(TimeSpan.FromSeconds(10));
try
{
    await queued.WaitAsync(TimeSpan.FromSeconds(10));
    throw new InvalidOperationException("The queued search was expected to be canceled.");
}
catch (OperationCanceledException)
{
}

Check(map.Path is { Length: > 1 } path && path[0] == new Point(0, 0) && path[^1] == new Point(99, 99),
    "The active owner's completed route must remain published after the queued request is canceled.");

var dispatchHost = new BlockingHost();
var dispatchMap = new TLegendMap(dispatchHost);
dispatchMap.Find(0, 0, 99, 99);
Check(dispatchHost.Entered.Wait(TimeSpan.FromSeconds(5)), "The base-dispatch path search did not enter collision lookup.");
Task dispatchFind = dispatchMap.PendingFind ?? throw new InvalidOperationException("Find did not retain its active task.");
TPathMap baseReference = dispatchMap;
Task dispatchStop = Task.Run(baseReference.Stop);
try
{
    Check(SpinWait.SpinUntil(() => !dispatchMap.StartFind, TimeSpan.FromSeconds(5)),
        "Stop through a base reference did not signal the active search.");
}
finally
{
    dispatchHost.Release.Set();
}
await dispatchStop.WaitAsync(TimeSpan.FromSeconds(10));
try
{
    await dispatchFind.WaitAsync(TimeSpan.FromSeconds(10));
    throw new InvalidOperationException("Stop through a base reference did not cancel the active task.");
}
catch (OperationCanceledException)
{
}
Check(dispatchMap.FindCount == 0 && dispatchMap.BeginX == -1 && dispatchMap.EndX == -1 &&
      dispatchMap.Path is null && dispatchMap.PendingFind is null,
    "Stop through a base reference must clear all legend-map state");

var sharedLegendMap = new GameOfGeeM2.CSharp.ClientHge.LegendMap((_, _) => true, (_, _) => true)
{
    Width = 10,
    Height = 10
};
sharedLegendMap.FindPath(0, 0, 9, 9);
GameOfGeeM2.CSharp.ClientHge.PathMap sharedBaseReference = sharedLegendMap;
sharedBaseReference.Stop();
Check(sharedLegendMap.FindCount == 0 && sharedLegendMap.BeginX == -1 && sharedLegendMap.EndX == -1 &&
      sharedLegendMap.Path is null && sharedLegendMap.PathMapArray.Length == 0,
    "Client-HGE LegendMap cleanup must dispatch through a PathMap reference");
Console.WriteLine("PathFindClient queued-cancellation isolation checks passed.");

sealed class BlockingHost : IM2ClientPathfindingHost
{
    private int _first = 1;
    public ManualResetEventSlim Entered { get; } = new();
    public ManualResetEventSlim Release { get; } = new();
    public int MapWidth => 100;
    public int MapHeight => 100;
    public bool IsMounted => false;
    public bool HorseRun3GridEnabled => false;

    public bool NewCanWalk(int mapX, int mapY)
    {
        if (Interlocked.Exchange(ref _first, 0) == 1)
        {
            Entered.Set();
            if (!Release.Wait(TimeSpan.FromSeconds(10)))
                throw new TimeoutException("The test did not release the active search.");
        }
        return true;
    }

    public bool NewCanWalkIgnoringMonsters(int mapX, int mapY) => NewCanWalk(mapX, mapY);
}
