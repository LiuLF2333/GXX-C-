using System.Buffers.Binary;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine.MapEnvironment;

static void Equal<T>(T expected, T actual, string label)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{label}: expected {expected}, got {actual}");
}

static byte[] LegacyHeader(int width, int height, byte version = 1)
{
    var bytes = new byte[52];
    BinaryPrimitives.WriteUInt16LittleEndian(bytes, checked((ushort)width));
    BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2), checked((ushort)height));
    bytes[4] = 15;
    bytes[28] = version;
    return bytes;
}

var legacy = new byte[52 + 12 * 2];
LegacyHeader(2, 1).CopyTo(legacy, 0);
BinaryPrimitives.WriteUInt16LittleEndian(legacy.AsSpan(52), 0x8001);
legacy[52 + 6] = 0x85;
BinaryPrimitives.WriteUInt16LittleEndian(legacy.AsSpan(64), 1);
BinaryPrimitives.WriteUInt16LittleEndian(legacy.AsSpan(68), 0x8000);
legacy[64 + 6] = 0x85;
var oldMap = EnvirMapDecoder.Decode(legacy);
Equal(MapFileFormat.Legacy, oldMap.Format, "legacy format");
Equal((byte)1, oldMap.GetCellFlag(0, 0), "legacy blocked background");
Equal((byte)2, oldMap.GetCellFlag(1, 0), "legacy foreground precedence");
Equal(2, oldMap.Doors.Count, "legacy doors");
Equal(oldMap.Doors[0].SharedStateGroup, oldMap.Doors[1].SharedStateGroup, "nearby door state sharing");
Equal((byte)5, oldMap.Doors[0].Index, "legacy door low bits");

var modern = new byte[54 + 15];
modern[0] = 16;
Encoding.ASCII.GetBytes("Map 2010 Ver 1.0").CopyTo(modern, 1);
BinaryPrimitives.WriteUInt16LittleEndian(modern.AsSpan(21), (ushort)(1 ^ 0xAA38));
BinaryPrimitives.WriteUInt16LittleEndian(modern.AsSpan(25), (ushort)(1 ^ 0xAA38));
BinaryPrimitives.WriteUInt16LittleEndian(modern.AsSpan(54), (ushort)(0x8000 ^ 0xAA38));
BinaryPrimitives.WriteUInt16LittleEndian(modern.AsSpan(56), (ushort)(0x2000 ^ 0xAA38));
BinaryPrimitives.WriteUInt16LittleEndian(modern.AsSpan(60), 0xAA38);
modern[54 + 8] = 0x82;
var decodedModern = EnvirMapDecoder.Decode(modern);
Equal(MapFileFormat.EnMap2010, decodedModern.Format, "2010 format");
Equal((byte)1, decodedModern.GetCellFlag(0, 0), "2010 xor obstacle marker");
Equal((byte)2, decodedModern.Doors.Single().Index, "2010 door marker");

var newMapBytes = new byte[52 + 14];
var newMapHeader = LegacyHeader(1, 1);
newMapHeader[18] = 13;
newMapHeader[19] = 10;
newMapHeader.CopyTo(newMapBytes, 0);
newMapBytes[52 + 6] = 0x81;
var decodedNewMap = EnvirMapDecoder.Decode(newMapBytes);
Equal(MapFileFormat.NewMap, decodedNewMap.Format, "new map format");
Equal((byte)1, decodedNewMap.Doors.Single().Index, "new map door marker");

var returned = new byte[52 + 36];
LegacyHeader(1, 1, version: 6).CopyTo(returned, 0);
returned[18] = 13;
returned[19] = 10;
BinaryPrimitives.WriteUInt16LittleEndian(returned.AsSpan(52), 0x8000);
returned[52 + 6] = 0x83;
var decodedReturn = EnvirMapDecoder.Decode(returned);
Equal(MapFileFormat.ReturnInternational, decodedReturn.Format, "return format");
Equal((byte)1, decodedReturn.GetCellFlag(0, 0), "return blocked flag");
Equal((byte)3, decodedReturn.Doors.Single().Index, "return door marker");

const int eiWidth = 2;
const int eiHeight = 2;
var ei = new byte[28 + eiWidth * eiHeight / 4 * 3 + eiWidth * eiHeight * 14];
BinaryPrimitives.WriteUInt16LittleEndian(ei.AsSpan(22), eiWidth);
BinaryPrimitives.WriteUInt16LittleEndian(ei.AsSpan(24), eiHeight);
var eiData = 28 + 3;
ei[eiData] = 0;
ei[eiData + 14] = 1;
ei[eiData + 14 + 9] = 0x84;
ei[eiData + 28] = 1;
ei[eiData + 42] = 0;
var decodedEi = EnvirMapDecoder.Decode(ei);
Equal(MapFileFormat.EiMap, decodedEi.Format, "EI format");
Equal((byte)1, decodedEi.GetCellFlag(0, 0), "EI zero flag blocks");
Equal((byte)0, decodedEi.GetCellFlag(1, 0), "EI one flag walkable");
Equal(1, decodedEi.Doors.Count, "EI door count");
Equal((byte)4, decodedEi.Doors[0].Index, "EI door marker");

// The Delphi EI detector validates 3*n/4 bytes but the loader seeks by floor(n/4)*3.
// Preserve that edge behavior for cell counts not divisible by four.
var oddEiCells = new byte[28 + (2 * 3 / 4) + 2 * 14];
BinaryPrimitives.WriteUInt16LittleEndian(oddEiCells.AsSpan(22), 2);
BinaryPrimitives.WriteUInt16LittleEndian(oddEiCells.AsSpan(24), 1);
oddEiCells[28] = 1;
oddEiCells[42] = 0;
var decodedOddEi = EnvirMapDecoder.Decode(oddEiCells);
Equal(MapFileFormat.EiMap, decodedOddEi.Format, "odd-cell EI format");
Equal((byte)1, decodedOddEi.GetCellFlag(1, 0), "odd-cell EI source seek behavior");

// EI maps use a dynamic source buffer, not the fixed one-million-cell arrays.
const int largeEiWidth = 1001;
const int largeEiHeight = 1000;
var largeEiCellCount = largeEiWidth * largeEiHeight;
var largeEiTileBytes = largeEiCellCount / 4 * 3;
var largeEi = new byte[28 + largeEiTileBytes + largeEiCellCount * 14];
BinaryPrimitives.WriteUInt16LittleEndian(largeEi.AsSpan(22), largeEiWidth);
BinaryPrimitives.WriteUInt16LittleEndian(largeEi.AsSpan(24), largeEiHeight);
var largeEiPayload = 28 + largeEiTileBytes;
largeEi[largeEiPayload + (largeEiCellCount - 1) * 14] = 1;
var decodedLargeEi = EnvirMapDecoder.Decode(largeEi);
Equal(MapFileFormat.EiMap, decodedLargeEi.Format, "large EI format");
Equal((byte)0, decodedLargeEi.GetCellFlag(largeEiWidth - 1, largeEiHeight - 1), "large EI final cell");

var truncated = LegacyHeader(1, 1);
try
{
    EnvirMapDecoder.Decode(truncated);
    throw new InvalidOperationException("truncated map should throw");
}
catch (InvalidDataException)
{
}

var elongated = new byte[52 + 1001 * 2 * 12];
LegacyHeader(1001, 2).CopyTo(elongated, 0);
var lastCell = 52 + ((1000 * 2) + 1) * 12;
BinaryPrimitives.WriteUInt16LittleEndian(elongated.AsSpan(lastCell + 4), 0x8000);
var decodedElongated = EnvirMapDecoder.Decode(elongated);
Equal(1001, decodedElongated.Width, "elongated map width");
Equal(2, decodedElongated.Height, "elongated map height");
Equal((byte)2, decodedElongated.GetCellFlag(1000, 1), "elongated map final cell");

var badDimensions = LegacyHeader(1001, 1000);
try
{
    EnvirMapDecoder.Decode(badDimensions);
    throw new InvalidOperationException("map over one million cells should throw");
}
catch (InvalidDataException)
{
}

Console.WriteLine("Envir map format and collision decoding checks passed.");
