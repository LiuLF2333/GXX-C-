using System;
using System.IO;
using System.Buffers.Binary;
using System.Threading;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// The four map layouts understood by the original MapUnit.pas loader.
/// </summary>
public enum MapFormat
{
    Standard,
    New,
    Return,
    Korean,
    Legend3
}

/// <summary>Map I/O hooks that were provided by MShare, UpdateEngine and the renderer.</summary>
public interface IMapRuntime
{
    string SelfDirectory { get; }
    string ResourcesDirectory { get; }
    string ResolveMapFile(string requestedPath);
    bool AutoUpdateMissingMaps { get; }
    void RequestMapDownload(string path, int packedCoordinates, Action<Stream, string, int> completed);
    bool TryGetPlayerMapPosition(out int mapX, out int mapY);
    void SetCanDrawTileMap(bool value);
    void StopLegendMap();
    void SetLegendMapSize(int width, int height);
}

/// <summary>Map file header metadata decoded from the packed Delphi structures.</summary>
public readonly record struct MapHeaderInfo(MapFormat Format, int Width, int Height, int HeaderSize, long DataOffset)
{
    public const int StandardSize = 52;
    public const int KoreanSize = 54;
    // Delphi 10.3's Unicode Char is two bytes. TEIMapHeader is packed, but its
    // EventFileIdx and FogColor Char fields therefore bring the total to 30 bytes.
    public const int Legend3Size = 30;
}

/// <summary>A normalized cell in the currently loaded 313 by 313 segment.</summary>
public struct MapCell
{
    public int BackgroundImage;
    public ushort MiddleImage;
    public ushort ForegroundImage;
    public byte DoorIndex;
    public byte DoorOffset;
    public byte AnimationFrame;
    public byte AnimationTick;
    public byte Area;
    public byte Light;
    public byte UnitBackgroundImage;
    public byte UnitMiddleImage;
    public ushort AnimationTiles;
    public byte AnimationTilesFrame;
    public byte AnimationTilesTick;
    public byte AnimationType;
}

/// <summary>Decoded Legend3 tile descriptor (the original 3-byte packed record).</summary>
public struct Legend3Tile
{
    public byte FileIndex;
    public ushort TileIndex;
}

/// <summary>Decoded Legend3 map info (the original 14-byte packed record).</summary>
public struct Legend3Cell
{
    public byte Flag;
    public byte Object1Animation;
    public byte Object2Animation;
    public byte FileIndex1;
    public byte FileIndex2;
    public ushort Object1;
    public ushort Object2;
    public byte DoorIndex;
    public byte DoorOffset;
    public ushort LightOrEvent;
    public byte LightOrEvent1;
}

/// <summary>
/// C# migration of TMap. It retains the original column-major map indexing and the
/// 3-by-3 logical-unit segment window. Drawing, auto-update transport and the
/// LegendMap renderer remain injected through <see cref="IMapRuntime"/>.
/// </summary>
public sealed class GameMap : IDisposable
{
    public const int LogicalMapUnit = 40;
    public const int SegmentSize = 313;
    private const ushort XorWord = 0xAA38;
    private const string NewMapTitle = "Map 2010 Ver 1.0";

    private readonly IMapRuntime _runtime;
    private readonly object _mapLock = new();
    private readonly MapCell[,] _cells = new MapCell[SegmentSize, SegmentSize];
    private readonly Legend3Tile[,] _legend3Tiles = new Legend3Tile[121, 121];
    private readonly Legend3Cell[,] _legend3Cells = new Legend3Cell[121, 121];
    private byte[]? _mapCellArray;
    private bool _disposed;

    public string MapBase { get; set; } = "Map";
    public string ResourcesMapBase { get; set; }
    public string CurrentMap { get; private set; } = string.Empty;
    public string OldCurrentMap { get; private set; } = string.Empty;
    public bool Changed { get; private set; }
    public bool LoadMapOk { get; private set; }
    public bool StartLoad { get; set; }
    public bool LoadOk { get; private set; }
    public bool StartLoadAll { get; set; }
    public bool LoadAllOk { get; private set; }
    public bool IsNewMap { get; private set; }
    public bool IsReturnMap { get; private set; }
    public bool IsKoreanMap { get; private set; }
    public bool IsLegend3Map { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public int CurrentUnitX { get; private set; } = -1;
    public int CurrentUnitY { get; private set; } = -1;
    public int BlockLeft { get; private set; } = -1;
    public int BlockTop { get; private set; } = -1;
    public int OldBlockLeft { get; private set; } = -1;
    public int OldBlockTop { get; private set; } = -1;
    public int OldLeft { get; private set; }
    public int OldTop { get; private set; }
    public int BitCount { get; set; } = 8;
    public MapHeaderInfo? CurrentHeader { get; private set; }

    public GameMap(IMapRuntime runtime)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        ResourcesMapBase = Path.Combine(runtime.ResourcesDirectory, "Map");
    }

    public void Lock() => Monitor.Enter(_mapLock);
    public void Unlock() => Monitor.Exit(_mapLock);

    public MapCell GetSegmentCell(int x, int y) => _cells[x, y];
    public Legend3Tile GetLegend3Tile(int x, int y) => _legend3Tiles[x, y];
    public Legend3Cell GetLegend3Cell(int x, int y) => _legend3Cells[x, y];

    public void ReadyReload()
    {
        CurrentUnitX = -1;
        CurrentUnitY = -1;
    }

    public void UpdateMapSquare(int centerX, int centerY)
    {
        if (LoadMapOk && (centerX != CurrentUnitX || centerY != CurrentUnitY))
        {
            LoadMapSegment(centerX, centerY);
            CurrentUnitX = centerX;
            CurrentUnitY = centerY;
        }
    }

    public void UpdateMapPosition(int mapX, int mapY)
    {
        int centerX = mapX / LogicalMapUnit;
        int centerY = mapY / LogicalMapUnit;
        BlockLeft = Math.Max(0, (centerX - 1) * LogicalMapUnit);
        BlockTop = Math.Max(0, (centerY - 1) * LogicalMapUnit);
        UpdateMapSquare(centerX, centerY);
        OldLeft = BlockLeft;
        OldTop = BlockTop;
    }

    public void LoadMap(string mapName, int mapX, int mapY)
    {
        string requestedPath;
        bool requestUpdate = false;
        lock (_mapLock)
        {
            LoadMapOk = false;
            CurrentUnitX = CurrentUnitY = -1;
            CurrentMap = mapName ?? string.Empty;
            requestedPath = Path.Combine(_runtime.SelfDirectory, MapBase, CurrentMap + ".map");
            string resolvedPath = _runtime.ResolveMapFile(requestedPath);
            if (File.Exists(resolvedPath))
            {
                LoadMapOk = true;
                UpdateMapPosition(mapX, mapY);
                StartLoadAll = false;
                StartLoad = false;
                LoadAllOk = false;
                LoadOk = true;
                if (!string.Equals(OldCurrentMap, CurrentMap, StringComparison.OrdinalIgnoreCase))
                {
                    OldCurrentMap = CurrentMap;
                    LoadAllMap();
                }
                _runtime.SetCanDrawTileMap(true);
            }
            else
            {
                Array.Clear(_cells);
                requestUpdate = _runtime.AutoUpdateMissingMaps;
            }
        }

        if (requestUpdate)
        {
            // Delphi MakeLong stores the low word first; preserve the 16-bit coordinate packing.
            int packed = (mapX & 0xFFFF) | (mapY << 16);
            _runtime.RequestMapDownload(requestedPath, packed, StreamSaveToFile);
        }
    }

    public void StreamSaveToFile(Stream? stream, string fileName, int index)
    {
        if (stream is null)
            return;

        lock (_mapLock)
        {
            try
            {
                string? directory = Path.GetDirectoryName(fileName);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);
                using var output = new FileStream(fileName, FileMode.Create, FileAccess.Write, FileShare.Read);
                stream.CopyTo(output);
            }
            catch (IOException)
            {
                // Delphi callback deliberately swallowed save failures.
            }
            catch (UnauthorizedAccessException)
            {
                // Delphi callback deliberately swallowed save failures.
            }
        }

        if (File.Exists(fileName) && string.Equals(Path.GetFileName(fileName), CurrentMap + ".map", StringComparison.OrdinalIgnoreCase))
        {
            int x;
            int y;
            if (!_runtime.TryGetPlayerMapPosition(out x, out y))
            {
                x = index & 0xFFFF;
                y = (int)((uint)index >> 16);
            }
            LoadMap(CurrentMap, x, y);
        }
    }

    public int GetMapCellInfo(int x, int y)
    {
        if (_mapCellArray is null || x < 0 || x >= Width || y < 0 || y >= Height)
            return -1;
        return _mapCellArray[checked(x * Height + y)];
    }

    public void MarkCanWalk(int mapX, int mapY, bool canWalk)
    {
        int x = mapX - BlockLeft;
        int y = mapY - BlockTop;
        if (!InSegment(x, y)) return;
        if (IsLegend3Map)
        {
            _legend3Cells[x, y].Flag = canWalk ? (byte)1 : (byte)0;
        }
        else if (canWalk)
        {
            _cells[x, y].ForegroundImage = (ushort)(_cells[x, y].ForegroundImage & 0x7FFF);
        }
        else
        {
            _cells[x, y].ForegroundImage |= 0x8000;
        }
    }

    public bool CanMove(int mapX, int mapY)
    {
        int x = mapX - BlockLeft;
        int y = mapY - BlockTop;
        if (!InSegment(x, y)) return false;
        bool result;
        if (IsLegend3Map)
        {
            result = (_legend3Cells[x, y].Flag & 1) != 0;
            return result && DoorIsOpen(_legend3Cells[x, y].DoorIndex, _legend3Cells[x, y].DoorOffset);
        }
        if (IsKoreanMap)
        {
            int cell = GetMapCellInfo(mapX, mapY);
            result = cell == 0;
        }
        else
        {
            result = ((_cells[x, y].BackgroundImage & 0x8000) + (_cells[x, y].ForegroundImage & 0x8000)) == 0;
        }
        return result && DoorIsOpen(_cells[x, y].DoorIndex, _cells[x, y].DoorOffset);
    }

    public bool NewCanMove(int mapX, int mapY) => GetMapCellInfo(mapX, mapY) == 0;

    public bool CanFly(int mapX, int mapY)
    {
        int x = mapX - BlockLeft;
        int y = mapY - BlockTop;
        if (!InSegment(x, y)) return false;
        bool result = (_cells[x, y].ForegroundImage & 0x8000) == 0;
        return result && DoorIsOpen(_cells[x, y].DoorIndex, _cells[x, y].DoorOffset);
    }

    public int GetDoor(int mapX, int mapY)
    {
        int x = mapX - BlockLeft;
        int y = mapY - BlockTop;
        if (!InSegment(x, y)) return 0;
        byte index = IsLegend3Map ? _legend3Cells[x, y].DoorIndex : _cells[x, y].DoorIndex;
        return (index & 0x80) != 0 ? index & 0x7F : 0;
    }

    public bool IsDoorOpen(int mapX, int mapY)
    {
        int x = mapX - BlockLeft;
        int y = mapY - BlockTop;
        if (!InSegment(x, y)) return false;
        byte index = IsLegend3Map ? _legend3Cells[x, y].DoorIndex : _cells[x, y].DoorIndex;
        byte offset = IsLegend3Map ? _legend3Cells[x, y].DoorOffset : _cells[x, y].DoorOffset;
        return (index & 0x80) != 0 && (offset & 0x80) != 0;
    }

    // The Delphi implementations mutate the matching door tiles but never set Result=True.
    public bool OpenDoor(int mapX, int mapY)
    {
        SetDoorState(mapX, mapY, open: true);
        return false;
    }

    public bool CloseDoor(int mapX, int mapY)
    {
        SetDoorState(mapX, mapY, open: false);
        return false;
    }

    public void LoadAllMap()
    {
        string path = FindMapFile(CurrentMap);
        if (!File.Exists(path)) return;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        MapHeaderInfo header = MapFileCodec.ReadHeader(stream);
        ValidateDimensions(header.Width, header.Height);
        CurrentHeader = header;
        Width = header.Width;
        Height = header.Height;
        IsLegend3Map = header.Format == MapFormat.Legend3;
        IsKoreanMap = header.Format == MapFormat.Korean;
        IsNewMap = header.Format == MapFormat.New;
        IsReturnMap = header.Format == MapFormat.Return;
        _mapCellArray = new byte[checked(Width * Height)];

        if (header.Format == MapFormat.Legend3)
        {
            long infoOffset = header.DataOffset + ((long)Width * Height * 3 / 4);
            stream.Position = infoOffset;
            for (int x = 0; x < Width; x++)
            {
                if (StartLoad) break;
                for (int y = 0; y < Height; y++)
                {
                    if (StartLoad) break;
                    Legend3Cell cell = MapFileCodec.ReadLegend3Cell(stream);
                    _mapCellArray[x * Height + y] = (byte)((cell.Flag & 1) == 0 ? 1 : 0);
                }
            }
        }
        else
        {
            stream.Position = header.DataOffset;
            for (int x = 0; x < Width; x++)
            {
                if (StartLoad) break;
                for (int y = 0; y < Height; y++)
                {
                    if (StartLoad) break;
                    MapCell cell = MapFileCodec.ReadCell(stream, header.Format);
                    if (header.Format == MapFormat.Korean)
                    {
                        ushort decodedNot = (ushort)(MapFileCodec.LastKoreanBkImageNot ^ XorWord);
                        int xorMask = decodedNot == 0x2000 ? XorWord : decodedNot != 0 ? 0x1AA38 : XorWord;
                        cell.BackgroundImage = MapFileCodec.LastKoreanRawBkImage ^ xorMask;
                        if ((MapFileCodec.LastKoreanBkImageNot ^ XorWord) == 0x2000)
                            cell.BackgroundImage |= 0x8000;
                        if ((cell.BackgroundImage & 0x8000) != 0)
                            _mapCellArray[x * Height + y] = 1;
                        if ((cell.ForegroundImage & 0x8000) != 0)
                            _mapCellArray[x * Height + y] = 2;
                    }
                    else
                    {
                        if ((cell.BackgroundImage & 0x8000) != 0)
                            _mapCellArray[x * Height + y] = 1;
                        if ((cell.ForegroundImage & 0x8000) != 0)
                            _mapCellArray[x * Height + y] = 2;
                    }
                }
            }
        }
        LoadAllOk = !StartLoad;
        if (LoadAllOk)
        {
            _runtime.StopLegendMap();
            _runtime.SetLegendMapSize(Width, Height);
        }
    }

    private void LoadMapSegment(int currentX, int currentY)
    {
        Array.Clear(_cells);
        Array.Clear(_legend3Cells);
        Array.Clear(_legend3Tiles);
        string path = FindMapFile(CurrentMap);
        if (!File.Exists(path)) return;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        MapHeaderInfo header = MapFileCodec.ReadHeader(stream);
        ValidateDimensions(header.Width, header.Height);
        CurrentHeader = header;
        Width = header.Width;
        Height = header.Height;
        IsLegend3Map = header.Format == MapFormat.Legend3;
        IsKoreanMap = header.Format == MapFormat.Korean;
        IsNewMap = header.Format == MapFormat.New;
        IsReturnMap = header.Format == MapFormat.Return;

        int left = Math.Max(0, (currentX - 1) * LogicalMapUnit);
        int right = (currentX + 2) * LogicalMapUnit;
        int top = Math.Max(0, (currentY - 1) * LogicalMapUnit);
        int bottom = Math.Min((currentY + 2) * LogicalMapUnit, header.Height);
        if (header.Format == MapFormat.Legend3)
        {
            long tilePlaneLength = (long)header.Width * header.Height * 3 / 4;
            int tileRowBytes = checked(3 * (header.Height / 2));
            for (int sourceX = left / 2; sourceX <= left / 2 + 90; sourceX++)
            {
                if (sourceX < 0 || sourceX >= header.Width / 2) continue;
                stream.Position = header.DataOffset + (long)tileRowBytes * sourceX + 3L * (top / 2);
                int destX = sourceX - left / 2;
                for (int y = 0; y < Math.Min(tileRowBytes / 3, 120); y++)
                    _legend3Tiles[destX, y] = MapFileCodec.ReadLegend3Tile(stream);
            }

            int infoRowBytes = checked(14 * header.Height);
            int readRows = Math.Max(0, bottom - top);
            for (int sourceX = left; sourceX <= left + 90; sourceX++)
            {
                if (sourceX < 0 || sourceX >= header.Width) continue;
                stream.Position = header.DataOffset + tilePlaneLength + (long)infoRowBytes * sourceX + 14L * top;
                int destX = sourceX - left;
                for (int y = 0; y < Math.Min(readRows, 120); y++)
                    _legend3Cells[destX, y] = MapFileCodec.ReadLegend3Cell(stream);
            }
            return;
        }

        int recordSize = MapFileCodec.RecordSize(header.Format);
        int rowBytes = checked(recordSize * header.Height);
        for (int sourceX = left; sourceX < right; sourceX++)
        {
            if (sourceX < 0 || sourceX >= header.Width) continue;
            stream.Position = header.DataOffset + (long)rowBytes * sourceX + (long)recordSize * top;
            int destX = sourceX - left;
            for (int y = 0; y < bottom - top && y < SegmentSize; y++)
            {
                MapCell cell = MapFileCodec.ReadCell(stream, header.Format);
                if (header.Format == MapFormat.Korean)
                {
                    // The paired BkImgNot word carries the high-bit walkability marker.
                    // The source record reader stores this marker in its side channel.
                    ushort rawBackground = MapFileCodec.LastKoreanRawBkImage;
                    ushort notWord = MapFileCodec.LastKoreanBkImageNot;
                    ushort decodedNot = (ushort)(notWord ^ XorWord);
                    int xorMask = decodedNot == 0x2000 ? XorWord : decodedNot != 0 ? 0x1AA38 : XorWord;
                    cell.BackgroundImage = rawBackground ^ xorMask;
                }
                _cells[destX, y] = cell;
            }
        }
    }

    private void SetDoorState(int mapX, int mapY, bool open)
    {
        int x = mapX - BlockLeft;
        int y = mapY - BlockTop;
        if (!InSegment(x, y)) return;
        if (IsLegend3Map)
        {
            byte door = _legend3Cells[x, y].DoorIndex;
            if ((door & 0x80) == 0) return;
            int index = door & 0x7F;
            for (int ix = Math.Max(0, x - 8); ix <= Math.Min(119, x + 10); ix++)
                for (int iy = Math.Max(0, y - 8); iy <= Math.Min(119, y + 10); iy++)
                    if ((_legend3Cells[ix, iy].DoorIndex & 0x7F) == index)
                        _legend3Cells[ix, iy].DoorOffset = open
                            ? (byte)(_legend3Cells[ix, iy].DoorOffset & 0x80)
                            : (byte)(_legend3Cells[ix, iy].DoorOffset & 0x7F);
        }
        else
        {
            byte door = _cells[x, y].DoorIndex;
            if ((door & 0x80) == 0) return;
            int index = door & 0x7F;
            int radius = open ? 10 : 8;
            for (int ix = Math.Max(0, x - radius); ix <= Math.Min(SegmentSize - 1, x + 10); ix++)
                for (int iy = Math.Max(0, y - radius); iy <= Math.Min(SegmentSize - 1, y + 10); iy++)
                {
                    if (open && (ix == 0 || iy == 0)) continue; // matches OpenDoor's original >0 guard
                    if ((_cells[ix, iy].DoorIndex & 0x7F) == index)
                        _cells[ix, iy].DoorOffset = open
                            ? (byte)(_cells[ix, iy].DoorOffset | 0x80)
                            : (byte)(_cells[ix, iy].DoorOffset & 0x7F);
                }
        }
    }

    private string FindMapFile(string mapName)
    {
        string resource = Path.Combine(_runtime.SelfDirectory, ResourcesMapBase, mapName + ".map");
        if (File.Exists(resource)) return resource;
        return Path.Combine(_runtime.SelfDirectory, MapBase, mapName + ".map");
    }

    private static bool InSegment(int x, int y) => x >= 0 && y >= 0 && x < SegmentSize && y < SegmentSize;
    private static bool DoorIsOpen(byte index, byte offset) => (index & 0x80) == 0 || (offset & 0x80) != 0;

    private static void ValidateDimensions(int width, int height)
    {
        if (width <= 0 || height <= 0 || width > 1000 || height > 1000)
            throw new InvalidDataException($"Unsupported map dimensions {width}x{height}.");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _mapCellArray = null;
        _disposed = true;
    }
}

/// <summary>Binary codec for the packed Delphi map records and legacy map variants.</summary>
public static class MapFileCodec
{
    private const ushort XorWord = 0xAA38;
    private const string NewMapTitle = "Map 2010 Ver 1.0";
    [ThreadStatic] private static ushort _lastKoreanBkImageNot;
    [ThreadStatic] private static ushort _lastKoreanRawBkImage;
    internal static ushort LastKoreanBkImageNot => _lastKoreanBkImageNot;
    internal static ushort LastKoreanRawBkImage => _lastKoreanRawBkImage;

    public static int RecordSize(MapFormat format) => format switch
    {
        MapFormat.Standard => 12,
        MapFormat.New => 14,
        MapFormat.Return => 36,
        MapFormat.Korean => 15,
        _ => throw new ArgumentOutOfRangeException(nameof(format))
    };

    public static MapHeaderInfo ReadHeader(Stream stream)
    {
        if (!stream.CanSeek || stream.Length < MapHeaderInfo.Legend3Size)
            throw new InvalidDataException("Map stream is too short or not seekable.");
        long originalPosition = stream.Position;
        Span<byte> ei = stackalloc byte[MapHeaderInfo.Legend3Size];
        ReadExactly(stream, ei);
        bool zeroDesc = true;
        for (int i = 0; i < 20; i++) zeroDesc &= ei[i] == 0;
        ushort eiWidth = BinaryPrimitives.ReadUInt16LittleEndian(ei.Slice(22, 2));
        ushort eiHeight = BinaryPrimitives.ReadUInt16LittleEndian(ei.Slice(24, 2));
        long eiLength = MapHeaderInfo.Legend3Size + ((long)eiWidth * eiHeight * 3 / 4) + ((long)eiWidth * eiHeight * 14);
        if (zeroDesc && stream.Length == eiLength)
            return new MapHeaderInfo(MapFormat.Legend3, eiWidth, eiHeight, MapHeaderInfo.Legend3Size, MapHeaderInfo.Legend3Size);

        stream.Position = originalPosition;
        if (stream.Length < MapHeaderInfo.KoreanSize)
            throw new InvalidDataException("Map stream is shorter than a supported map header.");
        byte[] korean = new byte[MapHeaderInfo.KoreanSize];
        ReadExactly(stream, korean);
        byte titleLength = korean[0];
        string title = DecodeShortString(korean.AsSpan(0, 17));
        ushort koreanWidth = BinaryPrimitives.ReadUInt16LittleEndian(korean.AsSpan(21, 2));
        ushort koreanHeight = BinaryPrimitives.ReadUInt16LittleEndian(korean.AsSpan(25, 2));
        if (string.Equals(title, NewMapTitle, StringComparison.Ordinal))
        {
            return new MapHeaderInfo(MapFormat.Korean, koreanWidth ^ XorWord, koreanHeight ^ XorWord,
                MapHeaderInfo.KoreanSize, MapHeaderInfo.KoreanSize);
        }

        // TMapHeader is the first 52 bytes of the packed legacy header.
        ushort width = BinaryPrimitives.ReadUInt16LittleEndian(korean.AsSpan(0, 2));
        ushort height = BinaryPrimitives.ReadUInt16LittleEndian(korean.AsSpan(2, 2));
        bool isNew = korean[18] == 13 && korean[19] == 10;
        byte version = korean[28];
        MapFormat format = version == 6 ? MapFormat.Return : isNew ? MapFormat.New : MapFormat.Standard;
        _ = titleLength;
        return new MapHeaderInfo(format, width, height, MapHeaderInfo.StandardSize, MapHeaderInfo.StandardSize);
    }

    public static MapCell ReadCell(Stream stream, MapFormat format)
    {
        Span<byte> record = stackalloc byte[36];
        int size = RecordSize(format);
        ReadExactly(stream, record[..size]);
        return format switch
        {
            MapFormat.Standard => ReadStandard(record),
            MapFormat.New => ReadNew(record),
            MapFormat.Return => ReadReturn(record),
            MapFormat.Korean => ReadKorean(record),
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
    }

    public static Legend3Tile ReadLegend3Tile(Stream stream)
    {
        Span<byte> record = stackalloc byte[3];
        ReadExactly(stream, record);
        return new Legend3Tile { FileIndex = record[0], TileIndex = BinaryPrimitives.ReadUInt16LittleEndian(record[1..]) };
    }

    public static Legend3Cell ReadLegend3Cell(Stream stream)
    {
        Span<byte> record = stackalloc byte[14];
        ReadExactly(stream, record);
        return new Legend3Cell
        {
            Flag = record[0], Object1Animation = record[1], Object2Animation = record[2],
            FileIndex1 = record[3], FileIndex2 = record[4],
            Object1 = BinaryPrimitives.ReadUInt16LittleEndian(record[5..]),
            Object2 = BinaryPrimitives.ReadUInt16LittleEndian(record[7..]),
            DoorIndex = record[9], DoorOffset = record[10],
            LightOrEvent = BinaryPrimitives.ReadUInt16LittleEndian(record[11..]), LightOrEvent1 = record[13]
        };
    }

    private static MapCell ReadStandard(ReadOnlySpan<byte> r) => new()
    {
        BackgroundImage = BinaryPrimitives.ReadUInt16LittleEndian(r),
        MiddleImage = BinaryPrimitives.ReadUInt16LittleEndian(r[2..]),
        ForegroundImage = BinaryPrimitives.ReadUInt16LittleEndian(r[4..]),
        DoorIndex = r[6], DoorOffset = r[7], AnimationFrame = r[8], AnimationTick = r[9], Area = r[10], Light = r[11]
    };

    private static MapCell ReadNew(ReadOnlySpan<byte> r)
    {
        MapCell cell = ReadStandard(r);
        cell.UnitBackgroundImage = r[12];
        cell.UnitMiddleImage = r[13];
        return cell;
    }

    private static MapCell ReadReturn(ReadOnlySpan<byte> r)
    {
        MapCell cell = ReadStandard(r);
        cell.UnitBackgroundImage = r[12];
        cell.UnitMiddleImage = r[13];
        cell.AnimationTiles = BinaryPrimitives.ReadUInt16LittleEndian(r[14..]);
        cell.AnimationTilesFrame = r[21];
        cell.AnimationTilesTick = r[22];
        cell.AnimationType = r[23];
        return cell;
    }

    private static MapCell ReadKorean(ReadOnlySpan<byte> r)
    {
        ushort background = BinaryPrimitives.ReadUInt16LittleEndian(r);
        _lastKoreanRawBkImage = background;
        _lastKoreanBkImageNot = BinaryPrimitives.ReadUInt16LittleEndian(r[2..]);
        return new MapCell
        {
            BackgroundImage = background ^ XorWord,
            MiddleImage = (ushort)(BinaryPrimitives.ReadUInt16LittleEndian(r[4..]) ^ XorWord),
            ForegroundImage = (ushort)(BinaryPrimitives.ReadUInt16LittleEndian(r[6..]) ^ XorWord),
            DoorIndex = r[8], DoorOffset = r[9], AnimationFrame = r[10], AnimationTick = r[11], Area = r[12], Light = r[13]
        };
    }

    private static string DecodeShortString(ReadOnlySpan<byte> shortString)
    {
        int length = Math.Min(shortString[0], shortString.Length - 1);
        return System.Text.Encoding.Latin1.GetString(shortString.Slice(1, length));
    }

    private static void ReadExactly(Stream stream, Span<byte> data)
    {
        int read = 0;
        while (read < data.Length)
        {
            int count = stream.Read(data[read..]);
            if (count == 0) throw new EndOfStreamException("Unexpected end of map file.");
            read += count;
        }
    }
}
