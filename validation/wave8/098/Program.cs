using System.Buffers.Binary;
using GameOfGeeM2.CSharp.ClientHge;

static void Equal<T>(T expected, T actual, string label)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{label}: expected {expected}, got {actual}");
}

static byte[] Header(int width, int height, byte version = 0, bool newMap = false)
{
    byte[] bytes = new byte[54];
    BinaryPrimitives.WriteUInt16LittleEndian(bytes, (ushort)width);
    BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2), (ushort)height);
    if (newMap)
    {
        bytes[18] = 13;
        bytes[19] = 10;
    }
    bytes[28] = version;
    return bytes;
}

static MapHeaderInfo ReadHeader(byte[] bytes) => MapFileCodec.ReadHeader(new OneByteReadStream(bytes));

Equal(12, MapFileCodec.RecordSize(MapFormat.Standard), "standard packed size");
Equal(14, MapFileCodec.RecordSize(MapFormat.New), "new packed size");
Equal(36, MapFileCodec.RecordSize(MapFormat.Return), "return packed size");
Equal(15, MapFileCodec.RecordSize(MapFormat.Korean), "Korean packed size");

byte[] standard = [0x34, 0x12, 0x78, 0x56, 0xBC, 0x9A, 7, 8, 9, 10, 11, 12];
MapCell standardCell = MapFileCodec.ReadCell(new OneByteReadStream(standard), MapFormat.Standard);
Equal(0x1234, standardCell.BackgroundImage, "standard background");
Equal((ushort)0x5678, standardCell.MiddleImage, "standard middle");
Equal((ushort)0x9ABC, standardCell.ForegroundImage, "standard foreground");
Equal((byte)7, standardCell.DoorIndex, "standard door index");
Equal((byte)12, standardCell.Light, "standard light");

byte[] newer = [0x01, 0, 0x02, 0, 0x03, 0, 0, 0, 0, 0, 0, 0, 0xA1, 0xB2];
MapCell newCell = MapFileCodec.ReadCell(new OneByteReadStream(newer), MapFormat.New);
Equal((byte)0xA1, newCell.UnitBackgroundImage, "new unit background");
Equal((byte)0xB2, newCell.UnitMiddleImage, "new unit middle");

byte[] returned = new byte[36];
returned[14] = 0xCD;
returned[15] = 0xAB;
returned[21] = 31;
returned[22] = 32;
returned[23] = 33;
MapCell returnCell = MapFileCodec.ReadCell(new OneByteReadStream(returned), MapFormat.Return);
Equal((ushort)0xABCD, returnCell.AnimationTiles, "return animation tile index");
Equal((byte)31, returnCell.AnimationTilesFrame, "return animation frame");
Equal((byte)32, returnCell.AnimationTilesTick, "return animation tick");
Equal((byte)33, returnCell.AnimationType, "return animation type");

byte[] korean = new byte[15];
BinaryPrimitives.WriteUInt16LittleEndian(korean, 0x1111);
BinaryPrimitives.WriteUInt16LittleEndian(korean.AsSpan(2), 0x2000 ^ 0xAA38);
BinaryPrimitives.WriteUInt16LittleEndian(korean.AsSpan(4), 0x2222 ^ 0xAA38);
BinaryPrimitives.WriteUInt16LittleEndian(korean.AsSpan(6), 0x3333 ^ 0xAA38);
korean[8] = 0x81;
MapCell koreanCell = MapFileCodec.ReadCell(new OneByteReadStream(korean), MapFormat.Korean);
Equal((ushort)(0x1111 ^ 0xAA38), (ushort)koreanCell.BackgroundImage, "Korean xor background");
Equal((ushort)0x2222, koreanCell.MiddleImage, "Korean xor middle");
Equal((ushort)0x3333, koreanCell.ForegroundImage, "Korean xor foreground");
Equal((ushort)0x2000, (ushort)(MapFileCodec.LastKoreanBkImageNot ^ 0xAA38), "Korean walkability side channel");

byte[] legendTile = [4, 0x34, 0x12];
Legend3Tile tile = MapFileCodec.ReadLegend3Tile(new OneByteReadStream(legendTile));
Equal((byte)4, tile.FileIndex, "Legend3 tile file index");
Equal((ushort)0x1234, tile.TileIndex, "Legend3 tile index");

byte[] legendCellBytes = Enumerable.Range(0, 14).Select(static i => (byte)i).ToArray();
Legend3Cell legendCell = MapFileCodec.ReadLegend3Cell(new OneByteReadStream(legendCellBytes));
Equal((ushort)0x0605, legendCell.Object1, "Legend3 object 1");
Equal((ushort)0x0807, legendCell.Object2, "Legend3 object 2");
Equal((ushort)0x0C0B, legendCell.LightOrEvent, "Legend3 light/event");
Equal((byte)13, legendCell.LightOrEvent1, "Legend3 trailing byte");

MapHeaderInfo standardHeader = ReadHeader(Header(321, 123));
Equal(MapFormat.Standard, standardHeader.Format, "standard header format");
Equal(321, standardHeader.Width, "standard header width");
Equal(123, standardHeader.Height, "standard header height");
Equal(52, standardHeader.DataOffset, "standard data offset");

MapHeaderInfo newHeader = ReadHeader(Header(64, 48, newMap: true));
Equal(MapFormat.New, newHeader.Format, "new header format");
Equal(52, newHeader.DataOffset, "new data offset");
Equal(MapFormat.Return, ReadHeader(Header(64, 48, version: 6)).Format, "return header format");

byte[] koreanHeader = new byte[54];
const string koreanTitle = "Map 2010 Ver 1.0";
koreanHeader[0] = (byte)koreanTitle.Length;
System.Text.Encoding.Latin1.GetBytes(koreanTitle).CopyTo(koreanHeader, 1);
BinaryPrimitives.WriteUInt16LittleEndian(koreanHeader.AsSpan(21), (ushort)(40 ^ 0xAA38));
BinaryPrimitives.WriteUInt16LittleEndian(koreanHeader.AsSpan(25), (ushort)(30 ^ 0xAA38));
MapHeaderInfo koreanHeaderInfo = ReadHeader(koreanHeader);
Equal(MapFormat.Korean, koreanHeaderInfo.Format, "Korean header format");
Equal(40, koreanHeaderInfo.Width, "Korean decoded width");
Equal(30, koreanHeaderInfo.Height, "Korean decoded height");
Equal(54, koreanHeaderInfo.DataOffset, "Korean data offset");

byte[] legendHeader = new byte[89]; // Delphi 10.3 TEIMapHeader (30) + tile plane (3) + info plane (56)
BinaryPrimitives.WriteUInt16LittleEndian(legendHeader.AsSpan(22), 2);
BinaryPrimitives.WriteUInt16LittleEndian(legendHeader.AsSpan(24), 2);
MapHeaderInfo legendHeaderInfo = ReadHeader(legendHeader);
Equal(MapFormat.Legend3, legendHeaderInfo.Format, "Legend3 header format");
Equal(30, legendHeaderInfo.DataOffset, "Legend3 data offset");

try
{
    MapFileCodec.ReadCell(new OneByteReadStream([1, 2]), MapFormat.Standard);
    throw new InvalidOperationException("truncated packed cell unexpectedly succeeded");
}
catch (EndOfStreamException)
{
}

Console.WriteLine("MapUnit packed record/header checks passed.");

sealed class OneByteReadStream(byte[] bytes) : MemoryStream(bytes, writable: false)
{
    public override int Read(Span<byte> buffer) => base.Read(buffer[..Math.Min(buffer.Length, 1)]);
    public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, 1));
}
