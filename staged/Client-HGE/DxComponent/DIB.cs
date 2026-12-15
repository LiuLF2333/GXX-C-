// Behavior slice of Client-HGE/DxComponent/DIB.pas: packed Windows/OS2 DIB records,
// pixel packing, indexed palettes, row layout, and BMP/DIB stream loading/saving.
// VCL/GDI handles, palettes, effects and drawing remain renderer-host responsibilities.
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TDIBPixelFormat
{
    public uint RBitMask, GBitMask, BBitMask;
    public uint RBitCount, GBitCount, BBitCount;
    public uint RShift, GShift, BShift;
    public uint RBitCount2, GBitCount2, BBitCount2;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TLocalDIBPixelFormat
{
    public uint RBitMask, GBitMask, BBitMask;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TBGR
{
    public byte B, G, R;
}

[StructLayout(LayoutKind.Sequential, Pack = 4, Size = 40)]
public struct TBitmapInfoHeader
{
    public uint Size;
    public int Width, Height;
    public ushort Planes, BitCount;
    public uint Compression, SizeImage;
    public int XPelsPerMeter, YPelsPerMeter;
    public uint ClrUsed, ClrImportant;
}

[StructLayout(LayoutKind.Sequential, Pack = 2, Size = 12)]
public struct TBitmapCoreHeader
{
    public uint Size;
    public ushort Width, Height, Planes, BitCount;
}

[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 14)]
public struct TBitmapFileHeader
{
    public ushort Type;
    public uint Size;
    public ushort Reserved1, Reserved2;
    public uint OffBits;
}

[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 4)]
public struct TRGBQuad
{
    // Native TRGBQuad memory order is rgbBlue, rgbGreen, rgbRed, rgbReserved.
    public byte Blue, Green, Red, Reserved;
    public TRGBQuad(byte red, byte green, byte blue, byte reserved = 0)
    { Blue = blue; Green = green; Red = red; Reserved = reserved; }
}

public readonly record struct DibRgb(byte Red, byte Green, byte Blue);

public interface IDibFileHost
{
    Stream OpenRead(string path);
    Stream OpenWrite(string path);
}

/// <summary>Host boundary for creating renderer/GDI textures from a parsed DIB image.</summary>
public interface IDibRendererAdapter
{
    void Upload(TDibBitmapImage image);
}

public sealed class TDibBitmapImage
{
    private uint _compression;
    private uint _declaredSizeImage;
    private byte[] _pixelData;

    internal TDibBitmapImage(int width, int height, int bitCount, uint compression, uint declaredSizeImage,
        TDIBPixelFormat pixelFormat, TRGBQuad[] palette, byte[] pixelData, bool sourceWasTopDown)
    {
        Width = width; Height = height; BitCount = bitCount; _compression = compression;
        _declaredSizeImage = declaredSizeImage; PixelFormat = pixelFormat; ColorTable = palette;
        _pixelData = pixelData; SourceWasTopDown = sourceWasTopDown;
    }

    public int Width { get; }
    public int Height { get; }
    public int BitCount { get; }
    /// <summary>BI_RGB, BI_RLE8, BI_RLE4, or BI_BITFIELDS.</summary>
    public uint Compression => _compression;
    public uint DeclaredSizeImage => _declaredSizeImage;
    public TDIBPixelFormat PixelFormat { get; }
    public TRGBQuad[] ColorTable { get; }
    /// <summary>Raw DIB bytes; uncompressed rows use bottom-up DWORD-aligned stride.</summary>
    public byte[] PixelData => _pixelData;
    /// <summary>Original biHeight sign. PixelData is normalized to the Delphi bottom-up buffer.</summary>
    public bool SourceWasTopDown { get; }
    public bool IsCompressed => Compression is DibCodec.BiRle4 or DibCodec.BiRle8;
    public bool IsEmpty => Width == 0 || Height == 0;
    public int Stride => DibCodec.GetStride(BitCount, Width);
    public int PixelDataSize => PixelData.Length;

    /// <summary>Gets the palette index or packed RGB value for a logical top-origin coordinate.</summary>
    public uint GetPixel(int x, int y)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return 0;
        EnsureDecoded();
        int row = checked((Height - 1 - y) * Stride);
        return BitCount switch
        {
            1 => (uint)((_pixelData[row + (x >> 3)] >> (7 - (x & 7))) & 1),
            4 => (uint)((_pixelData[row + (x >> 1)] >> ((x & 1) == 0 ? 4 : 0)) & 15),
            8 => _pixelData[row + x],
            16 => ReadU16(_pixelData, row + x * 2),
            // Delphi TColor/DWord convention is 0x00BBGGRR while the packed memory is B,G,R.
            24 => (uint)(_pixelData[row + x * 3 + 2] | _pixelData[row + x * 3 + 1] << 8 | _pixelData[row + x * 3] << 16),
            32 => ReadU32(_pixelData, row + x * 4),
            _ => 0
        };
    }

    public DibRgb GetRgb(int x, int y)
    {
        uint pixel = GetPixel(x, y);
        if (BitCount <= 8)
        {
            if (pixel >= ColorTable.Length) return default;
            var entry = ColorTable[pixel];
            return new(entry.Red, entry.Green, entry.Blue);
        }
        if (BitCount == 24) return new((byte)pixel, (byte)(pixel >> 8), (byte)(pixel >> 16));
        return DibCodec.GetRgb(PixelFormat, pixel);
    }

    /// <summary>Sets a logical top-origin pixel. Packed 1/4-bit edits preserve adjacent pixels.</summary>
    public void SetPixel(int x, int y, uint value)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return;
        EnsureDecoded();
        int row = checked((Height - 1 - y) * Stride);
        switch (BitCount)
        {
            case 1:
            {
                int i = row + (x >> 3), shift = 7 - (x & 7);
                _pixelData[i] = (byte)(((uint)_pixelData[i] & ~(1u << shift)) | ((value & 1u) << shift));
                break;
            }
            case 4:
            {
                int i = row + (x >> 1), shift = (x & 1) == 0 ? 4 : 0;
                _pixelData[i] = (byte)(((uint)_pixelData[i] & ~(15u << shift)) | ((value & 15u) << shift));
                break;
            }
            case 8: _pixelData[row + x] = (byte)value; break;
            case 16: WriteU16(_pixelData, row + x * 2, (ushort)value); break;
            case 24:
                _pixelData[row + x * 3] = (byte)(value >> 16);
                _pixelData[row + x * 3 + 1] = (byte)(value >> 8);
                _pixelData[row + x * 3 + 2] = (byte)value;
                break;
            case 32: WriteU32(_pixelData, row + x * 4, value); break;
        }
    }

    /// <summary>Materializes RLE4/RLE8 data as the mutable bottom-up pixel buffer used by TDIB.</summary>
    private void EnsureDecoded()
    {
        if (!IsCompressed) return;
        if ((Compression == DibCodec.BiRle8 && BitCount != 8) || (Compression == DibCodec.BiRle4 && BitCount != 4))
            throw new InvalidDataException("RLE compression does not match the DIB bit depth.");

        int stride = Stride;
        byte[] decoded = new byte[checked(stride * Height)];
        DibCodec.DecodeRle(PixelData, decoded, Width, Height, BitCount);
        _pixelData = decoded;
        _compression = DibCodec.BiRgb;
        _declaredSizeImage = checked((uint)decoded.Length);
    }

    public void UploadTo(IDibRendererAdapter renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        renderer.Upload(this);
    }

    private static ushort ReadU16(byte[] data, int offset) => (ushort)(data[offset] | data[offset + 1] << 8);
    private static uint ReadU32(byte[] data, int offset) => (uint)(data[offset] | data[offset + 1] << 8 | data[offset + 2] << 16 | data[offset + 3] << 24);
    private static void WriteU16(byte[] data, int offset, ushort value) { data[offset] = (byte)value; data[offset + 1] = (byte)(value >> 8); }
    private static void WriteU32(byte[] data, int offset, uint value) { data[offset] = (byte)value; data[offset + 1] = (byte)(value >> 8); data[offset + 2] = (byte)(value >> 16); data[offset + 3] = (byte)(value >> 24); }
}

/// <summary>Record layout, pixel conversion and BMP/DIB stream codec from DelphiX DIB.pas.</summary>
public static class DibCodec
{
    public const uint BiRgb = 0, BiRle8 = 1, BiRle4 = 2, BiBitfields = 3;
    public const ushort BmSignature = 0x4D42;
    private const int BitmapFileHeaderSize = 14;
    private const int BitmapInfoHeaderSize = 40;
    private const int BitmapCoreHeaderSize = 12;
    private const int MaxPixelBufferBytes = 512 * 1024 * 1024;

    public static int GetStride(int bitCount, int width)
    {
        if (width < 0 || bitCount <= 0) throw new ArgumentOutOfRangeException();
        long bits = checked((long)width * bitCount);
        long stride = ((bits + 31) >> 5) * 4;
        if (stride > int.MaxValue) throw new InvalidDataException("DIB row stride is too large.");
        return (int)stride;
    }

    /// <summary>Decodes a Windows RLE4/RLE8 stream into a bottom-up, DWORD-aligned DIB buffer.</summary>
    internal static void DecodeRle(byte[] encoded, byte[] decoded, int width, int height, int bitCount)
    {
        if (bitCount is not (4 or 8) || width <= 0 || height <= 0)
            throw new InvalidDataException("RLE data has invalid dimensions or bit depth.");
        int stride = GetStride(bitCount, width);
        ArgumentNullException.ThrowIfNull(encoded);
        ArgumentNullException.ThrowIfNull(decoded);
        if (decoded.Length != checked(stride * height)) throw new ArgumentException("Decoded buffer length is incorrect.", nameof(decoded));

        int offset = 0, x = 0, y = 0;
        bool ended = false;
        while (offset < encoded.Length)
        {
            Require(2);
            int count = encoded[offset++], value = encoded[offset++];
            if (count != 0)
            {
                EnsurePosition(x, y);
                if (count > width - x) throw new InvalidDataException($"RLE run of {count} pixels at ({x}, {y}) exceeds the row width {width}.");
                for (int i = 0; i < count; i++)
                    Put(x++, y, bitCount == 8 ? value : ((i & 1) == 0 ? value >> 4 : value) & 15);
                continue;
            }

            switch (value)
            {
                case 0: // end of line
                    x = 0;
                    if (y < height) y++;
                    break;
                case 1: // end of bitmap
                    ended = true;
                    offset = encoded.Length;
                    break;
                case 2: // delta
                    Require(2);
                    x = checked(x + encoded[offset++]);
                    y = checked(y + encoded[offset++]);
                    EnsurePosition(x, y);
                    break;
                default: // absolute mode
                {
                    int literalCount = value;
                    EnsurePosition(x, y);
                    if (literalCount > width - x) throw new InvalidDataException("RLE literal exceeds the row width.");
                    if (bitCount == 8)
                    {
                        Require(literalCount);
                        for (int i = 0; i < literalCount; i++) Put(x++, y, encoded[offset++]);
                        if ((literalCount & 1) != 0) RequireAndSkip(1);
                    }
                    else
                    {
                        int literalBytes = (literalCount + 1) >> 1;
                        Require(literalBytes);
                        for (int i = 0; i < literalCount; i++)
                        {
                            int packed = encoded[offset + (i >> 1)];
                            Put(x++, y, (i & 1) == 0 ? packed >> 4 : packed & 15);
                        }
                        offset += literalBytes;
                        if ((literalBytes & 1) != 0) RequireAndSkip(1);
                    }
                    break;
                }
            }
        }
        if (!ended) throw new InvalidDataException("RLE stream has no end-of-bitmap marker.");

        void Put(int px, int py, int pixel)
        {
            int row = py * stride;
            if (bitCount == 8) decoded[row + px] = (byte)pixel;
            else
            {
                int index = row + (px >> 1), shift = (px & 1) == 0 ? 4 : 0;
                decoded[index] = (byte)((decoded[index] & ~(15 << shift)) | (pixel << shift));
            }
        }

        void EnsurePosition(int px, int py)
        {
            if ((uint)px >= (uint)width || (uint)py >= (uint)height)
                throw new InvalidDataException("RLE command moves outside the image bounds.");
        }

        void Require(int length)
        {
            if (length < 0 || offset > encoded.Length - length) throw new InvalidDataException("RLE data is truncated.");
        }

        void RequireAndSkip(int length)
        {
            Require(length);
            offset += length;
        }
    }

    public static TDIBPixelFormat MakePixelFormat(int redBits, int greenBits, int blueBits)
    {
        if (redBits < 0 || greenBits < 0 || blueBits < 0 || redBits > 8 || greenBits > 8 || blueBits > 8 || redBits + greenBits + blueBits > 32)
            throw new ArgumentOutOfRangeException(nameof(redBits), "Channel widths must form a packed 32-bit pixel.");
        uint Mask(int bits) => bits == 32 ? uint.MaxValue : bits == 0 ? 0 : (1u << bits) - 1;
        return new TDIBPixelFormat
        {
            RBitMask = unchecked(Mask(redBits) << (greenBits + blueBits)),
            GBitMask = unchecked(Mask(greenBits) << blueBits), BBitMask = Mask(blueBits),
            RBitCount = (uint)redBits, GBitCount = (uint)greenBits, BBitCount = (uint)blueBits,
            RBitCount2 = (uint)(8 - redBits), GBitCount2 = (uint)(8 - greenBits), BBitCount2 = (uint)(8 - blueBits),
            RShift = (uint)(greenBits + blueBits - (8 - redBits)),
            GShift = (uint)(blueBits - (8 - greenBits)), BShift = (uint)(8 - blueBits)
        };
    }

    /// <summary>Matches Delphi's mask helper: count the first contiguous run of set bits in each mask.</summary>
    public static TDIBPixelFormat MakePixelFormatFromMasks(uint redMask, uint greenMask, uint blueMask) =>
        MakePixelFormat(FirstRunLength(redMask), FirstRunLength(greenMask), FirstRunLength(blueMask));

    public static uint PackRgb(TDIBPixelFormat format, byte red, byte green, byte blue) =>
        (((uint)red << (int)format.RShift) & format.RBitMask) |
        (((uint)green << (int)format.GShift) & format.GBitMask) |
        (((uint)blue >> (int)format.BShift) & format.BBitMask);

    public static DibRgb GetRgb(TDIBPixelFormat format, uint color)
    {
        uint redPart = (color & format.RBitMask) >> (int)format.RShift;
        uint greenPart = (color & format.GBitMask) >> (int)format.GShift;
        uint bluePart = (color & format.BBitMask) << (int)format.BShift;
        redPart |= redPart >> (int)format.RBitCount2;
        greenPart |= greenPart >> (int)format.GBitCount2;
        bluePart |= bluePart >> (int)format.BBitCount2;
        byte red = (byte)redPart, green = (byte)greenPart, blue = (byte)bluePart;
        return new(red, green, blue);
    }

    public static TDibBitmapImage LoadFromFile(string path, IDibFileHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        using Stream stream = host.OpenRead(path);
        return LoadFromStream(stream);
    }

    public static void SaveToFile(TDibBitmapImage image, string path, IDibFileHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        using Stream stream = host.OpenWrite(path);
        SaveToStream(image, stream);
    }

    /// <summary>Loads a BMP file. Like the source unit, bfOffBits and bfSize are ignored.</summary>
    public static TDibBitmapImage LoadFromStream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        Span<byte> fileHeader = stackalloc byte[BitmapFileHeaderSize];
        int got = ReadAtMost(stream, fileHeader);
        if (got == 0) return EmptyImage();
        if (got != BitmapFileHeaderSize || U16(fileHeader, 0) != BmSignature) throw InvalidDib();
        return ReadDib(stream);
    }

    /// <summary>Reads the raw BITMAPINFOHEADER/OS2 COREHEADER body without a 14-byte BM header.</summary>
    public static TDibBitmapImage ReadDib(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        Span<byte> sizeBytes = stackalloc byte[4];
        int sizeRead = ReadAtMost(stream, sizeBytes);
        if (sizeRead == 0) return EmptyImage();
        if (sizeRead != 4) throw InvalidDib();
        uint headerSize = U32(sizeBytes, 0);
        if (headerSize is not (BitmapCoreHeaderSize or BitmapInfoHeaderSize)) throw InvalidDib();

        bool isOs2 = headerSize == BitmapCoreHeaderSize;
        int width, signedHeight, bitCount;
        uint compression = BiRgb, imageSize = 0, colorsUsed = 0;
        uint redMask = 0, greenMask = 0, blueMask = 0;
        if (isOs2)
        {
            Span<byte> rest = stackalloc byte[BitmapCoreHeaderSize - 4]; ReadExact(stream, rest);
            width = U16(rest, 0); signedHeight = U16(rest, 2); bitCount = U16(rest, 6);
        }
        else
        {
            Span<byte> rest = stackalloc byte[BitmapInfoHeaderSize - 4]; ReadExact(stream, rest);
            width = I32(rest, 0); signedHeight = I32(rest, 4); bitCount = U16(rest, 10);
            compression = U32(rest, 12); imageSize = U32(rest, 16); colorsUsed = U32(rest, 28);
        }

        if (width <= 0 || signedHeight == 0 || signedHeight == int.MinValue || bitCount is not (1 or 4 or 8 or 16 or 24 or 32)) throw InvalidDib();
        bool topDown = signedHeight < 0;
        int height = Math.Abs(signedHeight);
        uint rleExpected = bitCount == 4 ? BiRle4 : BiRle8;
        if (isOs2) compression = BiRgb;
        if (compression == BiBitfields)
        {
            Span<byte> masks = stackalloc byte[12]; ReadExact(stream, masks);
            redMask = U32(masks, 0); greenMask = U32(masks, 4); blueMask = U32(masks, 8);
        }
        TDIBPixelFormat pixelFormat = compression == BiBitfields
            ? MakePixelFormatFromMasks(redMask, greenMask, blueMask)
            : bitCount == 16 ? MakePixelFormat(5, 5, 5) : MakePixelFormat(8, 8, 8);
        ValidateFormat(bitCount, pixelFormat);

        uint paletteCount = colorsUsed;
        if (paletteCount == 0 && bitCount <= 8) paletteCount = 1u << bitCount;
        paletteCount = Math.Min(paletteCount, 256);
        // Delphi NewImage always allocates a fixed palette for indexed images and
        // none for true-color images, regardless of biClrUsed. The source first
        // reads biClrUsed into a zeroed 256-entry temporary palette, then copies
        // NewImage's fixed number of entries from that temporary table.
        var palette = new TRGBQuad[PaletteCountForBitCount(bitCount)];
        if (paletteCount > 0)
        {
            int entrySize = isOs2 ? 3 : 4;
            byte[] entries = new byte[checked((int)paletteCount * entrySize)]; ReadExact(stream, entries);
            for (int i = 0; i < Math.Min(entries.Length / entrySize, palette.Length); i++)
            {
                int offset = i * entrySize;
                if (isOs2) palette[i] = new TRGBQuad(entries[offset + 2], entries[offset + 1], entries[offset], 0);
                else palette[i] = new TRGBQuad(entries[offset + 2], entries[offset + 1], entries[offset], entries[offset + 3]);
            }
        }

        int stride = GetStride(bitCount, width);
        long uncompressedLength = checked((long)stride * height);
        if (uncompressedLength > MaxPixelBufferBytes) throw new InvalidDataException("DIB pixel buffer exceeds the configured safety limit.");
        byte[] pixels;
        if (compression is BiRle4 or BiRle8)
        {
            if (compression != rleExpected || imageSize > MaxPixelBufferBytes) throw InvalidDib();
            pixels = new byte[checked((int)imageSize)]; ReadExact(stream, pixels);
        }
        else if (compression is BiRgb or BiBitfields)
        {
            pixels = new byte[(int)uncompressedLength];
            byte[] row = new byte[stride];
            for (int sourceY = 0; sourceY < height; sourceY++)
            {
                ReadExact(stream, row);
                int physicalY = topDown ? height - 1 - sourceY : sourceY;
                Buffer.BlockCopy(row, 0, pixels, physicalY * stride, stride);
            }
        }
        else throw InvalidDib();

        // TDIBSharedImage.NewImage only emits BITFIELDS for 16/32-bit images.
        if (compression == BiBitfields && bitCount is not (16 or 32)) compression = BiRgb;
        return new TDibBitmapImage(width, height, bitCount, compression, imageSize, pixelFormat, palette, pixels, topDown);
    }

    public static void SaveToStream(TDibBitmapImage image, Stream stream)
    {
        ArgumentNullException.ThrowIfNull(image); ArgumentNullException.ThrowIfNull(stream);
        if (image.IsEmpty) return;
        int infoSize = GetInfoSize(image.BitCount, PaletteCountForBitCount(image.BitCount));
        int pixelOffset = checked(BitmapFileHeaderSize + infoSize);
        WriteU16(stream, BmSignature); WriteU32(stream, checked((uint)(pixelOffset + image.PixelData.Length)));
        WriteU16(stream, 0); WriteU16(stream, 0); WriteU32(stream, (uint)pixelOffset);
        WriteDib(image, stream);
    }

    public static void WriteDib(TDibBitmapImage image, Stream stream)
    {
        ArgumentNullException.ThrowIfNull(image); ArgumentNullException.ThrowIfNull(stream);
        if (image.IsEmpty) return;
        int extraMasks = image.BitCount is 16 or 32 ? 12 : 0;
        var header = new byte[BitmapInfoHeaderSize];
        PutU32(header, 0, BitmapInfoHeaderSize); PutI32(header, 4, image.Width); PutI32(header, 8, image.Height);
        PutU16(header, 12, 1); PutU16(header, 14, (ushort)image.BitCount); PutU32(header, 16, image.BitCount is 16 or 32 ? BiBitfields : image.Compression);
        PutU32(header, 20, (uint)image.PixelData.Length); PutU32(header, 32, 0); stream.Write(header);
        if (extraMasks != 0)
        {
            Span<byte> masks = stackalloc byte[12]; PutU32(masks, 0, image.PixelFormat.RBitMask); PutU32(masks, 4, image.PixelFormat.GBitMask); PutU32(masks, 8, image.PixelFormat.BBitMask); stream.Write(masks);
        }
        Span<byte> quad = stackalloc byte[4];
        int outputPaletteCount = PaletteCountForBitCount(image.BitCount);
        for (int i = 0; i < outputPaletteCount; i++)
        {
            TRGBQuad entry = i < image.ColorTable.Length ? image.ColorTable[i] : default;
            quad[0] = entry.Blue; quad[1] = entry.Green; quad[2] = entry.Red; quad[3] = entry.Reserved; stream.Write(quad);
        }
        stream.Write(image.PixelData);
    }

    private static int PaletteCountForBitCount(int bitCount) => bitCount is 1 or 4 or 8 ? 1 << bitCount : 0;
    private static int GetInfoSize(int bitCount, int paletteCount) => checked(BitmapInfoHeaderSize + (bitCount is 16 or 32 ? 12 : 0) + paletteCount * 4);
    private static TDibBitmapImage EmptyImage() => new(0, 0, 0, BiRgb, 0, default, Array.Empty<TRGBQuad>(), Array.Empty<byte>(), false);
    private static InvalidDataException InvalidDib() => new("DIB is invalid or truncated.");
    private static int FirstRunLength(uint mask)
    {
        int bit = 0; while (bit < 31 && ((mask >> bit) & 1) == 0) bit++;
        int count = 0; while (bit < 32 && ((mask >> bit) & 1) != 0) { bit++; count++; }
        return count;
    }
    private static void ValidateFormat(int bitCount, TDIBPixelFormat format)
    {
        bool standard = format.RBitMask == 0x00FF0000 && format.GBitMask == 0x0000FF00 && format.BBitMask == 0x000000FF;
        if (bitCount is 1 or 4 or 8 or 24 or 32 && standard) return;
        if (bitCount == 16 && ((format.RBitMask == 0x7C00 && format.GBitMask == 0x03E0 && format.BBitMask == 0x001F) ||
            (format.RBitMask == 0xF800 && format.GBitMask == 0x07E0 && format.BBitMask == 0x001F))) return;
        throw InvalidDib();
    }

    private static int ReadAtMost(Stream stream, Span<byte> buffer)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int read = stream.Read(buffer[total..]);
            if (read == 0) break;
            total += read;
        }
        return total;
    }
    private static void ReadExact(Stream stream, Span<byte> buffer) { if (ReadAtMost(stream, buffer) != buffer.Length) throw InvalidDib(); }
    private static ushort U16(ReadOnlySpan<byte> bytes, int offset) => (ushort)(bytes[offset] | bytes[offset + 1] << 8);
    private static uint U32(ReadOnlySpan<byte> bytes, int offset) => (uint)(bytes[offset] | bytes[offset + 1] << 8 | bytes[offset + 2] << 16 | bytes[offset + 3] << 24);
    private static int I32(ReadOnlySpan<byte> bytes, int offset) => unchecked((int)U32(bytes, offset));
    private static void PutU16(Span<byte> bytes, int offset, ushort value) { bytes[offset] = (byte)value; bytes[offset + 1] = (byte)(value >> 8); }
    private static void PutU32(Span<byte> bytes, int offset, uint value) { bytes[offset] = (byte)value; bytes[offset + 1] = (byte)(value >> 8); bytes[offset + 2] = (byte)(value >> 16); bytes[offset + 3] = (byte)(value >> 24); }
    private static void PutI32(Span<byte> bytes, int offset, int value) => PutU32(bytes, offset, unchecked((uint)value));
    private static void WriteU16(Stream stream, ushort value) { Span<byte> bytes = stackalloc byte[2]; PutU16(bytes, 0, value); stream.Write(bytes); }
    private static void WriteU32(Stream stream, uint value) { Span<byte> bytes = stackalloc byte[4]; PutU32(bytes, 0, value); stream.Write(bytes); }
}
