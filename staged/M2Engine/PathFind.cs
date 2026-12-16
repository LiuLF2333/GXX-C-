using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>A map coordinate. Paths include their start and destination unless Run is requested.</summary>
public readonly record struct PathPoint(int X, int Y);

public struct PathMapCell
{
    public int Distance;
    public int Direction;
}

public readonly record struct PathWaveCell(int X, int Y, int Cost, int Direction);

public enum PathActorKind
{
    Other,
    Hero,
    Player
}

/// <summary>The actor facts used by the legacy walkability policy.</summary>
public sealed record PathActor(
    PathActorKind Kind,
    bool IsDummy = false,
    bool InSafeZone = false,
    int Permission = 0);

/// <summary>
/// Replaces TEnvirnoment and its VCL/game globals. Implement these methods using the
/// migrated map collision and occupancy rules; no walkability behavior is guessed here.
/// </summary>
public interface IPathEnvironment
{
    int Width { get; }
    int Height { get; }
    bool CanWalkEx2(PathActor? actor, int x, int y, bool flag);
    bool CanWalkEx(PathActor? actor, int x, int y, bool disableRun);
}

/// <summary>Configuration values read by TFindPath.GetCost in the Delphi implementation.</summary>
public sealed record PathFindOptions(
    bool DisableHeroRun = false,
    bool HeroSafeAreaLimited = false,
    bool DisableDummyRun = false,
    bool DummySafeAreaLimited = false,
    bool DisableHumanRun = false,
    bool GmRunAll = false,
    bool SafeAreaLimited = false);

/// <summary>Optional equivalent of UnitPath.TGetCostFunc for standalone custom maps.</summary>
public delegate int PathCostFunction(TPathMap sender, int x, int y, int direction, bool flag);

/// <summary>
/// A weighted eight-direction path map. The wave/minimum-cost expansion, direction
/// numbering, 4/6 straight/diagonal costs, early-stop limits, parent reconstruction,
/// and walk-to-run point coalescing follow GameOfGeeM2's Delphi PathFind unit.
/// Instances hold mutable search state and must not be searched concurrently.
/// </summary>
public class TPathMap
{
    private const int Infinity = int.MaxValue;
    private readonly object _stateLock = new();

    public PathMapCell[,]? PathMapArray { get; protected set; }
    public int Height { get; set; }
    public int Width { get; set; }
    public PathCostFunction? GetCostFunc { get; set; }
    public int ScopeValue { get; set; }
    public volatile bool StartFind;
    public int PathWidth { get; set; }

    /// <summary>Current local search rectangle represented as (left,top,width,height).</summary>
    public (int Left, int Top, int Width, int Height) ClientRect { get; private set; }

    public TPathMap()
    {
        ScopeValue = 24 * 4;
    }

    public virtual void GetClientRect() => ClientRect = (0, 0, Width, Height);

    public int MapX(int x) => x + ClientRect.Left;
    public int MapY(int y) => y + ClientRect.Top;
    public int LoaclX(int x) => x - ClientRect.Left;
    public int LoaclY(int y) => y - ClientRect.Top;

    // Delphi direction grid: 7 0 1 / 6 X 2 / 5 4 3.
    protected static int DirToDX(int direction) => direction switch
    {
        0 or 4 => 0,
        >= 1 and <= 3 => 1,
        _ => -1
    };

    protected static int DirToDY(int direction) => direction switch
    {
        2 or 6 => 0,
        >= 3 and <= 5 => 1,
        _ => -1
    };

    public PathPoint[]? FindPathOnMap(int x, int y, bool run = false)
    {
        lock (_stateLock)
        {
            var map = PathMapArray;
            if (map is null)
                return null;

            int localX = LoaclX(x), localY = LoaclY(y);
            if (!Inside(map, localX, localY) || map[localY, localX].Distance < 0)
            {
                PathMapArray = null;
                return null;
            }

            int length = map[localY, localX].Distance + 1;
            var path = new PathPoint[length];
            int count = 0;
            while (map[localY, localX].Distance > 0)
            {
                if (count >= length * 2 || !StartFind)
                    break;

                int distance = map[localY, localX].Distance;
                path[distance] = new PathPoint(localX, localY);
                int direction = map[localY, localX].Direction;
                localX -= DirToDX(direction);
                localY -= DirToDY(direction);
                count++;
            }

            PathMapArray = null;
            path[0] = new PathPoint(localX, localY);
            for (int i = 0; i < path.Length; i++)
                path[i] = new PathPoint(MapX(path[i].X), MapY(path[i].Y));

            return run ? WalkToRun(path) : path;
        }
    }

    public PathPoint[]? WalkToRun(PathPoint[]? path)
    {
        if (path is { Length: > 1 })
        {
            var walkPath = (PathPoint[])path.Clone();
            int step = 0, i = 0;
            while (true)
            {
                if (!StartFind || i >= walkPath.Length)
                    break;

                if (step >= 2)
                {
                    int d1 = GetNextDirection(walkPath[i - 2], walkPath[i - 1]);
                    int d2 = GetNextDirection(walkPath[i - 1], walkPath[i]);
                    if (d1 == d2)
                    {
                        walkPath[i - 1] = new PathPoint(-1, -1);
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

            var result = new List<PathPoint>(walkPath.Length - 1);
            for (i = 1; i < walkPath.Length; i++)
            {
                if (walkPath[i].X != -1 && walkPath[i].Y != -1)
                    result.Add(walkPath[i]);
            }
            return result.ToArray();
        }

        if (path is { Length: > 0 })
        {
            var result = new PathPoint[path.Length - 1];
            Array.Copy(path, 1, result, 0, result.Length);
            return result;
        }
        return null;
    }

    private static int GetNextDirection(PathPoint start, PathPoint end)
    {
        int flagX = Math.Sign(end.X - start.X);
        if (Math.Abs(start.Y - end.Y) > 2 && start.X >= end.X - 1 && start.X <= end.X + 1)
            flagX = 0;

        int flagY = Math.Sign(end.Y - start.Y);
        if (Math.Abs(start.X - end.X) > 2 && start.Y > end.Y - 1 && start.Y <= end.Y + 1)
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

    protected virtual int GetCost(int x, int y, int direction, bool flag) =>
        GetCostFunc?.Invoke(this, x, y, direction & 7, flag) ?? 0;

    protected PathMapCell[,]? FillPathMap(int x1, int y1, int x2, int y2, bool flag, bool minRange)
    {
        GetClientRect();
        int rows = ClientRect.Height, columns = ClientRect.Width;
        if (rows <= 0 || columns <= 0)
            return null;

        int startX = LoaclX(x1), startY = LoaclY(y1);
        int targetX = LoaclX(x2), targetY = LoaclY(y2);
        if (x2 < 0) targetX = x2;
        if (y2 < 0) targetY = y2;

        var map = new PathMapCell[rows, columns];
        for (int row = 0; row < rows; row++)
            for (int col = 0; col < columns; col++)
                map[row, col].Distance = -1;

        if (!Inside(map, startX, startY))
            return map;

        bool hasTarget = x2 >= 0 && y2 >= 0;
        if (hasTarget && (!Inside(map, targetX, targetY) ||
            Math.Abs(startX - targetX) > columns || Math.Abs(startY - targetY) > rows))
            return map;

        var oldWave = new SearchWave();
        var newWave = new SearchWave();
        map[startY, startX].Distance = 0;
        oldWave.Add(new PathWaveCell(startX, startY, 0, 0));

        void TestNeighbours(PathWaveCell cell)
        {
            for (int direction = 0; direction <= 7; direction++)
            {
                int nx = cell.X + DirToDX(direction);
                int ny = cell.Y + DirToDY(direction);
                int cost = GetCost(nx, ny, direction, flag);
                if (cost >= 0 && Inside(map, nx, ny) && map[ny, nx].Distance < 0)
                    newWave.Add(new PathWaveCell(nx, ny, cost, direction));
            }
        }

        TestNeighbours(oldWave.Item);
        bool finished = hasTarget && startX == targetX && startY == targetY;
        int waveCount = 0;
        while (!finished && StartFind)
        {
            waveCount++;
            if (waveCount >= (minRange ? 100 : 2000))
                break;

            (oldWave, newWave) = (newWave, oldWave);
            newWave.Clear();
            if (!StartFind || !oldWave.Start())
                break;

            int loopCount = 0;
            do
            {
                loopCount++;
                if (loopCount >= (minRange ? 300 : 2000) || !StartFind)
                    break;

                PathWaveCell cell = oldWave.Item;
                cell = cell with { Cost = cell.Cost - oldWave.MinCost };
                if (cell.Cost > 0)
                {
                    newWave.Add(cell);
                }
                else
                {
                    if (map[cell.Y, cell.X].Distance >= 0)
                        continue;

                    int previousX = cell.X - DirToDX(cell.Direction);
                    int previousY = cell.Y - DirToDY(cell.Direction);
                    // All enqueued cells have an in-bounds predecessor, the start for direction 0.
                    int previousDistance = Inside(map, previousX, previousY) ? map[previousY, previousX].Distance : -1;
                    map[cell.Y, cell.X].Distance = previousDistance + 1;
                    map[cell.Y, cell.X].Direction = cell.Direction;
                    finished = hasTarget && cell.X == targetX && cell.Y == targetY;
                    if (finished)
                        break;
                    TestNeighbours(cell);
                }
            } while (oldWave.Next());
        }
        return map;
    }

    private static bool Inside(PathMapCell[,] map, int x, int y) => y >= 0 && y < map.GetLength(0) && x >= 0 && x < map.GetLength(1);

    private sealed class SearchWave
    {
        private readonly List<PathWaveCell> _data = new(30);
        private int _position;
        public int MinCost { get; private set; } = Infinity;
        public PathWaveCell Item => _data[_position];
        public void Add(PathWaveCell cell)
        {
            _data.Add(cell);
            if (cell.Cost < MinCost) MinCost = cell.Cost;
        }
        public void Clear()
        {
            _data.Clear();
            _position = 0;
            MinCost = Infinity;
        }
        public bool Start()
        {
            _position = 0;
            return _data.Count > 0;
        }
        public bool Next() => ++_position < _data.Count;
    }
}

/// <summary>
/// Game-aware TFindPath port. Environment collision checks and the original global
/// run/safe-area options are injected so the path algorithm remains independent from
/// unmigrated Delphi classes (TEnvirnoment, TBaseObject, TPlayObject, and M2Share).
/// </summary>
public sealed class TFindPath : TPathMap, IDisposable
{
    private IPathEnvironment? _environment;
    private PathActor? _actor;
    private PathFindOptions _options = new();

    public string Title { get; set; } = string.Empty;
    public int BeginX { get; private set; } = -1;
    public int BeginY { get; private set; } = -1;
    public int EndX { get; private set; } = -1;
    public int EndY { get; private set; } = -1;
    public IPathEnvironment? Envir { get => _environment; set => _environment = value; }
    public PathActor? BaseObject { get => _actor; set => _actor = value; }
    public PathFindOptions Options { get => _options; set => _options = value ?? new PathFindOptions(); }

    public void Stop()
    {
        lock (this)
        {
            StartFind = false;
            BeginX = BeginY = EndX = EndY = -1;
            PathMapArray = null;
        }
    }

    public PathPoint[]? FindPath1(IPathEnvironment? environment, int startX, int startY, int stopX, int stopY, bool run, bool flag, bool minRange = true)
    {
        lock (this)
        {
            if (environment is null)
                return null;
            _environment = environment;
            Width = environment.Width;
            Height = environment.Height;
            BeginX = startX;
            BeginY = startY;
            EndX = stopX;
            EndY = stopY;
            StartFind = true;
            PathMapArray = FillPathMap(startX, startY, stopX, stopY, flag, minRange);
            return FindPathOnMap(stopX, stopY, run);
        }
    }

    /// <summary>Reconstructs a path from a map previously filled by SetStartPos.</summary>
    public PathPoint[]? FindPath2(int stopX, int stopY, bool run, bool flag, bool minRange = true)
    {
        lock (this)
        {
            EndX = stopX;
            EndY = stopY;
            return FindPathOnMap(stopX, stopY, run);
        }
    }

    public bool FindPath3(IPathEnvironment? environment, int startX, int startY, int stopX, int stopY, bool flag, bool minRange = true)
    {
        var path = FindPath1(environment, startX, startY, stopX, stopY, false, flag, minRange);
        return path is { Length: > 0 };
    }

    public void SetStartPos(int startX, int startY)
    {
        lock (this)
        {
            BeginX = startX;
            BeginY = startY;
            PathMapArray = FillPathMap(startX, startY, -1, -1, false, false);
        }
    }

    protected override int GetCost(int x, int y, int direction, bool flag)
    {
        var environment = _environment;
        if (environment is null || x < 0 || x >= ClientRect.Width || y < 0 || y >= ClientRect.Height)
            return -1;

        direction &= 7;
        int mapX = MapX(x), mapY = MapY(y);
        bool walkable;
        if (flag)
        {
            walkable = environment.CanWalkEx2(_actor, mapX, mapY, flag);
        }
        else if (_actor?.Kind == PathActorKind.Hero)
        {
            walkable = environment.CanWalkEx(_actor, mapX, mapY, _options.DisableHeroRun) ||
                       (_options.HeroSafeAreaLimited && _actor.InSafeZone);
        }
        else if (_actor is { Kind: PathActorKind.Player, IsDummy: true })
        {
            walkable = environment.CanWalkEx(_actor, mapX, mapY, _options.DisableDummyRun) ||
                       (_options.DummySafeAreaLimited && _actor.InSafeZone);
        }
        else if (_actor?.Kind == PathActorKind.Player)
        {
            walkable = environment.CanWalkEx(_actor, mapX, mapY,
                           _options.DisableHumanRun || (_actor.Permission > 9 && _options.GmRunAll)) ||
                       (_options.SafeAreaLimited && _actor.InSafeZone);
        }
        else
        {
            walkable = environment.CanWalkEx(_actor, mapX, mapY, false);
        }

        if (!walkable)
            return -1;

        int cost = 4;
        if ((direction & 1) == 1)
            cost += cost >> 1;
        return cost;
    }

    public void Dispose() => Stop();
}
