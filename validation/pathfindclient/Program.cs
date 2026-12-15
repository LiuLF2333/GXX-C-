using GameOfGeeM2.CSharp.M2Engine.ClientPathFinding;
using System.Threading;

var map = new TLegendMap(new Host());
map.FindPath(1, 1, 5, 5);
if (map.Path is null || map.Path.Length < 2 || map.Path[0] != new System.Drawing.Point(1, 1) || map.Path[^1] != new System.Drawing.Point(5, 5))
    throw new InvalidOperationException("Expected a route connecting the requested endpoints.");
if (map.Path.Any(p => p.X == 3 && p.Y is >= 1 and <= 5))
    throw new InvalidOperationException("Path incorrectly crosses the blocked column.");
map.Stop();
if (map.FindCount != 0 || map.BeginX != -1 || map.PathMapArray.Length != 0)
    throw new InvalidOperationException("Stop did not reset source-visible map state.");

var activeHost = new BlockingHost();
var activeMap = new TLegendMap(activeHost);
activeMap.Find(0, 0, 99, 99);
if (!activeHost.Entered.Wait(TimeSpan.FromSeconds(5)))
    throw new InvalidOperationException("The asynchronous path search did not start.");
var activeFind = activeMap.PendingFind ?? throw new InvalidOperationException("Find did not retain its active task.");
var stop = Task.Run(activeMap.Stop);
try
{
    if (!SpinWait.SpinUntil(() => !activeMap.StartFind, TimeSpan.FromSeconds(5)))
        throw new InvalidOperationException("Stop did not cancel the active cooperative search.");
}
finally
{
    activeHost.Release.Set();
}
await stop;
try
{
    await activeFind;
    throw new InvalidOperationException("The stopped search completed as if it were still active.");
}
catch (OperationCanceledException)
{
}
if (activeMap.FindCount != 0 || activeMap.Path is not null || activeMap.PathMapArray.Length != 0)
    throw new InvalidOperationException("Canceled search republished state after Stop.");
Console.WriteLine("PathFindClient smoke checks passed.");

sealed class Host : IM2ClientPathfindingHost
{
    public int MapWidth => 7;
    public int MapHeight => 7;
    public bool IsMounted => false;
    public bool HorseRun3GridEnabled => false;
    public bool NewCanWalk(int x, int y) => !(x == 3 && y is >= 1 and <= 5);
    public bool NewCanWalkIgnoringMonsters(int x, int y) => NewCanWalk(x, y);
}

sealed class BlockingHost : IM2ClientPathfindingHost
{
    private int _first = 1;
    public ManualResetEventSlim Entered { get; } = new();
    public ManualResetEventSlim Release { get; } = new();
    public int MapWidth => 100;
    public int MapHeight => 100;
    public bool IsMounted => false;
    public bool HorseRun3GridEnabled => false;
    public bool NewCanWalk(int x, int y)
    {
        if (Interlocked.Exchange(ref _first, 0) == 1)
        {
            Entered.Set();
            Release.Wait(TimeSpan.FromSeconds(10));
        }
        return true;
    }
    public bool NewCanWalkIgnoringMonsters(int x, int y) => NewCanWalk(x, y);
}
