using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.Common.PathFind;

/// <summary>Terrain identifiers from the standalone Common/PathFind.pas unit.</summary>
public enum TTerrainTypes : byte
{
    ttNormal,
    ttSand,
    ttForest,
    ttRoad,
    ttObstacle,
    ttPath
}

/// <summary>Delphi short string with a one-byte length and sixteen ANSI bytes.</summary>
[StructLayout(LayoutKind.Explicit, Size = 17)]
public unsafe struct TShortString16
{
    [FieldOffset(0)] public byte Length;
    [FieldOffset(1)] public fixed byte Data[16];

    public static TShortString16 FromString(string value, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(encoding);
        byte[] bytes = encoding.GetBytes(value);
        var result = new TShortString16 { Length = (byte)Math.Min(bytes.Length, 16) };
        byte* destination = result.Data;
        bytes.AsSpan(0, result.Length).CopyTo(new Span<byte>(destination, 16));
        return result;
    }

    public readonly string ToString(Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        fixed (byte* source = Data)
            return encoding.GetString(new ReadOnlySpan<byte>(source, Math.Min(Length, (byte)16)));
    }
}

/// <summary>Delphi TTerrainParam, including TColor and aligned string[16] storage.</summary>
[StructLayout(LayoutKind.Explicit, Size = 28)]
public struct TTerrainParam
{
    [FieldOffset(0)] public int CellColor;
    [FieldOffset(4)] public TShortString16 CellLabel;
    [FieldOffset(24)] public int MoveCost;
}

// Delphi exposes these records as mutable values; callers can inspect and update
// the public path map and wave cells directly.
public record struct TPathMapCell(int Distance, int Direction);
public record struct TWaveCell(int X, int Y, int Cost, int Direction);

public sealed class TMapBuf(int width)
{
    public TMapBlock[][] Columns { get; } = Create(width);
    public int Length => Columns.Length;
    public TMapBlock[] this[int x] { get => Columns[x]; set => Columns[x] = value; }

    private static TMapBlock[][] Create(int width)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        return new TMapBlock[width][];
    }
}

[StructLayout(LayoutKind.Explicit, Size = 2)]
public struct TCellParams
{
    [FieldOffset(0)] public TTerrainTypes TerrainType;
    [FieldOffset(1), MarshalAs(UnmanagedType.U1)] public bool OnPath;

    public TCellParams(TTerrainTypes terrainType, bool onPath)
    {
        this = default;
        TerrainType = terrainType;
        OnPath = onPath;
    }
}

/// <summary>Jagged Delphi dynamic-array equivalents; path maps are indexed [y][x].</summary>
public sealed class TPathMapArray(int height)
{
    public TPathMapCell[][] Rows { get; } = Create(height);
    public int Length => Rows.Length;
    public TPathMapCell[] this[int y] { get => Rows[y]; set => Rows[y] = value; }

    private static TPathMapCell[][] Create(int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(height);
        return new TPathMapCell[height][];
    }
}

/// <summary>Map terrain is stored in source-compatible [x][y] order.</summary>
public sealed class TMapData(int width)
{
    public TCellParams[][] Columns { get; } = Create(width);
    public int Length => Columns.Length;
    public TCellParams[] this[int x] { get => Columns[x]; set => Columns[x] = value; }

    private static TCellParams[][] Create(int width)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        return new TCellParams[width][];
    }
}

[StructLayout(LayoutKind.Explicit, Pack = 1, Size = 52)]
public unsafe struct TMapHeader
{
    [FieldOffset(0)] public ushort Width;
    [FieldOffset(2)] public ushort Height;
    [FieldOffset(4)] public fixed byte Title[16];
    [FieldOffset(20)] public double UpdateDate;
    [FieldOffset(28)] public fixed byte Reserved[24];
}

[StructLayout(LayoutKind.Sequential, Pack = 2, Size = 12)]
public struct TMapBlock
{
    public ushort BkImg;
    public ushort MidImg;
    public ushort FrImg;
    public byte flag;
    public byte offset;
    public byte framecount;
    public byte delaytime;
    public byte objgroup;
    public byte unused;
}

public delegate int TGetCostFunc(int x, int y, int direction, int pathWidth = 0);

public static class TerrainParams
{
    public static readonly IReadOnlyDictionary<TTerrainTypes, TTerrainParam> All =
        new Dictionary<TTerrainTypes, TTerrainParam>
        {
            [TTerrainTypes.ttNormal] = Make(0x00FFFFFF, "平地", 4),
            [TTerrainTypes.ttSand] = Make(0x00008080, "沙地", 6),
            [TTerrainTypes.ttForest] = Make(0x00008000, "树林", 10),
            [TTerrainTypes.ttRoad] = Make(0x00C0C0C0, "马路", 2),
            [TTerrainTypes.ttObstacle] = Make(0x00000000, "障碍物", -1),
            [TTerrainTypes.ttPath] = Make(0x000000FF, "路径", 0)
        };

    private static TTerrainParam Make(int color, string label, int cost) => new()
    {
        CellColor = color,
        CellLabel = TShortString16.FromString(label, Encoding.Default),
        MoveCost = cost
    };
}

/// <summary>
/// Generic eight-direction weighted-wave pathfinder from Common/PathFind.pas.
/// The callback owns walkability and movement costs; returned paths include both endpoints.
/// </summary>
public class TPathMap
{
    public TPathMapArray? PathMapArray { get; set; }
    public int MapHeight { get; set; }
    public int MapWidth { get; set; }
    public TGetCostFunc? GetCostFunc { get; set; }

    public Point[]? FindPath(int mapWidth, int mapHeight, int startX, int startY,
        int stopX, int stopY, TGetCostFunc getCostFunc)
    {
        MapWidth = mapWidth;
        MapHeight = mapHeight;
        GetCostFunc = getCostFunc ?? throw new ArgumentNullException(nameof(getCostFunc));
        PathMapArray = FillPathMap(startX, startY, stopX, stopY);
        return FindPathOnMap(stopX, stopY);
    }

    public Point[]? FindPathOnMap(int x, int y)
    {
        TPathMapArray? map = PathMapArray;
        if (map is null || x < 0 || x >= MapWidth || y < 0 || y >= MapHeight ||
            map.Length != MapHeight || map[y].Length != MapWidth || map[y][x].Distance < 0)
            return null;

        var path = new Point[map[y][x].Distance + 1];
        while (map[y][x].Distance > 0)
        {
            path[map[y][x].Distance] = new Point(x, y);
            int direction = map[y][x].Direction;
            x -= DirectionDx(direction);
            y -= DirectionDy(direction);
            if (x < 0 || x >= MapWidth || y < 0 || y >= MapHeight)
                throw new InvalidOperationException("Path predecessor is outside the path map.");
        }
        path[0] = new Point(x, y);
        return path;
    }

    public void MakePathMap(int mapWidth, int mapHeight, int startX, int startY,
        TGetCostFunc getCostFunc)
    {
        MapWidth = mapWidth;
        MapHeight = mapHeight;
        GetCostFunc = getCostFunc ?? throw new ArgumentNullException(nameof(getCostFunc));
        PathMapArray = FillPathMap(startX, startY, -1, -1);
    }

    protected virtual int GetCost(int x, int y, int direction)
    {
        direction &= 7;
        if (x < 0 || x >= MapWidth || y < 0 || y >= MapHeight)
            return -1;
        return (GetCostFunc ?? throw new InvalidOperationException("A movement-cost callback is required."))
            (x, y, direction);
    }

    protected TPathMapArray FillPathMap(int x1, int y1, int x2, int y2)
    {
        if (MapWidth < 0 || MapHeight < 0)
            throw new InvalidOperationException("Map dimensions cannot be negative.");
        if (x1 < 0 || x1 >= MapWidth || y1 < 0 || y1 >= MapHeight)
            throw new ArgumentOutOfRangeException(nameof(x1), "Start point is outside the map.");

        var result = new TPathMapArray(MapHeight);
        for (int y = 0; y < MapHeight; y++)
        {
            result[y] = new TPathMapCell[MapWidth];
            Array.Fill(result[y], new TPathMapCell(-1, 0));
        }

        var oldWave = new TWave();
        var newWave = new TWave();
        result[y1][x1] = new TPathMapCell(0, 0);
        oldWave.Add(x1, y1, 0, 0);
        TestNeighbours();

        bool finished = x1 == x2 && y1 == y2;
        while (!finished)
        {
            (oldWave, newWave) = (newWave, oldWave);
            newWave.Clear();
            if (!oldWave.Start())
                break;

            do
            {
                TWaveCell item = oldWave.Item;
                item = item with { Cost = item.Cost - oldWave.MinCost };
                if (item.Cost > 0)
                {
                    newWave.Add(item.X, item.Y, item.Cost, item.Direction);
                }
                else
                {
                    if (result[item.Y][item.X].Distance >= 0)
                        continue;

                    int parentX = item.X - DirectionDx(item.Direction);
                    int parentY = item.Y - DirectionDy(item.Direction);
                    result[item.Y][item.X] = new TPathMapCell(result[parentY][parentX].Distance + 1,
                        item.Direction);
                    finished = item.X == x2 && item.Y == y2;
                    if (finished)
                        break;
                    TestNeighbours();
                }
            } while (oldWave.Next());
        }
        return result;

        void TestNeighbours()
        {
            for (int direction = 0; direction <= 7; direction++)
            {
                int x = oldWave.Item.X + DirectionDx(direction);
                int y = oldWave.Item.Y + DirectionDy(direction);
                int cost = GetCost(x, y, direction);
                if (cost >= 0 && result[y][x].Distance < 0)
                    newWave.Add(x, y, cost, direction);
            }
        }
    }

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

}

/// <summary>Pending weighted-wave cells, matching the source TWave cursor operations.</summary>
public sealed class TWave
{
    private readonly List<TWaveCell> _data = [];
    private int _position;

    public TWaveCell Item => _data[_position];
    public int MinCost { get; private set; } = int.MaxValue;

    public void Add(int newX, int newY, int newCost, int newDirection)
    {
        _data.Add(new TWaveCell(newX, newY, newCost, newDirection));
        if (newCost < MinCost) MinCost = newCost;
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

/// <summary>
/// Standalone map adapter. The original unit calls PlayScene.CanWalkEx; the host supplies
/// that policy here so the port does not guess client collision behavior.
/// </summary>
public sealed class TLegendMap(Func<int, int, bool> canWalk) : TPathMap
{
    private readonly Func<int, int, bool> _canWalk = canWalk ?? throw new ArgumentNullException(nameof(canWalk));
    private TMapBuf? _mapBuf;

    public TMapData? MapData { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public int PathWidth { get; set; }

    public bool LoadMap(string mapFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mapFile);
        try
        {
            using var stream = File.OpenRead(mapFile);
            Span<byte> header = stackalloc byte[52];
            stream.ReadExactly(header);
            ushort width = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(header);
            ushort height = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(header[2..]);
            double updateDate = BitConverter.Int64BitsToDouble(
                System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(header[20..]));
            Title = Encoding.Default.GetString(header.Slice(4, 16)).TrimEnd('\0') +
                DateTime.FromOADate(updateDate).ToString("yy-MM-dd", CultureInfo.InvariantCulture);

            _mapBuf = new TMapBuf(width);
            MapData = new TMapData(width);
            for (int x = 0; x < width; x++)
            {
                _mapBuf[x] = new TMapBlock[height];
                MapData[x] = new TCellParams[height];
                for (int y = 0; y < height; y++)
                {
                    byte[] block = new byte[12];
                    stream.ReadExactly(block);
                    var value = new TMapBlock
                    {
                        BkImg = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(block),
                        MidImg = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(block[2..]),
                        FrImg = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(block[4..]),
                        flag = block[6], offset = block[7], framecount = block[8],
                        delaytime = block[9], objgroup = block[10], unused = block[11]
                    };
                    _mapBuf[x][y] = value;
                    MapData[x][y] = new TCellParams(
                        (value.BkImg & 0x8000) == 0 ? TTerrainTypes.ttNormal : TTerrainTypes.ttObstacle,
                        false);
                }
            }

            MapWidth = width;
            MapHeight = height;
            return true;
        }
        catch (IOException)
        {
            ClearLoadedMap();
            return false;
        }
        catch (ArgumentException)
        {
            ClearLoadedMap();
            return false;
        }
    }

    public Point[]? FindPath(int stopX, int stopY) => FindPathOnMap(stopX, stopY);

    public Point[]? FindPath(int startX, int startY, int stopX, int stopY)
    {
        PathMapArray = FillPathMap(startX, startY, stopX, stopY);
        return FindPathOnMap(stopX, stopY);
    }

    public void SetStartPos(int startX, int startY) =>
        PathMapArray = FillPathMap(startX, startY, -1, -1);

    protected override int GetCost(int x, int y, int direction)
    {
        direction &= 7;
        if (x < 0 || x >= MapWidth || y < 0 || y >= MapHeight)
            return -1;

        int result = _canWalk(x, y) ? 4 : -1;
        TMapData? data = MapData;
        int width = PathWidth;
        if (data is not null && x < MapWidth - width && x > width &&
            y < MapHeight - width && y > width)
        {
            int cost = TerrainParams.All[data[x - width][y].TerrainType].MoveCost +
                       TerrainParams.All[data[x + width][y].TerrainType].MoveCost +
                       TerrainParams.All[data[x][y - width].TerrainType].MoveCost +
                       TerrainParams.All[data[x][y + width].TerrainType].MoveCost;
            if (cost < 4 * TerrainParams.All[TTerrainTypes.ttNormal].MoveCost)
                result = -1;
        }

        if ((direction & 1) == 1 && result > 0)
            result += result >> 1;
        return result;
    }

    private void ClearLoadedMap()
    {
        _mapBuf = null;
        MapData = null;
        Title = string.Empty;
        MapWidth = 0;
        MapHeight = 0;
        PathMapArray = null;
    }
}
