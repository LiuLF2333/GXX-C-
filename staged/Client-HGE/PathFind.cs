using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>Terrain categories used by client-side path maps.</summary>
public enum TerrainType
{
    Normal,
    Sand,
    Forest,
    Road,
    Obstacle,
    Path
}

public readonly record struct TerrainParameter(Color CellColor, string CellLabel, int MoveCost);

public static class TerrainParameters
{
    public static readonly IReadOnlyDictionary<TerrainType, TerrainParameter> All =
        new Dictionary<TerrainType, TerrainParameter>
        {
            [TerrainType.Normal] = new(Color.White, "平地", 4),
            [TerrainType.Sand] = new(Color.Olive, "沙地", 6),
            [TerrainType.Forest] = new(Color.Green, "树林", 10),
            [TerrainType.Road] = new(Color.Silver, "马路", 2),
            [TerrainType.Obstacle] = new(Color.Black, "障碍物", -1),
            [TerrainType.Path] = new(Color.Red, "路径", 0)
        };
}

public readonly record struct PathMapCell(int Distance, int Direction);

public readonly record struct TerrainCell(TerrainType TerrainType, bool OnPath);

/// <summary>
/// Cost-driven eight-direction path search. The callback receives local map coordinates,
/// direction (0..7), and requested clearance, and returns a non-negative movement cost
/// or a negative value for an impassable cell.
/// </summary>
public delegate int PathCost(int x, int y, int direction, int pathWidth);

/// <summary>
/// Port of the shared Delphi TPathMap wave algorithm. Path coordinates are returned in
/// map coordinates; Path contains start and destination, while RunPath omits the start
/// and collapses straight runs to their final point.
/// </summary>
public class PathMap
{
    private int _width;
    private int _height;
    private PathMapCell[,] _pathMap = new PathMapCell[0, 0];
    private Point[]? _path;
    private Point[]? _runPath;
    private volatile bool _fillPathMap;
    private volatile bool _findPathOnMap;
    private int _startFind;
    private bool _isRun3Grid;

    public PathMap()
    {
        ScopeValue = 120;
    }

    public int Width
    {
        get => _width;
        set
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            _width = value;
        }
    }

    public int Height
    {
        get => _height;
        set
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            _height = value;
        }
    }

    public int PathWidth { get; set; }
    public int ScopeValue { get; set; }
    public bool StartFind
    {
        get => Volatile.Read(ref _startFind) != 0;
        set => Volatile.Write(ref _startFind, value ? 1 : 0);
    }
    public bool IsRun3Grid => _isRun3Grid;
    public Point[]? Path { get => _path; set => _path = value; }
    public Point[]? RunPath { get => _runPath; set => _runPath = value; }
    public PathMapCell[,] PathMapArray { get => _pathMap; set => _pathMap = value ?? new PathMapCell[0, 0]; }

    /// <summary>Optional custom movement-cost callback used by generic path maps.</summary>
    public PathCost? GetCostFunc { get; set; }

    /// <summary>Injects the legacy rider/config state used by WalkToRun.</summary>
    public bool HorsePresent { get; set; }
    public bool HorseRun3Grid { get; set; }

    public Rectangle ClientRect { get; private set; }

    public int MapX(int x) => x + ClientRect.Left;
    public int MapY(int y) => y + ClientRect.Top;
    public int LocalX(int x) => x - ClientRect.Left;
    public int LocalY(int y) => y - ClientRect.Top;

    public void GetClientRect(int x1, int y1, int x2, int y2)
    {
        // The original client's scope-cropping block is commented out, so the map is full-size.
        ClientRect = new Rectangle(0, 0, Width, Height);
    }

    public void FindPathOnMap(int x, int y)
    {
        var localX = LocalX(x);
        var localY = LocalY(y);
        if (!InBounds(localX, localY))
        {
            StartFind = false;
            return;
        }

        if (_pathMap.Length == 0 || _pathMap[localY, localX].Distance < 0)
        {
            StartFind = false;
            return;
        }

        _findPathOnMap = true;
        try
        {
            var distance = _pathMap[localY, localX].Distance;
            var points = new Point[distance + 1];
            while (_pathMap[localY, localX].Distance > 0)
            {
                if (!StartFind) break;
                points[_pathMap[localY, localX].Distance] = new Point(localX, localY);
                var direction = _pathMap[localY, localX].Direction;
                localX -= DirectionDx(direction);
                localY -= DirectionDy(direction);
                if (!InBounds(localX, localY))
                    throw new InvalidOperationException("Path predecessor escaped the search map.");
            }

            points[0] = new Point(localX, localY);
            for (var i = 0; i < points.Length; i++)
                points[i] = new Point(MapX(points[i].X), MapY(points[i].Y));
            _path = points;
            WalkToRun();
        }
        finally
        {
            _findPathOnMap = false;
            StartFind = false;
        }
    }

    /// <summary>Builds a weighted-wave map from start, then reconstructs the route to end.</summary>
    public virtual void FindPath(int startX, int startY, int endX, int endY, int pathWidth = 0)
    {
        while (_fillPathMap || _findPathOnMap) Thread.Sleep(1);
        _path = null;
        _runPath = null;
        PathWidth = pathWidth;
        StartFind = true;
        try
        {
            _pathMap = FillPathMap(startX, startY, endX, endY);
            if (StartFind) FindPathOnMap(endX, endY);
        }
        catch
        {
            StartFind = false;
            _path = null;
            _runPath = null;
            throw;
        }
    }

    /// <summary>Runs a search on a worker task. Concurrent searches on this instance serialize.</summary>
    public Task FindPathAsync(int startX, int startY, int endX, int endY, int pathWidth = 0,
        CancellationToken cancellationToken = default) => Task.Run(() =>
    {
        cancellationToken.ThrowIfCancellationRequested();
        FindPath(startX, startY, endX, endY, pathWidth);
    }, cancellationToken);

    public virtual void Stop()
    {
        _path = null;
        _runPath = null;
        StartFind = false;
    }

    protected virtual int GetCost(int x, int y, int direction)
    {
        direction &= 7;
        if (!InBounds(x, y)) return -1;
        return GetCostFunc?.Invoke(x, y, direction, PathWidth) ?? -1;
    }

    protected PathMapCell[,] FillPathMap(int x1, int y1, int x2, int y2)
    {
        _fillPathMap = true;
        try
        {
            GetClientRect(x1, y1, x2, y2);
            var startX = LocalX(x1);
            var startY = LocalY(y1);
            var endX = LocalX(x2);
            var endY = LocalY(y2);
            if (x2 < 0) endX = x2;
            if (y2 < 0) endY = y2;

            if (!InBounds(startX, startY))
                throw new ArgumentOutOfRangeException(nameof(x1), "Start point is outside the map.");

            var cells = new PathMapCell[ClientRect.Height, ClientRect.Width];
            for (var y = 0; y < cells.GetLength(0); y++)
            {
                if (!StartFind) return cells;
                for (var x = 0; x < cells.GetLength(1); x++)
                {
                    if (!StartFind) return cells;
                    cells[y, x] = new PathMapCell(-1, 0);
                }
            }

            var oldWave = new Wave();
            var newWave = new Wave();
            cells[startY, startX] = new PathMapCell(0, 0);
            oldWave.Add(startX, startY, 0, 0);
            TestNeighbours();

            var finished = startX == endX && startY == endY;
            while (!finished && StartFind)
            {
                (oldWave, newWave) = (newWave, oldWave);
                newWave.Clear();
                if (!oldWave.Start()) break;

                do
                {
                    if (!StartFind) break;
                    var item = oldWave.Item;
                    item.Cost -= oldWave.MinCost;
                    if (item.Cost > 0)
                    {
                        newWave.Add(item.X, item.Y, item.Cost, item.Direction);
                    }
                    else
                    {
                        if (cells[item.Y, item.X].Distance >= 0) continue;
                        var parentX = item.X - DirectionDx(item.Direction);
                        var parentY = item.Y - DirectionDy(item.Direction);
                        if (!InBounds(parentX, parentY)) continue;
                        cells[item.Y, item.X] = new PathMapCell(cells[parentY, parentX].Distance + 1,
                            item.Direction);
                        finished = item.X == endX && item.Y == endY;
                        if (finished) break;
                        TestNeighbours();
                    }
                } while (oldWave.Next());
            }

            return cells;

            void TestNeighbours()
            {
                for (var direction = 0; direction <= 7; direction++)
                {
                    var x = oldWave.Item.X + DirectionDx(direction);
                    var y = oldWave.Item.Y + DirectionDy(direction);
                    var cost = GetCost(x, y, direction);
                    if (cost >= 0 && cells[y, x].Distance < 0)
                        newWave.Add(x, y, cost, direction);
                }
            }
        }
        finally
        {
            _fillPathMap = false;
        }
    }

    /// <summary>Collapses consecutive walk steps into run destinations, matching the client heuristic.</summary>
    public void WalkToRun()
    {
        _runPath = null;
        if (_path is { Length: > 1 })
        {
            var walkPath = (Point[])_path.Clone();
            var step = 0;
            var i = 0;
            if (HorsePresent && HorseRun3Grid)
            {
                _isRun3Grid = true;
                while (StartFind && i < walkPath.Length)
                {
                    if (step >= 3)
                    {
                        var d0 = NextDirection(walkPath[i - 3], walkPath[i - 2]);
                        var d1 = NextDirection(walkPath[i - 2], walkPath[i - 1]);
                        var d2 = NextDirection(walkPath[i - 1], walkPath[i]);
                        if (d0 == d1 && d1 == d2)
                        {
                            walkPath[i - 2] = new Point(-1, -1);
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
            }
            else
            {
                _isRun3Grid = false;
                while (StartFind && i < walkPath.Length)
                {
                    if (step >= 2)
                    {
                        var d1 = NextDirection(walkPath[i - 2], walkPath[i - 1]);
                        var d2 = NextDirection(walkPath[i - 1], walkPath[i]);
                        if (d1 == d2)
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
            }

            _runPath = walkPath.Skip(1).Where(p => p.X != -1 && p.Y != -1).ToArray();
            return;
        }

        _isRun3Grid = false;
        _runPath = _path is { Length: > 0 } ? _path.Skip(1).ToArray() : null;
    }

    private bool InBounds(int x, int y) => x >= 0 && x < ClientRect.Width && y >= 0 && y < ClientRect.Height;

    private static int DirectionDx(int direction) => (direction & 7) switch
    {
        0 or 4 => 0,
        1 or 2 or 3 => 1,
        _ => -1
    };

    private static int DirectionDy(int direction) => (direction & 7) switch
    {
        2 or 6 => 0,
        3 or 4 or 5 => 1,
        _ => -1
    };

    private static int NextDirection(Point source, Point destination)
    {
        var flagX = Math.Sign(destination.X - source.X);
        var flagY = Math.Sign(destination.Y - source.Y);
        if (Math.Abs(source.Y - destination.Y) > 2 && source.X >= destination.X - 1 && source.X <= destination.X + 1)
            flagX = 0;
        if (Math.Abs(source.X - destination.X) > 2 && source.Y > destination.Y - 1 && source.Y <= destination.Y + 1)
            flagY = 0;
        return (flagX, flagY) switch
        {
            (0, -1) => 0,
            (1, -1) => 1,
            (1, 0) => 2,
            (1, 1) => 3,
            (0, 1) => 4,
            (-1, 1) => 5,
            (-1, 0) => 6,
            (-1, -1) => 7,
            _ => 4
        };
    }

    private sealed class Wave
    {
        private readonly List<WaveCell> _data = new();
        private int _position;
        public WaveCell Item => _data[_position];
        public int MinCost { get; private set; } = int.MaxValue;
        public void Add(int x, int y, int cost, int direction)
        {
            _data.Add(new WaveCell(x, y, cost, direction));
            if (cost < MinCost) MinCost = cost;
        }
        public void Clear()
        {
            _data.Clear();
            _position = 0;
            MinCost = int.MaxValue;
        }
        public bool Start()
        {
            _position = 0;
            return _data.Count > 0;
        }
        public bool Next() => ++_position < _data.Count;
    }

    private record struct WaveCell(int X, int Y, int Cost, int Direction);
}

/// <summary>
/// Legend-map pathfinding adapter. PlayScene.NewCanWalkEx and NewCanWalkEx_2 are
/// supplied by the host because they depend on the live map, actors, and collision rules.
/// </summary>
public sealed class LegendMap : PathMap
{
    private readonly Func<int, int, bool> _canWalk;
    private readonly Func<int, int, bool> _canWalkIgnoringMonsters;
    private bool _excludeMonster;

    public LegendMap(Func<int, int, bool> canWalk, Func<int, int, bool> canWalkIgnoringMonsters)
    {
        _canWalk = canWalk ?? throw new ArgumentNullException(nameof(canWalk));
        _canWalkIgnoringMonsters = canWalkIgnoringMonsters ?? throw new ArgumentNullException(nameof(canWalkIgnoringMonsters));
    }

    public string Title { get; set; } = string.Empty;
    public int FindCount { get; private set; }
    public int BeginX { get; private set; } = -1;
    public int BeginY { get; private set; } = -1;
    public int EndX { get; private set; } = -1;
    public int EndY { get; private set; } = -1;
    public int FindX { get; private set; } = -1;
    public int FindY { get; private set; } = -1;
    public int PathPoisonIndex { get; private set; }

    public void Find(int startX, int startY, int stopX, int stopY, bool excludeMonster = false) =>
        _ = FindPathAsync(startX, startY, stopX, stopY, PathWidth, excludeMonster);

    public void FindPath(int stopX, int stopY, bool excludeMonster = false)
    {
        while (StartFind) Thread.Sleep(1);
        _excludeMonster = excludeMonster;
        PathMapArray = new PathMapCell[0, 0];
        FindX = stopX;
        FindY = stopY;
        Path = null;
        RunPath = null;
        StartFind = true;
        FindCount++;
        try
        {
            FindPathOnMap(stopX, stopY);
        }
        catch
        {
            Stop();
            throw;
        }
    }

    public void FindPath(int startX, int startY, int stopX, int stopY, int pathSpace = 0,
        bool excludeMonster = false)
    {
        while (StartFind) Thread.Sleep(1);
        _excludeMonster = excludeMonster;
        RunPath = null;
        Path = null;
        FindX = stopX;
        FindY = stopY;
        PathWidth = pathSpace;
        StartFind = true;
        FindCount++;
        try
        {
            PathMapArray = Build(startX, startY, stopX, stopY);
            FindPathOnMap(stopX, stopY);
        }
        catch
        {
            Stop();
            throw;
        }
    }

    public Task FindPathAsync(int startX, int startY, int stopX, int stopY, int pathSpace = 0,
        bool excludeMonster = false, CancellationToken cancellationToken = default) => Task.Run(() =>
    {
        cancellationToken.ThrowIfCancellationRequested();
        FindPath(startX, startY, stopX, stopY, pathSpace, excludeMonster);
    }, cancellationToken);

    public void SetStartPos(int startX, int startY, int pathSpace)
    {
        BeginX = startX;
        BeginY = startY;
        PathWidth = pathSpace;
        StartFind = true;
        PathMapArray = Build(startX, startY, -1, -1);
        StartFind = false;
    }

    public override void Stop()
    {
        base.Stop();
        BeginX = BeginY = EndX = EndY = FindX = FindY = -1;
        PathPoisonIndex = 0;
        FindCount = 0;
        PathMapArray = new PathMapCell[0, 0];
    }

    protected override int GetCost(int x, int y, int direction)
    {
        direction &= 7;
        if (x < 0 || x >= ClientRect.Width || y < 0 || y >= ClientRect.Height) return -1;
        var mapX = MapX(x);
        var mapY = MapY(y);
        var walkable = _excludeMonster ? _canWalkIgnoringMonsters(mapX, mapY) : _canWalk(mapX, mapY);
        if (!walkable) return -1;
        const int normalStepCost = 4;
        return (direction & 1) == 1 ? normalStepCost + (normalStepCost >> 1) : normalStepCost;
    }

    private PathMapCell[,] Build(int startX, int startY, int stopX, int stopY)
    {
        // Use the shared protected algorithm without mutating public route state.
        return base.FillPathMap(startX, startY, stopX, stopY);
    }
}
