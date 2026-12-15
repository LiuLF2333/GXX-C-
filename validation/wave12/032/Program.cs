using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Equal(uint expected, uint actual, string message)
{
    if (expected != actual) throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
}

static byte[] Bmp(int width, int height, ushort bits, uint compression, byte[] encoded, uint colorsUsed)
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    writer.Write(DibCodec.BmSignature);
    writer.Write((uint)(14 + 40 + colorsUsed * 4 + encoded.Length));
    writer.Write((ushort)0); writer.Write((ushort)0); writer.Write((uint)(14 + 40 + colorsUsed * 4));
    writer.Write((uint)40); writer.Write(width); writer.Write(height); writer.Write((ushort)1); writer.Write(bits);
    writer.Write(compression); writer.Write((uint)encoded.Length); writer.Write(0); writer.Write(0); writer.Write(colorsUsed); writer.Write(0);
    for (int i = 0; i < colorsUsed; i++)
    {
        writer.Write((byte)i); writer.Write((byte)i); writer.Write((byte)i); writer.Write((byte)0);
    }
    writer.Write(encoded);
    writer.Flush();
    return stream.ToArray();
}

// RLE8 bottom row uses encoded runs; top row uses a delta skip then an absolute run.
byte[] rle8Bytes = { 5, 1, 0, 0, 0, 2, 2, 0, 0, 3, 4, 5, 6, 0, 0, 0, 0, 1 };
var rle8 = DibCodec.LoadFromStream(new MemoryStream(Bmp(5, 2, 8, DibCodec.BiRle8, rle8Bytes, 256)));
Check(rle8.IsCompressed, "RLE8 stream remains compressed until pixel access");
Equal(0, rle8.GetPixel(0, 0), "RLE8 delta leaves skipped pixels clear");
Equal(4, rle8.GetPixel(2, 0), "RLE8 delta resumes at target x");
Equal(6, rle8.GetPixel(4, 0), "RLE8 absolute run final pixel");
Equal(1, rle8.GetPixel(4, 1), "RLE8 encoded bottom row");
Check(!rle8.IsCompressed && rle8.Compression == DibCodec.BiRgb && rle8.PixelData.Length == 16,
    "RLE8 read materializes a mutable bottom-up DIB buffer");

// Editing alone also decodes before writing, like TDIB.Changing(True).
var editOnly = DibCodec.LoadFromStream(new MemoryStream(Bmp(4, 1, 8, DibCodec.BiRle8,
    new byte[] { 4, 3, 0, 1 }, 256)));
editOnly.SetPixel(1, 0, 9);
Equal(9, editOnly.GetPixel(1, 0), "SetPixel updates a decoded RLE8 pixel");
Equal(3, editOnly.GetPixel(0, 0), "RLE8 edit preserves adjacent decoded pixels");
Check(!editOnly.IsCompressed, "SetPixel materializes compressed RLE8 image");

// RLE4 absolute mode packs high nibble first and aligns its 3-byte payload to a word.
var rle4 = DibCodec.LoadFromStream(new MemoryStream(Bmp(5, 1, 4, DibCodec.BiRle4,
    new byte[] { 0, 5, 0x12, 0x34, 0x50, 0, 0, 1 }, 16)));
Equal(1, rle4.GetPixel(0, 0), "RLE4 first absolute nibble");
Equal(5, rle4.GetPixel(4, 0), "RLE4 final absolute nibble");
rle4.SetPixel(1, 0, 9);
Equal(9, rle4.GetPixel(1, 0), "RLE4 SetPixel edits decoded nibble");
Equal(1, rle4.GetPixel(0, 0), "RLE4 adjacent nibble remains unchanged");

Console.WriteLine("Compressed DIB pixel checks passed.");
