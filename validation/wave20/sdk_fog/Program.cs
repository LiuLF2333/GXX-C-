using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static uint Read32(byte[] data, int offset) =>
    System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset, 4));

// The Delphi MMX instruction is PADD D: two independent wrapping 32-bit lanes.
byte[] source = Enumerable.Range(1, 16).Select(x => (byte)x).ToArray();
byte[] destination = Enumerable.Range(10, 16).Select(x => (byte)x).ToArray();
byte[] expected = (byte[])destination.Clone();
uint sourceLo = Read32(source, 0), sourceHi = Read32(source, 4);
uint destinationLo = Read32(expected, 0), destinationHi = Read32(expected, 4);
System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(expected.AsSpan(0, 4), unchecked(sourceLo + destinationLo));
System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(expected.AsSpan(4, 4), unchecked(sourceHi + destinationHi));
ClientSdkFog.FogCopy(source, 0, 0, 10, 1, destination, 0, 0, 16, 1, 255);
Check(destination.SequenceEqual(expected), "FogCopy adds two 32-bit lanes and leaves the sub-8-byte tail untouched");

// Negative destination origin advances the source origin; the source routine keeps the
// original source pitch before clipping, and does not reinterpret maxFog.
byte[] clippedSource = Enumerable.Range(0, 16).Select(x => (byte)x).ToArray();
byte[] clippedDestination = new byte[8];
ClientSdkFog.FogCopy(clippedSource, 0, 0, 16, 1, clippedDestination, -8, 0, 8, 1, 0);
Check(clippedDestination.SequenceEqual(clippedSource.AsSpan(8, 8).ToArray()),
    "FogCopy clips a negative destination X by advancing source X");

byte[] pixels = [5, 9, 77, 77, 4, 8, 77, 77];
byte[] mask = [1, 2, 0, 0, 3, 4, 0, 0];
byte[] lookup = new byte[256 * 256];
for (int fog = 0; fog < 256; fog++)
    for (int color = 0; color < 256; color++)
        lookup[(fog << 8) + color] = unchecked((byte)(fog ^ color));
ClientSdkFog.DrawFog(pixels, width: 2, height: 2, pitch: 4, mask, fogWidth: 4, lookup);
Check(pixels.SequenceEqual(new byte[] { 4, 11, 77, 77, 7, 12, 77, 77 }),
    "DrawFog transforms min(width,fogWidth) pixels per row and preserves pitch padding");

bool rejectedShortLookup = false;
try { ClientSdkFog.DrawFog(new byte[1], 1, 1, 1, new byte[1], 1, new byte[255]); }
catch (ArgumentException) { rejectedShortLookup = true; }
Check(rejectedShortLookup, "DrawFog requires a full 256x256 lookup table");

string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SDK.pas"));
Check(pascal.Contains("procedure FogCopy(PSource:Pbyte; ssx, ssy, swidth, sheight:integer; PDest:Pbyte; ddx, ddy, dwidth, dheight, maxfog:integer);", StringComparison.Ordinal),
    "source declares FogCopy with maxfog parameter");
Check(pascal.Contains("db $0F,$6F,$06", StringComparison.Ordinal) &&
      pascal.Contains("db $0F,$FE,$C8", StringComparison.Ordinal),
    "source uses MMX PADD D packed addition");
Check(pascal.Contains("mov   al, [edx+eax].byte // pColorLevel", StringComparison.Ordinal) &&
      pascal.Contains("{  case DarkLevel of", StringComparison.Ordinal),
    "DrawFog's lookup application exists while DarkLevel table initialization remains commented");

Console.WriteLine("Client SDK fog compatibility checks passed.");
