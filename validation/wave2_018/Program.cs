using GameOfGeeM2.CSharp.Common;

CheckVector(1,
    [1, 1, 1, 2, 3, 4, 4],
    [0x82, 1, 0x01, 2, 3, 0x81, 4]);
CheckVector(2,
    [0x34, 0x12, 0x34, 0x12, 0x34, 0x12, 0x78, 0x56, 0xBC, 0x9A],
    [0x82, 0x34, 0x12, 0x00, 0x78, 0x56, 0x00, 0xBC, 0x9A]);
CheckVector(3,
    [1, 2, 3, 1, 2, 3, 4, 5, 6],
    [0x81, 1, 2, 3, 0x00, 4, 5, 6]);
CheckVector(4,
    [1, 2, 3, 4, 1, 2, 3, 4, 9, 8, 7, 6],
    [0x81, 1, 2, 3, 4, 0x00, 9, 8, 7, 6]);

// Scanline segmentation is preserved: each constant row gets its own packet.
byte[] twoRows = RLEUnit.EncodeRLE([7, 7, 7, 7], 2, 2, 1);
AssertBytes([0x81, 7, 0x81, 7], twoRows, "row boundary");

// The Delphi decoder copies the full final packet even when it overshoots the
// requested image pixel count. These vectors explicitly capture that edge.
byte[] expanded = new byte[2];
RLEUnit.DecodeRLE([0x81, 0xAA], expanded, 1, 1, 1);
AssertBytes([0xAA, 0xAA], expanded, "repeat overshoot");
byte[] literalOvershoot = new byte[2];
RLEUnit.DecodeRLE([0x01, 0x11, 0x22], literalOvershoot, 1, 1, 1);
AssertBytes([0x11, 0x22], literalOvershoot, "literal overshoot");

// Deterministic mixed-data round trips cover row restarts, repeats, literals,
// run splitting at 128 pixels, and all pixel widths supported by the unit.
var random = new Random(0x2018);
foreach (int bpp in Enumerable.Range(1, 4))
foreach (int width in new[] { 1, 2, 3, 7, 127, 128, 129, 257 })
foreach (int height in new[] { 1, 2, 5 })
{
    byte[] pixels = new byte[checked(width * height * bpp)];
    for (int p = 0; p < width * height; p++)
    {
        // Deliberately combine multi-pixel repeats with unique runs.
        int kind = (p / 5) % 3;
        for (int c = 0; c < bpp; c++)
            pixels[p * bpp + c] = kind == 0 ? (byte)(p / 5) : (byte)random.Next(256);
    }
    byte[] encoded = RLEUnit.EncodeRLE(pixels, width, height, bpp);
    byte[] decoded = new byte[pixels.Length];
    RLEUnit.DecodeRLE(encoded, decoded, width, height, bpp);
    AssertBytes(pixels, decoded, $"roundtrip bpp={bpp}, width={width}, height={height}");
}

Console.WriteLine("wave2_018 RLE vectors and round trips passed.");

static void CheckVector(int bpp, byte[] input, byte[] expected)
{
    int width = input.Length / bpp;
    byte[] actual = RLEUnit.EncodeRLE(input, width, 1, bpp);
    AssertBytes(expected, actual, $"fixed vector bpp={bpp}");
    byte[] decoded = new byte[input.Length];
    RLEUnit.DecodeRLE(expected, decoded, width, 1, bpp);
    AssertBytes(input, decoded, $"fixed vector decode bpp={bpp}");
}

static void AssertBytes(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, string name)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{name}: expected {Convert.ToHexString(expected)}, got {Convert.ToHexString(actual)}");
}
