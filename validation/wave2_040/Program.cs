using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Equal<T>(T expected, T actual, string message) where T : IEquatable<T>
{
    if (!expected.Equals(actual)) throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
}

static void Throws<T>(Action action, string message) where T : Exception
{
    try { action(); } catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}: {message}");
}

static byte[] Bmp(int width, int height, ushort bitCount, uint compression, byte[] palette, byte[] pixels,
    uint imageSize = 0, byte[]? masks = null, bool core = false, uint colorsUsed = 0, uint offBitsAdjustment = 0)
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    writer.Write(DibCodec.BmSignature);
    int headerSize = core ? 12 : 40;
    int offset = 14 + headerSize + (masks?.Length ?? 0) + palette.Length + (int)offBitsAdjustment;
    writer.Write((uint)(offset + pixels.Length)); writer.Write((ushort)0); writer.Write((ushort)0); writer.Write((uint)offset);
    if (core)
    {
        writer.Write((uint)12); writer.Write((ushort)width); writer.Write((ushort)height); writer.Write((ushort)1); writer.Write(bitCount);
    }
    else
    {
        writer.Write((uint)40); writer.Write(width); writer.Write(height); writer.Write((ushort)1); writer.Write(bitCount);
        writer.Write(compression); writer.Write(imageSize == 0 ? (uint)pixels.Length : imageSize); writer.Write(0); writer.Write(0);
        writer.Write(colorsUsed); writer.Write(0);
    }
    if (masks is not null) writer.Write(masks);
    writer.Write(palette);
    if (offBitsAdjustment > 0) writer.Write(new byte[offBitsAdjustment]);
    writer.Write(pixels);
    writer.Flush(); return stream.ToArray();
}

static byte[] Palette(params (byte R, byte G, byte B)[] colors)
{
    var bytes = new byte[colors.Length * 4];
    for (int i = 0; i < colors.Length; i++)
    {
        bytes[i * 4] = colors[i].B; bytes[i * 4 + 1] = colors[i].G;
        bytes[i * 4 + 2] = colors[i].R; bytes[i * 4 + 3] = 0;
    }
    return bytes;
}

static byte[] MaskBytes(uint r, uint g, uint b)
{
    var result = new byte[12];
    BitConverter.GetBytes(r).CopyTo(result, 0); BitConverter.GetBytes(g).CopyTo(result, 4); BitConverter.GetBytes(b).CopyTo(result, 8);
    return result;
}

Check(Marshal.SizeOf<TDIBPixelFormat>() == 48, "TDIBPixelFormat ABI size");
Check(Marshal.SizeOf<TLocalDIBPixelFormat>() == 12, "local bit-mask ABI size");
Check(Marshal.SizeOf<TBGR>() == 3, "TBGR packed ABI size");
Check(Marshal.SizeOf<TBitmapInfoHeader>() == 40, "BITMAPINFOHEADER ABI size");
Check(Marshal.SizeOf<TBitmapCoreHeader>() == 12, "BITMAPCOREHEADER ABI size");
Check(Marshal.SizeOf<TBitmapFileHeader>() == 14, "BITMAPFILEHEADER ABI size");
Check(Marshal.SizeOf<TRGBQuad>() == 4, "RGBQUAD ABI size");
Check(Marshal.OffsetOf<TDIBPixelFormat>(nameof(TDIBPixelFormat.RBitCount)).ToInt32() == 12 &&
      Marshal.OffsetOf<TDIBPixelFormat>(nameof(TDIBPixelFormat.RShift)).ToInt32() == 24 &&
      Marshal.OffsetOf<TDIBPixelFormat>(nameof(TDIBPixelFormat.BBitCount2)).ToInt32() == 44, "pixel format field offsets");
Check(Marshal.OffsetOf<TBitmapFileHeader>(nameof(TBitmapFileHeader.OffBits)).ToInt32() == 10, "BMP pixel offset field");
Check(Marshal.OffsetOf<TRGBQuad>(nameof(TRGBQuad.Blue)).ToInt32() == 0 &&
      Marshal.OffsetOf<TRGBQuad>(nameof(TRGBQuad.Red)).ToInt32() == 2, "RGBQUAD native BGRA memory order");

Equal(4, DibCodec.GetStride(1, 1), "1bpp minimum row alignment");
Equal(4, DibCodec.GetStride(4, 5), "4bpp row alignment");
Equal(4, DibCodec.GetStride(8, 4), "8bpp row alignment");
Equal(4, DibCodec.GetStride(24, 1), "24bpp row alignment");
Equal(8, DibCodec.GetStride(32, 2), "32bpp row alignment");
Throws<ArgumentOutOfRangeException>(() => DibCodec.GetStride(8, -1), "negative dimensions rejected");

var pf565 = DibCodec.MakePixelFormatFromMasks(0xF800, 0x07E0, 0x001F);
Check(pf565.RBitMask == 0xF800 && pf565.GBitMask == 0x07E0 && pf565.BBitMask == 0x001F, "565 masks");
Check(DibCodec.GetRgb(pf565, DibCodec.PackRgb(pf565, 255, 128, 0)).Red == 255, "565 channel expansion");
Check(DibCodec.PackRgb(DibCodec.MakePixelFormat(8, 8, 8), 0x12, 0x34, 0x56) == 0x123456, "8:8:8 channel packing");

// OS/2 1bpp core header: RGBTRIPLE palette is normalized to RGBQUAD; pixel row is padded.
var corePalette = new byte[] { 0, 0, 0, 255, 255, 255 };
var core = DibCodec.LoadFromStream(new MemoryStream(Bmp(2, 1, 1, DibCodec.BiRgb, corePalette, new byte[] { 0x40, 0, 0, 0 }, core: true)));
Check(core.BitCount == 1 && core.ColorTable.Length == 2 && core.ColorTable[1].Red == 255 && core.ColorTable[1].Reserved == 0, "OS/2 palette conversion");
Equal(0u, core.GetPixel(0, 0), "1bpp MSB-first first pixel");
Equal(1u, core.GetPixel(1, 0), "1bpp MSB-first second pixel");
core.SetPixel(0, 0, 1); Equal(1u, core.GetPixel(1, 0), "1bpp adjacent edit preserves bits");

// Windows indexed 4-bit rows use high nibble for even x and retain DWORD padding.
var four = DibCodec.LoadFromStream(new MemoryStream(Bmp(3, 1, 4, DibCodec.BiRgb, Palette((0, 0, 0), (255, 0, 0), (0, 255, 0)), new byte[] { 0x12, 0x10, 0, 0 }, colorsUsed: 3)));
Equal(1u, four.GetPixel(0, 0), "4bpp high nibble"); Equal(2u, four.GetPixel(1, 0), "4bpp low nibble");
four.SetPixel(2, 0, 2); Equal(2u, four.GetPixel(1, 0), "4bpp adjacent edit preserves nibble");
Check(four.GetRgb(0, 0) == new DibRgb(255, 0, 0), "palette RGB order");

var eight = DibCodec.LoadFromStream(new MemoryStream(Bmp(2, 1, 8, DibCodec.BiRgb,
    Palette((0, 0, 0), (12, 34, 56)), new byte[] { 1, 0, 0, 0 }, colorsUsed: 2)));
Equal(1u, eight.GetPixel(0, 0), "8bpp palette index");
Check(eight.GetRgb(0, 0) == new DibRgb(12, 34, 56), "8bpp palette color");

// Delphi reads biClrUsed entries into a zeroed 256-color temporary and NewImage
// retains the full indexed palette table; short tables are zero-padded on save.
var shortFourBit = DibCodec.LoadFromStream(new MemoryStream(Bmp(1, 1, 4, DibCodec.BiRgb,
    Palette((0, 0, 0), (10, 20, 30)), new byte[] { 0x10, 0, 0, 0 }, colorsUsed: 2)));
Check(shortFourBit.ColorTable.Length == 16 && shortFourBit.ColorTable[1].Red == 10 &&
      shortFourBit.ColorTable[2].Blue == 0 && shortFourBit.ColorTable[2].Green == 0 &&
      shortFourBit.ColorTable[2].Red == 0 && shortFourBit.ColorTable[2].Reserved == 0 &&
      shortFourBit.ColorTable[15].Blue == 0 && shortFourBit.ColorTable[15].Green == 0 &&
      shortFourBit.ColorTable[15].Red == 0 && shortFourBit.ColorTable[15].Reserved == 0,
      "Delphi indexed image expands a short biClrUsed table to 16 zero-padded entries");
var shortFourBitSave = new MemoryStream(); DibCodec.SaveToStream(shortFourBit, shortFourBitSave);
byte[] shortFourBytes = shortFourBitSave.ToArray();
Equal(118u, BitConverter.ToUInt32(shortFourBytes, 10), "4bpp BMP pixel offset includes full 16-entry table");
Equal(122, shortFourBytes.Length, "4bpp BMP output writes full table before one padded row");
Check(shortFourBytes.AsSpan(62, 4).SequenceEqual(new byte[] { 0, 0, 0, 0 }),
      "unused palette entries serialize as zero RGBQUADs");

// Delphi consumes the specified colors-used bytes, then NewImage has no palette for
// true-color images, so the reserialized pixel offset starts immediately after header.
var trueColorWithClrUsed = DibCodec.LoadFromStream(new MemoryStream(Bmp(1, 1, 24, DibCodec.BiRgb,
    Palette((1, 2, 3)), new byte[] { 9, 8, 7, 0 }, colorsUsed: 1)));
Check(trueColorWithClrUsed.ColorTable.Length == 0, "true-color NewImage retains no palette");
var trueColorSave = new MemoryStream(); DibCodec.SaveToStream(trueColorWithClrUsed, trueColorSave);
byte[] trueColorBytes = trueColorSave.ToArray();
Equal(54u, BitConverter.ToUInt32(trueColorBytes, 10), "24bpp BMP output omits colors-used table");
Equal(58, trueColorBytes.Length, "24bpp output has header then row data");

// Positive height is bottom-up; negative height is read line-wise and normalized to the same Delphi buffer.
var bottomUp = DibCodec.LoadFromStream(new MemoryStream(Bmp(1, 2, 24, DibCodec.BiRgb, Array.Empty<byte>(), new byte[] { 0, 0, 255, 0, 0, 255, 0, 0 })));
Check(bottomUp.GetRgb(0, 0) == new DibRgb(0, 255, 0) && bottomUp.GetRgb(0, 1) == new DibRgb(255, 0, 0), "bottom-up row orientation");
var topDown = DibCodec.LoadFromStream(new MemoryStream(Bmp(1, -2, 24, DibCodec.BiRgb, Array.Empty<byte>(), new byte[] { 0, 0, 255, 0, 0, 255, 0, 0 })));
Check(topDown.SourceWasTopDown && topDown.GetRgb(0, 0) == new DibRgb(255, 0, 0) && topDown.GetRgb(0, 1) == new DibRgb(0, 255, 0), "top-down row normalization");
topDown.SetPixel(0, 0, 0x0000CC33); Check(topDown.GetRgb(0, 0) == new DibRgb(0x33, 0xCC, 0), "24bpp TColor packing");

var thirtyTwo = DibCodec.LoadFromStream(new MemoryStream(Bmp(1, 1, 32, DibCodec.BiRgb, Array.Empty<byte>(), new byte[] { 0, 0, 0, 0 })));
uint rgbWord = DibCodec.PackRgb(thirtyTwo.PixelFormat, 12, 34, 56);
thirtyTwo.SetPixel(0, 0, rgbWord);
Check(thirtyTwo.GetRgb(0, 0) == new DibRgb(12, 34, 56), "32bpp mask packing and channel extraction");

// 16-bit BI_BITFIELDS accepts canonical 565 and 555; 32-bit standard masks round-trip.
var bitfields565 = DibCodec.LoadFromStream(new MemoryStream(Bmp(1, 1, 16, DibCodec.BiBitfields, Array.Empty<byte>(), new byte[] { 0x00, 0xF8, 0, 0 }, masks: MaskBytes(0xF800, 0x07E0, 0x001F))));
Check(bitfields565.GetRgb(0, 0) == new DibRgb(255, 0, 0), "565 red pixel");
var bitfields555 = DibCodec.LoadFromStream(new MemoryStream(Bmp(1, 1, 16, DibCodec.BiBitfields, Array.Empty<byte>(), new byte[] { 0, 0x7C, 0, 0 }, masks: MaskBytes(0x7C00, 0x03E0, 0x001F))));
Check(bitfields555.GetRgb(0, 0).Red == 255, "555 red pixel");

// RLE payload is opaque encoded bytes sized from biSizeImage, as in TDIBSharedImage.ReadData.
var rle = DibCodec.LoadFromStream(new MemoryStream(Bmp(4, 1, 8, DibCodec.BiRle8, Palette((0, 0, 0), (255, 255, 255)), new byte[] { 4, 1, 0, 1 }, imageSize: 4, colorsUsed: 2)));
Check(rle.IsCompressed && rle.PixelData.AsSpan().SequenceEqual(new byte[] { 4, 1, 0, 1 }), "RLE data preserved byte-for-byte");
rle.SetPixel(0, 0, 1);
Check(!rle.IsCompressed && rle.GetPixel(0, 0) == 1, "compressed images materialize to editable BI_RGB pixels on write");

// BMP file offset is intentionally ignored by Delphi's LoadFromStream implementation.
var offsetIgnored = DibCodec.LoadFromStream(new MemoryStream(Bmp(1, 1, 24, DibCodec.BiRgb, Array.Empty<byte>(), new byte[] { 9, 8, 7, 0 }, offBitsAdjustment: 5)));
Check(offsetIgnored.GetRgb(0, 0) == new DibRgb(0, 0, 0), "bfOffBits ignored as in source");

var save = new MemoryStream(); DibCodec.SaveToStream(bitfields565, save); save.Position = 0;
var roundTrip = DibCodec.LoadFromStream(save);
Check(roundTrip.Width == 1 && roundTrip.Height == 1 && roundTrip.BitCount == 16 && roundTrip.GetRgb(0, 0) == new DibRgb(255, 0, 0), "BMP save/load roundtrip preserves masks and pixel data");

Throws<InvalidDataException>(() => DibCodec.LoadFromStream(new MemoryStream(new byte[] { 0x42, 0x4D, 0, 0 })), "truncated BMP file header rejected");
Throws<InvalidDataException>(() => DibCodec.LoadFromStream(new MemoryStream(new byte[] { 0x4D, 0x42, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 })), "bad BMP signature rejected");
Throws<InvalidDataException>(() => DibCodec.ReadDib(new MemoryStream(new byte[] { 1, 2, 3 })), "short DIB header length rejected");
Throws<InvalidDataException>(() => DibCodec.LoadFromStream(new MemoryStream(Bmp(1, 1, 16, DibCodec.BiBitfields, Array.Empty<byte>(), new byte[] { 0, 0, 0, 0 }, masks: MaskBytes(0xF000, 0x00F0, 0x000F)))), "noncanonical 16-bit masks rejected");
Throws<InvalidDataException>(() => DibCodec.LoadFromStream(new MemoryStream(Bmp(1, 1, 24, 4, Array.Empty<byte>(), new byte[] { 0, 0, 0, 0 }))), "unsupported compression rejected");

Console.WriteLine("DIB ABI, pixel layout and stream checks passed.");
