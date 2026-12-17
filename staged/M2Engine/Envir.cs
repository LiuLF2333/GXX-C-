using System.Buffers.Binary;

namespace GameOfGeeM2.CSharp.M2Engine.MapEnvironment;

/// <summary>
/// The portable map-file portion of Envir.pas. The original TEnvirnoment,
/// object lists, doors, events, and map manager remain host/runtime concerns.
/// </summary>
public enum MapFileFormat
{
    Legacy,
    NewMap,
    ReturnInternational,
    EnMap2010,
    EiMap
}

public readonly record struct MapDoorMarker(int X, int Y, byte Index, int SharedStateGroup);

public sealed class DecodedMapFile
{
    internal DecodedMapFile(MapFileFormat format, int width, int height, byte[] cellFlags,
        IReadOnlyList<MapDoorMarker> doors)
    {
        Format = format;
        Width = width;
        Height = height;
        CellFlags = cellFlags;
        Doors = doors;
    }

    public MapFileFormat Format { get; }
    public int Width { get; }
    public int Height { get; }

    /// <summary>
    /// Delphi MapCellArray is column-major: index = x * Height + y.
    /// Values are 0 (normal), 1 (background/blocked), or 2 (foreground blocked).
    /// </summary>
    public ReadOnlyMemory<byte> CellFlags { get; }
    public IReadOnlyList<MapDoorMarker> Doors { get; }

    public byte GetCellFlag(int x, int y)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
            throw new ArgumentOutOfRangeException((uint)x >= (uint)Width ? nameof(x) : nameof(y));
        return CellFlags.Span[x * Height + y];
    }
}

/// <summary>
/// Decodes the five map layouts recognized by TEnvirnoment.DoLoadMapData.
/// File and Delphi runtime integration is deliberately left to the caller.
/// </summary>
public static class EnvirMapDecoder
{
    private const ushort XorWord = 0xAA38;
    private const int MapHeaderSize = 52;
    private const int EnMapHeaderSize = 54;
    private const int EiMapHeaderSize = 28;
    private const int EiMapTileInfoSize = 3;
    private const int LegacyUnitSize = 12;
    private const int NewUnitSize = 14;
    private const int ReturnUnitSize = 36;
    private const int EnUnitSize = 15;
    private const int EiUnitSize = 14;
    private const int MaxCellCount = 1_000_000;
    private static ReadOnlySpan<byte> NewMapTitle => "Map 2010 Ver 1.0"u8;

    public static DecodedMapFile Decode(ReadOnlySpan<byte> data)
    {
        // Envir.pas probes its 28-byte EI header before reading the ordinary
        // map header, so a valid 1x1 EI file can be shorter than 52 bytes.
        if (TryReadEiHeader(data, out var eiWidth, out var eiHeight, out var eiPayloadOffset))
            return DecodeUnits(data, MapFileFormat.EiMap, eiWidth, eiHeight, eiPayloadOffset, EiUnitSize,
                isEnMap: false, isEiMap: true);

        if (data.Length < MapHeaderSize)
            throw new InvalidDataException("Map file is shorter than its 52-byte header.");

        if (data.Length < EnMapHeaderSize)
            throw new InvalidDataException("Map file is shorter than the 54-byte EN header probe.");

        if (IsEnMapHeader(data))
        {
            var width = ReadUInt16(data, 21) ^ XorWord;
            var height = ReadUInt16(data, 25) ^ XorWord;
            return DecodeUnits(data, MapFileFormat.EnMap2010, width, height, EnMapHeaderSize, EnUnitSize,
                isEnMap: true, isEiMap: false);
        }

        var legacyWidth = ReadUInt16(data, 0);
        var legacyHeight = ReadUInt16(data, 2);
        var titleHasCrLf = data[18] == 13 && data[19] == 10;
        var version = data[28];
        if (titleHasCrLf && version == 6)
            return DecodeUnits(data, MapFileFormat.ReturnInternational, legacyWidth, legacyHeight,
                MapHeaderSize, ReturnUnitSize, isEnMap: false, isEiMap: false);
        if (titleHasCrLf)
            return DecodeUnits(data, MapFileFormat.NewMap, legacyWidth, legacyHeight,
                MapHeaderSize, NewUnitSize, isEnMap: false, isEiMap: false);
        return DecodeUnits(data, MapFileFormat.Legacy, legacyWidth, legacyHeight,
            MapHeaderSize, LegacyUnitSize, isEnMap: false, isEiMap: false);
    }

    private static bool TryReadEiHeader(ReadOnlySpan<byte> data, out int width, out int height, out int payloadOffset)
    {
        width = height = payloadOffset = 0;
        if (data.Length < EiMapHeaderSize)
            return false;
        for (var index = 0; index < 20; index++)
        {
            if (data[index] != 0)
                return false;
        }

        width = ReadUInt16(data, 22);
        height = ReadUInt16(data, 24);
        var eiCellCount = (long)width * height;
        var validatedTileBytes = eiCellCount * EiMapTileInfoSize / 4;
        var expectedLength = EiMapHeaderSize + validatedTileBytes + eiCellCount * EiUnitSize;
        // DoLoadMapData selects EI only when the exact file length matches this
        // layout. Apply that gate before rejecting dimensions or narrowing to int.
        if (data.Length != expectedLength || expectedLength > int.MaxValue)
            return false;

        // Delphi's EI path allocates a byte-sized nMapSize and then reads from an
        // integer-offset file. Keep its representable-length boundary without
        // applying the fixed one-million-entry cap used by the other map records.
        if (width <= 0 || height <= 0)
            throw new InvalidDataException($"Invalid EI map dimensions {width}x{height}.");

        var cellCount = checked((int)eiCellCount);
        // Preserve the source's slightly different seek calculation in LoadEIMapData.
        var loadTileBytes = checked(cellCount / 4 * EiMapTileInfoSize);
        payloadOffset = checked(EiMapHeaderSize + loadTileBytes);
        return true;
    }

    private static bool IsEnMapHeader(ReadOnlySpan<byte> data)
    {
        if (data.Length < EnMapHeaderSize || data[0] != NewMapTitle.Length)
            return false;
        return data.Slice(1, NewMapTitle.Length).SequenceEqual(NewMapTitle);
    }

    private static DecodedMapFile DecodeUnits(ReadOnlySpan<byte> data, MapFileFormat format,
        int width, int height, int payloadOffset, int unitSize, bool isEnMap, bool isEiMap)
    {
        if (!isEiMap)
            ValidateDimensions(width, height);
        var cellCount = checked(width * height);
        var payloadLength = checked(cellCount * unitSize);
        if (payloadOffset < 0 || data.Length - payloadOffset < payloadLength)
            throw new InvalidDataException($"Map payload is truncated for {width}x{height} {format} data.");

        var flags = new byte[cellCount];
        var doors = new List<MapDoorMarker>();
        var nextDoorGroup = 0;
        var payload = data.Slice(payloadOffset, payloadLength);
        for (var x = 0; x < width; x++)
        {
            var column = x * height;
            for (var y = 0; y < height; y++)
            {
                var index = column + y;
                var unit = payload.Slice(index * unitSize, unitSize);
                byte flag;
                byte doorIndex;
                if (isEiMap)
                {
                    // TEIMapInfo.btFlag bit 0 clear is blocked in the source loader.
                    flag = (unit[0] & 0x01) == 0 ? (byte)1 : (byte)0;
                    doorIndex = unit[9];
                }
                else if (isEnMap)
                {
                    var background = (ushort)(ReadUInt16(unit, 0) ^ XorWord);
                    var backgroundNot = (ushort)(ReadUInt16(unit, 2) ^ XorWord);
                    var foreground = (ushort)(ReadUInt16(unit, 6) ^ XorWord);
                    if (backgroundNot == 0x2000)
                        background |= 0x8000;
                    flag = (background & 0x8000) != 0 ? (byte)1 : (byte)0;
                    if ((foreground & 0x8000) != 0)
                        flag = 2;
                    doorIndex = unit[8];
                }
                else
                {
                    var background = ReadUInt16(unit, 0);
                    var foreground = ReadUInt16(unit, 4);
                    flag = (background & 0x8000) != 0 ? (byte)1 : (byte)0;
                    if ((foreground & 0x8000) != 0)
                        flag = 2;
                    doorIndex = unit[6];
                }

                flags[index] = flag;
                if ((doorIndex & 0x80) == 0 || (doorIndex & 0x7F) == 0)
                    continue;

                var doorId = (byte)(doorIndex & 0x7F);
                var group = 0;
                foreach (var previous in doors)
                {
                    if (Math.Abs(previous.X - x) <= 10 && Math.Abs(previous.Y - y) <= 10 && previous.Index == doorId)
                    {
                        group = previous.SharedStateGroup;
                        break;
                    }
                }
                if (group == 0)
                    group = ++nextDoorGroup;
                doors.Add(new MapDoorMarker(x, y, doorId, group));
            }
        }

        return new DecodedMapFile(format, width, height, flags, doors.AsReadOnly());
    }

    private static void ValidateDimensions(int width, int height)
    {
        // Envir.pas declares fixed map-format buffers as a million-cell maximum.
        // EI maps use a separately allocated buffer sized by their file header.
        if (width <= 0 || height <= 0 || (long)width * height > MaxCellCount)
            throw new InvalidDataException($"Invalid map dimensions {width}x{height}.");
    }

    private static ushort ReadUInt16(ReadOnlySpan<byte> data, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, sizeof(ushort)));
}

/*
 * Deliberately outside this first portable slice: the full TEnvirnoment actor and
 * item lists, door object lifecycle/ownership, weather/timer scheduling, quest/NPC
 * events, map route and gate managers, safe-area creation, random drop positions,
 * and the server's global M2 object graph. Those require the game host and are not
 * represented by no-op substitutes here.
 */
