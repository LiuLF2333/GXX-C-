using System;
using System.Collections.Generic;
using System.Drawing;

namespace GameOfGeeM2.CSharp.M2Engine.HeroPathFinding;

/// <summary>A cell in the reverse path map. Distance is -1 until the cell is reached.</summary>
public struct PathMapCell
{
    public int Distance;
    public int Direction;
}

/// <summary>Minimal environment contract needed by the hero pathfinder.</summary>
public interface IHeroPathEnvironment
{
    int Width { get; }
    int Height { get; }
    bool CanWalkEx(int x, int y, bool pathFlag);
    bool CanWalkEx(IHeroPathActor actor, int x, int y, bool allowRun);
}

/// <summary>Actor properties consulted by the original safe-zone and GM movement rules.</summary>
public interface IHeroPathActor
{
    int Permission { get; }
    bool InSafeZone { get; }
}

/// <summary>Runtime movement options corresponding to the original global configuration.</summary>
public sealed class HeroPathSettings
{
    public bool DisableHumanRun { get; init; }
    public bool GmRunAll { get; init; }
    public bool SafeAreaLimited { get; init; }
}

/// <summary>
/// Shared wave-search implementation. Coordinates in returned paths are map coordinates;
/// the path includes the start and destination unless Run is requested.
/// </summary>
public class TPathMap
{
    private readonly record struct WaveNode(int X, int Y, int Cost, int Direction);

    public PathMapCell[,]? PathMapArray { get; protected set; }
    public int Height { get; protected set; }
    public int Width { get; protected set; }
    public Func<TPathMap, int, int, int, bool, int>? GetCostFunc { get; set; }
    public Rectangle ClientRect { get; protected set; }
    public int ScopeValue { get; set; } = 24 * 4;
    public volatile bool StartFind;

    public TPathMap() { }

    public void GetClientRect() => ClientRect = new Rectangle(0, 0, Width, Height);

    public int MapX(int x) => x + ClientRect.Left;
    public int MapY(int y) => y + ClientRect.Top;
    public int LoaclX(int x) => x - ClientRect.Left;
    public int LoaclY(int y) => y - ClientRect.Top;

    private static int DirToDX(int direction) => (direction & 7) switch
    {
        0 or 4 => 0,
        1 or 2 or 3 => 1,
        _ => -1
    };

    private static int DirToDY(int direction) => (direction & 7) switch
    {
        2 or 6 => 0,
        3 or 4 or 5 => 1,
        _ => -1
    };

    /// <summary>
    /// Reconstructs a route from a previously built map. As in the Delphi unit, this consumes
    /// and clears PathMapArray. An unreachable or out-of-range target returns null.
    /// </summary>
    public Point[]? FindPathOnMap(int x, int y, bool run)
    {
        var map = PathMapArray;
        if (map is null)
            return null;

        var localX = LoaclX(x);
        var localY = LoaclY(y);
        if ((uint)localX >= (uint)ClientRect.Width || (uint)localY >= (uint)ClientRect.Height ||
            localY >= map.GetLength(0) || localX >= map.GetLength(1) || map[localY, localX].Distance < 0)
        {
            PathMapArray = null;
            return null;
        }

        var distance = map[localY, localX].Distance;
        var result = new Point[distance + 1];
        var count = 0;
        while (map[localY, localX].Distance > 0)
        {
            if (count >= result.Length * 2 || !StartFind)
                break;
            result[map[localY, localX].Distance] = new Point(localX, localY);
            var direction = map[localY, localX].Direction;
            localX -= DirToDX(direction);
            localY -= DirToDY(direction);
            count++;
            if ((uint)localX >= (uint)map.GetLength(1) || (uint)localY >= (uint)map.GetLength(0))
            {
                PathMapArray = null;
                return null;
            }
        }

        PathMapArray = null;
        if (!StartFind)
            return null;

        result[0] = new Point(localX, localY);
        for (var i = 0; i < result.Length; i++)
            result[i] = new Point(MapX(result[i].X), MapY(result[i].Y));

        var path = run ? WalkToRun(result) : result;
        return StartFind ? path : null;
    }

    /// <summary>Removes intermediate walk cells that can be covered by one run step.</summary>
    public Point[]? WalkToRun(Point[]? path)
    {
        static int GetNextDirection(int sx, int sy, int dx, int dy)
        {
            var flagX = sx < dx ? 1 : sx == dx ? 0 : -1;
            if (Math.Abs(sy - dy) > 2 && sx >= dx - 1 && sx <= dx + 1)
                flagX = 0;

            var flagY = sy < dy ? 1 : sy == dy ? 0 : -1;
            if (Math.Abs(sx - dx) > 2 && sy > dy - 1 && sy <= dy + 1)
                flagY = 0;

            if (flagX == 0 && flagY == -1) return 0;
            if (flagX == 1 && flagY == -1) return 1;
            if (flagX == 1 && flagY == 0) return 2;
            if (flagX == 1 && flagY == 1) return 3;
            if (flagX == 0 && flagY == 1) return 4;
            if (flagX == -1 && flagY == 1) return 5;
            if (flagX == -1 && flagY == 0) return 6;
            if (flagX == -1 && flagY == -1) return 7;
            return 4;
        }

        if (path is { Length: > 1 })
        {
            var walkPath = (Point[])path.Clone();
            var step = 0;
            var i = 0;
            while (true)
            {
                if (!StartFind || i >= walkPath.Length)
                    break;
                if (step >= 2)
                {
                    var dir1 = GetNextDirection(walkPath[i - 2].X, walkPath[i - 2].Y,
                        walkPath[i - 1].X, walkPath[i - 1].Y);
                    var dir2 = GetNextDirection(walkPath[i - 1].X, walkPath[i - 1].Y,
                        walkPath[i].X, walkPath[i].Y);
                    if (dir1 == dir2)
                    {
                        walkPath[i - 1] = new Point(-1, -1);
                        step = 0;
                    }
                    else
                    {
                        i--;
                        step = 0;
                        continue;
                    }
                }
                step++;
                i++;
            }

            var compressed = new List<Point>(walkPath.Length - 1);
            for (i = 1; i < walkPath.Length; i++)
                if (walkPath[i].X != -1 && walkPath[i].Y != -1)
                    compressed.Add(walkPath[i]);
            return compressed.ToArray();
        }

        if (path is { Length: > 0 })
        {
            var result = new Point[path.Length - 1];
            Array.Copy(path, 1, result, 0, result.Length);
            return result;
        }
        return null;
    }

    /// <summary>
    /// Source-compatible base cost. The Delphi implementation declares GetCostFunc but returns
    /// zero here without invoking it; subclasses supply the actual traversability rules.
    /// </summary>
    protected virtual int GetCost(int x, int y, int direction, bool flag) => 0;

    protected PathMapCell[,]? FillPathMap(int x1, int y1, int x2, int y2, bool flag)
    {
        GetClientRect();
        if (Width <= 0 || Height <= 0)
            return null;

        var localX1 = LoaclX(x1);
        var localY1 = LoaclY(y1);
        var localX2 = x2 < 0 ? x2 : LoaclX(x2);
        var localY2 = y2 < 0 ? y2 : LoaclY(y2);

        if (x2 >= 0 && y2 >= 0 &&
            (Math.Abs((long)localX1 - localX2) > Width || Math.Abs((long)localY1 - localY2) > Height))
            return null;
        if ((uint)localX1 >= (uint)Width || (uint)localY1 >= (uint)Height)
            return null;

        var map = new PathMapCell[Height, Width];
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
                map[y, x].Distance = -1;

        map[localY1, localX1].Distance = 0;
        var oldWave = new List<WaveNode>();
        var newWave = new List<WaveNode>();
        oldWave.Add(new WaveNode(localX1, localY1, 0, 0));

        void TestNeighbours(WaveNode from)
        {
            for (var d = 0; d <= 7; d++)
            {
                var x = from.X + DirToDX(d);
                var y = from.Y + DirToDY(d);
                var cost = GetCost(x, y, d, flag);
                if (cost >= 0 && (uint)x < (uint)Width && (uint)y < (uint)Height && map[y, x].Distance < 0)
                    newWave.Add(new WaveNode(x, y, cost, d));
            }
        }

        TestNeighbours(oldWave[0]);
        var finished = localX1 == localX2 && localY1 == localY2;
        var outerCount = 0;
        while (!finished)
        {
            if (++outerCount >= 2000 || !StartFind)
                break;

            (oldWave, newWave) = (newWave, oldWave);
            newWave.Clear();
            if (oldWave.Count == 0)
                break;

            var minCost = int.MaxValue;
            foreach (var node in oldWave)
                if (node.Cost < minCost)
                    minCost = node.Cost;

            var loopCount = 0;
            for (var index = 0; index < oldWave.Count; index++)
            {
                if (++loopCount >= 2000 || !StartFind)
                    break;

                var node = oldWave[index];
                var remaining = node.Cost - minCost;
                if (remaining > 0)
                {
                    newWave.Add(node with { Cost = remaining });
                    continue;
                }

                if (map[node.Y, node.X].Distance >= 0)
                    continue;

                var previousX = node.X - DirToDX(node.Direction);
                var previousY = node.Y - DirToDY(node.Direction);
                if ((uint)previousX >= (uint)Width || (uint)previousY >= (uint)Height || map[previousY, previousX].Distance < 0)
                    continue;

                map[node.Y, node.X].Distance = map[previousY, previousX].Distance + 1;
                map[node.Y, node.X].Direction = node.Direction;
                finished = node.X == localX2 && node.Y == localY2;
                if (finished)
                    break;
                TestNeighbours(node);
            }
        }
        return map;
    }
}

/// <summary>
/// Hero-aware pathfinder. Environment, actor, and global options are supplied through narrow
/// interfaces so this unit can be integrated without VCL or Delphi engine types.
/// </summary>
public sealed class TFindPath : TPathMap, IDisposable
{
    private readonly object _gate = new();
    private readonly object _cancelGate = new();
    private readonly HeroPathSettings _settings;
    private long _cancelVersion;
    private int _stopInProgress;

    public IHeroPathEnvironment? Envir { get; set; }
    public IHeroPathActor? BaseObject { get; set; }
    public string Title { get; set; } = string.Empty;
    public int BeginX { get; private set; } = -1;
    public int BeginY { get; private set; } = -1;
    public int EndX { get; private set; } = -1;
    public int EndY { get; private set; } = -1;

    public TFindPath(HeroPathSettings? settings = null) => _settings = settings ?? new HeroPathSettings();

    public void Stop()
    {
        // Publish cancellation before waiting for the search lock so an active
        // search can observe Stop. The small cancel gate closes the window where
        // a queued search could otherwise set StartFind back to true first.
        lock (_cancelGate)
        {
            _cancelVersion++;
            _stopInProgress++;
            StartFind = false;
        }
        try
        {
            lock (_gate)
            {
                StartFind = false;
                BeginX = BeginY = EndX = EndY = -1;
                PathMapArray = null;
            }
        }
        finally
        {
            lock (_cancelGate)
                _stopInProgress--;
        }
    }

    public Point[]? FindPath(int stopX, int stopY, bool run, bool flag)
    {
        long cancelVersion = CaptureCancelVersion();
        lock (_gate)
        {
            if (!TryBeginOperation(cancelVersion, startFind: false))
                return null;
            EndX = stopX;
            EndY = stopY;
            return FindPathOnMap(stopX, stopY, run);
        }
    }

    public Point[]? FindPath(IHeroPathEnvironment? environment, int startX, int startY,
        int stopX, int stopY, bool run, bool flag)
    {
        if (environment is null)
            return null;

        long cancelVersion = CaptureCancelVersion();
        lock (_gate)
        {
            if (!TryBeginOperation(cancelVersion, startFind: true))
                return null;

            Envir = environment;
            Width = environment.Width;
            Height = environment.Height;
            BeginX = startX;
            BeginY = startY;
            EndX = stopX;
            EndY = stopY;
            PathMapArray = FillPathMap(startX, startY, stopX, stopY, flag);
            return FindPathOnMap(stopX, stopY, run);
        }
    }

    public bool FindPath(IHeroPathEnvironment? environment, int startX, int startY,
        int stopX, int stopY, bool flag)
    {
        var path = FindPath(environment, startX, startY, stopX, stopY, run: false, flag);
        return path is { Length: > 0 };
    }

    public void SetStartPos(int startX, int startY)
    {
        long cancelVersion = CaptureCancelVersion();
        lock (_gate)
        {
            if (!TryBeginOperation(cancelVersion, startFind: false))
                return;
            BeginX = startX;
            BeginY = startY;
            PathMapArray = FillPathMap(startX, startY, -1, -1, flag: false);
        }
    }

    private long CaptureCancelVersion()
    {
        lock (_cancelGate)
            return _cancelVersion;
    }

    private bool TryBeginOperation(long cancelVersion, bool startFind)
    {
        lock (_cancelGate)
        {
            if (_stopInProgress != 0 || cancelVersion != _cancelVersion)
                return false;
            if (startFind)
                StartFind = true;
            return true;
        }
    }

    protected override int GetCost(int x, int y, int direction, bool flag)
    {
        var environment = Envir;
        if (environment is null || (uint)x >= (uint)ClientRect.Width || (uint)y >= (uint)ClientRect.Height)
            return -1;

        var mapX = MapX(x);
        var mapY = MapY(y);
        bool canWalk;
        if (flag)
        {
            canWalk = environment.CanWalkEx(mapX, mapY, flag);
        }
        else
        {
            var actor = BaseObject;
            if (actor is null)
                return -1;
            var allowRun = _settings.DisableHumanRun || (actor.Permission > 9 && _settings.GmRunAll);
            canWalk = environment.CanWalkEx(actor, mapX, mapY, allowRun) ||
                      (_settings.SafeAreaLimited && actor.InSafeZone);
        }

        if (!canWalk)
            return -1;
        var cost = 4;
        if (((direction & 7) & 1) == 1)
            cost += cost >> 1;
        return cost;
    }

    public void Dispose() => Stop();
}
