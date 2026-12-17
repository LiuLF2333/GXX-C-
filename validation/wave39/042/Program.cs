using System.Drawing;
using System.Threading;
using GameOfGeeM2.CSharp.M2Engine.ClientPathFinding;

internal static class Program
{
    private static async Task<int> Main()
    {
        CheckDelphiSourceAnchors();
        CheckDefaultsAndDirectionOrder();
        CheckCostOrderingAndDiagonals();
        CheckObstaclesAndEndpoints();
        CheckUnboundedNodeExpansion();
        await CheckFindQueueAndCancellationAsync().ConfigureAwait(false);
        Console.WriteLine("Wave 39 / 042 PathFindClient parity checks passed.");
        return 0;
    }

    private static void CheckDelphiSourceAnchors()
    {
        string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "PathFindClient.pas"));
        Check(source.Contains("SetLength(FData, Length(FData) + 30)", StringComparison.Ordinal),
            "Delphi TWave grows dynamically by 30 without a fixed node ceiling");
        Check(source.Contains("for D := 0 to 7 do", StringComparison.Ordinal),
            "Delphi TestNeighbours visits directions 0 through 7 in order");
        Check(source.Contains("if ((Direction and 1) = 1) and (Result > 0) then", StringComparison.Ordinal) &&
              source.Contains("Result := Result + (Result shr 1)", StringComparison.Ordinal),
            "Delphi adds half the orthogonal cost on odd diagonal directions");
        Check(source.Contains("Result[nY1, nX1].Distance := 0", StringComparison.Ordinal),
            "Delphi seeds the start cell without querying its walkability");
        Check(source.Contains("LegendMap.FindPath(FStartX, FStartY, FStopX, FStopY);", StringComparison.Ordinal),
            "Delphi Find worker calls the four-argument FindPath overload with PathSpace default 0");
    }

    private static void CheckDefaultsAndDirectionOrder()
    {
        var map = new TPathMap { Width = 5, Height = 5 };
        Check(map.ScopeValue == 120, "TPathMap default ScopeValue is 120");

        var calls = new List<(int X, int Y, int Direction, int PathWidth)>();
        map.GetCostFunc = (x, y, direction, pathWidth) =>
        {
            calls.Add((x, y, direction, pathWidth));
            return 4;
        };
        map.FindPath(2, 2, 2, 2);

        (int X, int Y, int Direction)[] expectedCalls =
        [
            (2, 1, 0), (3, 1, 1), (3, 2, 2), (3, 3, 3),
            (2, 3, 4), (1, 3, 5), (1, 2, 6), (1, 1, 7)
        ];
        Check(calls.Count == expectedCalls.Length,
            "equal start and destination still expands neighbours once");
        for (int index = 0; index < expectedCalls.Length; index++)
        {
            var expected = expectedCalls[index];
            var actual = calls[index];
            Check(actual.X == expected.X && actual.Y == expected.Y &&
                  actual.Direction == expected.Direction && actual.PathWidth == 0,
                $"direction order fixture mismatch at index {index}: {actual}");
        }

        Point[]? singleton = map.Path;
        Check(singleton is { Length: 1 } && singleton[0] == new Point(2, 2),
            "equal start and destination produces the source singleton route");
        Check(map.RunPath is null or { Length: 0 },
            "singleton RunPath has no points");
    }

    private static void CheckCostOrderingAndDiagonals()
    {
        var tiedMap = new TLegendMap(new GridHost(5, 3));
        tiedMap.FindPath(0, 0, 4, 2);
        Point[] tiedExpected =
        [
            new(0, 0), new(1, 0), new(2, 0), new(3, 1), new(4, 2)
        ];
        CheckPath(tiedMap.Path, tiedExpected,
            "equal-cost weighted wave must preserve Delphi insertion order");
        Check(WeightedCost(tiedExpected) == 20,
            "fixture mixes orthogonal 4 and diagonal 6 costs for a total of 20");
        Check(tiedMap.FindCount == 1 && tiedMap.FindX == 4 && tiedMap.FindY == 2,
            "synchronous FindPath publishes source counters and target coordinates");

        var cornerHost = new GridHost(3, 3, (x, y) => (x == 1 && y == 0) || (x == 0 && y == 1));
        var cornerMap = new TLegendMap(cornerHost);
        cornerMap.FindPath(0, 0, 1, 1);
        CheckPath(cornerMap.Path, [new(0, 0), new(1, 1)],
            "Delphi permits a diagonal move when both orthogonal corner cells are blocked");
        var cornerCells = cornerMap.PathMapArray;
        Check(cornerCells[1, 1].Distance == 1 && cornerCells[1, 1].Direction == 3,
            "down-right is direction 3 and records one path-map step");

        var monsterHost = new GridHost(3, 1, (x, _) => x == 1, (_, _) => false);
        var monsterMap = new TLegendMap(monsterHost);
        monsterMap.FindPath(0, 0, 2, 0);
        Check(monsterMap.Path is null,
            "normal collision mode treats a monster-occupied cell as blocked");
        monsterMap.FindPath(0, 0, 2, 0, excludeMonster: true);
        CheckPath(monsterMap.Path, [new(0, 0), new(1, 0), new(2, 0)],
            "excludeMonster selects the host's monster-excluding walkability callback");
    }

    private static void CheckObstaclesAndEndpoints()
    {
        var wallMap = new TLegendMap(new GridHost(5, 5, (x, y) => x == 2 && y is >= 1 and <= 4));
        wallMap.FindPath(1, 1, 4, 4);
        Point[] wallExpected =
        [
            new(1, 1), new(2, 0), new(3, 1), new(4, 2), new(4, 3), new(4, 4)
        ];
        CheckPath(wallMap.Path, wallExpected,
            "weighted search routes through the open top gap around a blocked column");
        Check(WeightedCost(wallExpected) == 26,
            "wall detour weighted cost fixture remains 26");
        Point[] wallPath = RequirePath(wallMap.Path, "wall route exists");
        Check(wallPath.All(point => !(point.X == 2 && point.Y is >= 1 and <= 4)),
            "no returned point crosses the blocked column");

        var blockedTargetMap = new TLegendMap(new GridHost(3, 3, (x, y) => x == 2 && y == 2));
        blockedTargetMap.FindPath(0, 0, 2, 2);
        Check(blockedTargetMap.Path is null && blockedTargetMap.RunPath is null,
            "blocked destination has no route");
        Check(blockedTargetMap.PathMapArray[2, 2].Distance == -1,
            "blocked destination remains unvisited in the path map");

        var unreachableMap = new TLegendMap(new GridHost(3, 3, (x, _) => x == 1));
        unreachableMap.FindPath(0, 0, 2, 0);
        Check(unreachableMap.Path is null,
            "open destination behind a full wall is unreachable");
        Check(unreachableMap.PathMapArray[0, 0].Distance == 0 &&
              unreachableMap.PathMapArray[0, 2].Distance == -1,
            "unreachable search preserves the start distance and leaves the far side unvisited");

        var blockedStartMap = new TLegendMap(new GridHost(3, 1, (x, _) => x == 0));
        blockedStartMap.FindPath(0, 0, 2, 0);
        CheckPath(blockedStartMap.Path, [new(0, 0), new(1, 0), new(2, 0)],
            "Delphi seeds a blocked start cell at distance zero and may leave it");
        Check(blockedStartMap.PathMapArray[0, 0].Distance == 0,
            "blocked start cell retains source distance zero");

        var singletonMap = new TLegendMap(new GridHost(3, 3));
        singletonMap.FindPath(1, 1, 1, 1);
        CheckPath(singletonMap.Path, [new(1, 1)],
            "equal start and destination returns one point");
        Check(singletonMap.PathMapArray[1, 1].Distance == 0 &&
              singletonMap.RunPath is null or { Length: 0 },
            "singleton search map and run path follow source empty-route semantics");

        var boundsMap = new TLegendMap(new GridHost(3, 3));
        bool rejectedStart = false;
        try
        {
            boundsMap.FindPath(-1, 0, 2, 2);
        }
        catch (ArgumentOutOfRangeException)
        {
            rejectedStart = true;
        }
        Check(rejectedStart && boundsMap.Path is null && !boundsMap.StartFind,
            "managed facade safely rejects an out-of-map start coordinate");

        boundsMap.FindPath(0, 0, 3, 0);
        Check(boundsMap.Path is null && boundsMap.FindX == 3 &&
              boundsMap.PathMapArray.GetLength(1) == 3,
            "destination immediately beyond the map returns no route");

        boundsMap.FindPath(0, 0, 2, 2);
        Point[] boundsPath = RequirePath(boundsMap.Path, "map remains usable after invalid endpoints");
        Check(boundsPath[0] == new Point(0, 0) && boundsPath[^1] == new Point(2, 2),
            "subsequent bounded search publishes its endpoints");
    }

    private static void CheckUnboundedNodeExpansion()
    {
        const int width = 2025;
        var map = new TLegendMap(new GridHost(width, 1, (x, _) => x == width - 1));
        map.ScopeValue = 8;
        map.FindPath(0, 0, width - 1, 0);

        var cells = map.PathMapArray;
        Check(map.Path is null && cells.GetLength(0) == 1 && cells.GetLength(1) == width,
            "commented-out scope cropping cannot shrink the client path map");

        int reached = 0;
        for (int x = 0; x < width; x++)
        {
            if (cells[0, x].Distance >= 0)
                reached++;
        }
        Check(reached == width - 1,
            "client wave expands 2024 reachable nodes without an artificial cap");
        Check(cells[0, width - 2].Distance == width - 2 &&
              cells[0, width - 1].Distance == -1,
            "full one-dimensional corridor reaches its final open cell");
    }

    private static async Task CheckFindQueueAndCancellationAsync()
    {
        var pathSpaceMap = new TLegendMap(new GridHost(4, 2));
        pathSpaceMap.PathWidth = 7;
        pathSpaceMap.Find(0, 0, 3, 1);
        Task pathSpaceTask = pathSpaceMap.PendingFind ??
            throw new InvalidOperationException("FAILED: Find did not publish a task");
        await pathSpaceTask.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
        Check(pathSpaceMap.PathWidth == 0,
            "Find uses the Delphi worker overload's default PathSpace of zero");

        using (var queueHost = new BlockingGridHost(12, 8))
        {
            var queueMap = new TLegendMap(queueHost);
            queueMap.Find(0, 0, 11, 7);
            Task first = queueMap.PendingFind ??
                throw new InvalidOperationException("FAILED: Find did not publish its first task");
            Check(queueHost.Entered.Wait(TimeSpan.FromSeconds(5)),
                "first queued Find did not enter host lookup");

            Task secondSubmission = Task.Run(() => queueMap.Find(0, 0, 10, 6));
            bool returnedWhileBlocked;
            Task? second = null;
            try
            {
                returnedWhileBlocked = secondSubmission.Wait(TimeSpan.FromSeconds(3));
                if (returnedWhileBlocked)
                    second = queueMap.PendingFind;
            }
            finally
            {
                queueHost.Release();
            }

            await secondSubmission.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            await first.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            second ??= queueMap.PendingFind;
            Check(returnedWhileBlocked,
                "Find must return while an earlier search owns the operation gate");
            Check(second is not null && !ReferenceEquals(first, second),
                "a queued Find publishes its own pending task");
            await second!.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);

            Point[] finalPath = RequirePath(queueMap.Path, "queued searches complete");
            Check(finalPath[0] == new Point(0, 0) && finalPath[^1] == new Point(10, 6),
                "second queued search becomes the published route after the first finishes");
            Check(queueMap.FindCount == 2 && queueMap.PendingFind == second &&
                  queueMap.PathWidth == 0,
                "queued Find operations preserve source counters and default PathSpace");
        }

        using (var cancelHost = new BlockingGridHost(10, 6))
        {
            var cancelMap = new TLegendMap(cancelHost);
            Task active = cancelMap.FindPathAsync(0, 0, 9, 5);
            Check(cancelHost.Entered.Wait(TimeSpan.FromSeconds(5)),
                "active search did not enter host lookup");

            using var queuedCancellation = new CancellationTokenSource();
            Task queued = cancelMap.FindPathAsync(0, 0, 4, 4,
                cancellationToken: queuedCancellation.Token);
            queuedCancellation.Cancel();
            Check(cancelMap.StartFind,
                "canceling a queued token must not stop the active shared search");

            cancelHost.Release();
            await active.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            await ExpectCanceledAsync(queued, "canceled queued search reports cancellation");

            Point[] activePath = RequirePath(cancelMap.Path, "active search keeps its published route");
            Check(activePath[0] == new Point(0, 0) && activePath[^1] == new Point(9, 5) &&
                  cancelMap.FindCount == 1,
                "canceling a queued search leaves the active owner's route intact");
        }

        using (var stopHost = new BlockingGridHost(11, 7))
        {
            var stopMap = new TLegendMap(stopHost);
            stopMap.Find(0, 0, 10, 6);
            Task first = stopMap.PendingFind ??
                throw new InvalidOperationException("FAILED: stopped Find did not publish its first task");
            Check(stopHost.Entered.Wait(TimeSpan.FromSeconds(5)),
                "stopped search did not enter host lookup");

            Task secondSubmission = Task.Run(() => stopMap.Find(0, 0, 8, 5));
            bool returnedWhileBlocked = secondSubmission.Wait(TimeSpan.FromSeconds(3));
            Task? second = returnedWhileBlocked ? stopMap.PendingFind : null;

            Task stop = Task.Run(stopMap.Stop);
            try
            {
                Check(SpinWait.SpinUntil(() => !stopMap.StartFind, TimeSpan.FromSeconds(5)),
                    "Stop did not publish cooperative cancellation to the active search");
            }
            finally
            {
                stopHost.Release();
            }

            await stop.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            await secondSubmission.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            await ExpectCanceledAsync(first, "Stop cancels the active Find task");
            Check(returnedWhileBlocked && second is not null,
                "queued Find returned promptly before Stop completed");
            await ExpectCanceledAsync(second!, "Stop cancels queued Find tasks");

            Check(!stopMap.StartFind && stopMap.FindCount == 0 &&
                  stopMap.BeginX == -1 && stopMap.BeginY == -1 &&
                  stopMap.EndX == -1 && stopMap.EndY == -1 &&
                  stopMap.FindX == -1 && stopMap.FindY == -1 &&
                  stopMap.Path is null && stopMap.RunPath is null &&
                  stopMap.PathMapArray.Length == 0 && stopMap.PendingFind is null,
                "Stop resets source-visible state and clears PendingFind");

            stopMap.Find(0, 0, 8, 5);
            Task next = stopMap.PendingFind ??
                throw new InvalidOperationException("FAILED: Find after Stop did not publish a task");
            await next.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            Point[] nextPath = RequirePath(stopMap.Path, "Find after Stop publishes a route");
            Check(nextPath[0] == new Point(0, 0) && nextPath[^1] == new Point(8, 5) &&
                  stopMap.FindCount == 1 && stopMap.PendingFind == next,
                "a later Find is independent of a prior Stop");
        }
    }

    private static int WeightedCost(IReadOnlyList<Point> path)
    {
        int cost = 0;
        for (int index = 1; index < path.Count; index++)
        {
            int dx = Math.Abs(path[index].X - path[index - 1].X);
            int dy = Math.Abs(path[index].Y - path[index - 1].Y);
            Check(dx <= 1 && dy <= 1 && (dx != 0 || dy != 0),
                $"path step {index} is not adjacent");
            cost += dx == 1 && dy == 1 ? 6 : 4;
        }
        return cost;
    }

    private static async Task ExpectCanceledAsync(Task task, string message)
    {
        try
        {
            await task.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        throw new InvalidOperationException("FAILED: " + message);
    }

    private static Point[] RequirePath(Point[]? path, string message)
    {
        if (path is null)
            throw new InvalidOperationException("FAILED: " + message);
        return path;
    }

    private static void CheckPath(Point[]? actual, Point[] expected, string message)
    {
        Check(actual is not null && actual.SequenceEqual(expected), message);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("FAILED: " + message);
    }
}

internal class GridHost : IM2ClientPathfindingHost
{
    private readonly Func<int, int, bool>? _blocked;
    private readonly Func<int, int, bool>? _blockedIgnoringMonsters;

    public GridHost(int width, int height, Func<int, int, bool>? blocked = null,
        Func<int, int, bool>? blockedIgnoringMonsters = null)
    {
        MapWidth = width;
        MapHeight = height;
        _blocked = blocked;
        _blockedIgnoringMonsters = blockedIgnoringMonsters;
    }

    public int MapWidth { get; }
    public int MapHeight { get; }
    public bool IsMounted => false;
    public bool HorseRun3GridEnabled => false;

    public virtual bool NewCanWalk(int mapX, int mapY) =>
        _blocked?.Invoke(mapX, mapY) != true;

    public virtual bool NewCanWalkIgnoringMonsters(int mapX, int mapY) =>
        _blockedIgnoringMonsters is null
            ? NewCanWalk(mapX, mapY)
            : _blockedIgnoringMonsters(mapX, mapY) != true;
}

internal sealed class BlockingGridHost : GridHost, IDisposable
{
    private int _blockFirstLookup = 1;

    public BlockingGridHost(int width, int height) : base(width, height)
    {
    }

    public ManualResetEventSlim Entered { get; } = new(false);
    public ManualResetEventSlim ReleaseGate { get; } = new(false);

    public override bool NewCanWalk(int mapX, int mapY)
    {
        if (Interlocked.Exchange(ref _blockFirstLookup, 0) == 1)
        {
            Entered.Set();
            if (!ReleaseGate.Wait(TimeSpan.FromSeconds(10)))
                throw new TimeoutException("The validation host was not released.");
        }
        return true;
    }

    public void Release() => ReleaseGate.Set();

    public void Dispose()
    {
        Entered.Dispose();
        ReleaseGate.Dispose();
    }
}
