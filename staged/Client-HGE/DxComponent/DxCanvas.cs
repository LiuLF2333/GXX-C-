using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>
/// Managed counterpart of the pixel conversion and texture helpers in DxCanvas.pas.
/// Texture creation/loading and native font rasterization are supplied by an adapter
/// because the Delphi unit depends on HGE/DirectX, VCL graphics, and Win32 GDI.
/// </summary>
public static partial class DxCanvas
{
    public const int MaxPixelCount = 32768;

    public static RgbQuad[] DefaultColorTable { get; } = CreateDefaultColorTable();
    public static int[] Grays { get; } = new int[768];
    public static ushort[] ColorTable565 { get; } = new ushort[256];
    public static ushort[] ColorTable8To16 { get; } = new ushort[256];
    public static ushort[] ColorTableBright8To16 { get; } = new ushort[256];
    public static ushort[] ColorTableGray8To16 { get; } = new ushort[256];
    public static uint[] ColorTable8To32 { get; } = new uint[256];
    public static uint[] ColorTableBright8To32 { get; } = new uint[256];
    public static uint[] ColorTableGray8To32 { get; } = new uint[256];
    public static uint[] ColorTable16To32 { get; } = new uint[65536];
    public static uint[] ColorTableBright16To32 { get; } = new uint[65536];
    public static uint[] ColorTableGray16To32 { get; } = new uint[65536];
    public static ushort[] ColorTableBright16 { get; } = new ushort[65536];
    public static ushort[] ColorTableGray16 { get; } = new ushort[65536];

    /// <summary>Set by the application during startup, corresponding to GameCanvas.HGE.</summary>
    public static ITextureDevice? TextureDevice { get; set; }

    static DxCanvas()
    {
        InitializeGrays();
        BuildColorLevels(DefaultColorTable);
    }

    public static bool CheckTextureAlpha(Texture? source, int x, int y) =>
        source is not null && source.GetPixel(x, y) != 0;

    public static Texture? NullTexture() => RequireDevice().CreateTexture(1, 1);

    public static void InitializeGrays()
    {
        for (var value = 0; value <= 255; value++)
        {
            var offset = value * 3;
            Grays[offset] = value;
            Grays[offset + 1] = value;
            Grays[offset + 2] = value;
        }
    }

    /// <summary>
    /// Builds the lookup tables as GameImages.BuildColorLevels does. The 16-bit
    /// source format is RGB565; packed pixels are stored in BGRA byte order.
    /// </summary>
    public static void BuildColorLevels(IReadOnlyList<RgbQuad> palette)
    {
        ArgumentNullException.ThrowIfNull(palette);
        Array.Clear(ColorTable16To32);
        Array.Clear(ColorTableGray16To32);
        Array.Clear(ColorTableBright16To32);
        Array.Clear(ColorTableGray16);
        Array.Clear(ColorTableBright16);

        for (var value = 1; value <= ushort.MaxValue; value++)
        {
            var red = (byte)((value & 0xF800) >> 8);
            var green = (byte)((value & 0x07E0) >> 3);
            var blue = (byte)((value & 0x001F) << 3);
            ColorTable16To32[value] = PackBgra(blue, green, red, 255);

            var average = (byte)Math.Clamp((int)Math.Round((red + green + blue) / 3.0, MidpointRounding.ToEven), 0, 255);
            ColorTableGray16To32[value] = PackBgra(average, average, average, 255);
            // Delphi's 16-bit gray table calls GetColor with FormatInfo[6]
            // (A1R5G5B5), unlike the explicit RGB565 expressions used by the
            // 8-bit gray table and the bright 16-bit table.
            ColorTableGray16[value] = ToA1R5G5B5(average, average, average);

            var brightRed = ScaleBright(red);
            var brightGreen = ScaleBright(green);
            var brightBlue = ScaleBright(blue);
            ColorTableBright16To32[value] = PackBgra(brightBlue, brightGreen, brightRed, 255);
            ColorTableBright16[value] = ToRgb565(brightRed, brightGreen, brightBlue);
        }

        for (var index = 0; index < 256; index++)
        {
            if (index < palette.Count && palette[index].PackedValue != 0)
            {
                var color = palette[index];
                ColorTable8To32[index] = PackBgra(color.Blue, color.Green, color.Red, 255);
                // BuildColorLevels calls GetColor with FormatInfo[6] (A1R5G5B5),
                // while the gray/bright 8-bit tables below use the explicit RGB565
                // expression from the Delphi source.
                ColorTable8To16[index] = ToA1R5G5B5(color.Red, color.Green, color.Blue);

                var average = (byte)Math.Clamp((int)Math.Round((color.Red + color.Green + color.Blue) / 3.0, MidpointRounding.ToEven), 0, 255);
                ColorTableGray8To32[index] = PackBgra(average, average, average, 255);
                ColorTableGray8To16[index] = ToRgb565(average, average, average);

                ColorTableBright8To32[index] = PackBgra(ScaleBright(color.Blue), ScaleBright(color.Green), ScaleBright(color.Red), 255);
                ColorTableBright8To16[index] = ToRgb565(ScaleBright(color.Red), ScaleBright(color.Green), ScaleBright(color.Blue));
            }
            else
            {
                ColorTable8To32[index] = 0;
                ColorTableGray8To32[index] = 0;
                ColorTableBright8To32[index] = 0;
                ColorTable8To16[index] = 0;
                ColorTableGray8To16[index] = 0;
                ColorTableBright8To16[index] = 0;
            }
        }
    }

    public static void ConvertLine16(ReadOnlySpan<byte> source, Span<byte> destination, int width, int bitCount)
    {
        ValidateWidth(width);
        switch (bitCount)
        {
            case 8:
                RequireLengths(source, destination, width, width * 2);
                for (var x = 0; x < width; x++)
                    WriteUInt16(destination, x * 2, ColorTable8To16[source[x]]);
                break;
            case 16:
                RequireLengths(source, destination, width * 2, width * 2);
                source[..(width * 2)].CopyTo(destination);
                break;
            // The Delphi implementation deliberately leaves 24/32-bit input untouched.
            case 24:
            case 32:
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(bitCount));
        }
    }

    public static void ConvertLine32(ReadOnlySpan<byte> source, Span<byte> destination, int width, int bitCount, ReadOnlySpan<RgbQuad> palette, ReadOnlySpan<byte> alpha = default) =>
        ConvertLine(source, destination, width, bitCount, palette.ToArray(), alpha, PixelEffect.Normal);

    public static void ConvertGrayLine32(ReadOnlySpan<byte> source, Span<byte> destination, int width, int bitCount, ReadOnlySpan<RgbQuad> palette, ReadOnlySpan<byte> alpha = default) =>
        ConvertLine(source, destination, width, bitCount, palette.ToArray(), alpha, PixelEffect.Gray);

    public static void ConvertBrightLine32(ReadOnlySpan<byte> source, Span<byte> destination, int width, int bitCount, ReadOnlySpan<RgbQuad> palette, ReadOnlySpan<byte> alpha = default) =>
        ConvertLine(source, destination, width, bitCount, palette.ToArray(), alpha, PixelEffect.Bright);

    public static void ConvertLine32_8(ReadOnlySpan<byte> source, Span<byte> destination, int width, ReadOnlySpan<byte> alpha = default) =>
        ConvertLine(source, destination, width, 8, DefaultColorTable, alpha, PixelEffect.Normal);

    public static void ConvertLine32_16(ReadOnlySpan<byte> source, Span<byte> destination, int width, ReadOnlySpan<byte> alpha = default) =>
        ConvertLine(source, destination, width, 16, DefaultColorTable, alpha, PixelEffect.Normal);

    public static void ConvertLine32_24(ReadOnlySpan<byte> source, Span<byte> destination, int width, ReadOnlySpan<byte> alpha = default) =>
        ConvertLine(source, destination, width, 24, DefaultColorTable, alpha, PixelEffect.Normal);

    public static void ConvertLine32_32(ReadOnlySpan<byte> source, Span<byte> destination, int width, ReadOnlySpan<byte> alpha = default) =>
        ConvertLine(source, destination, width, 32, DefaultColorTable, alpha, PixelEffect.Normal);

    private static void ConvertLine(ReadOnlySpan<byte> source, Span<byte> destination, int width, int bitCount,
        IReadOnlyList<RgbQuad> palette, ReadOnlySpan<byte> alpha, PixelEffect effect)
    {
        ValidateWidth(width);
        var bytesPerSourcePixel = bitCount switch
        {
            8 => 1,
            16 => 2,
            24 => 3,
            32 => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(bitCount))
        };
        RequireLengths(source, destination, width * bytesPerSourcePixel, width * 4);
        if (!alpha.IsEmpty && alpha.Length < width)
            throw new ArgumentException("Alpha data must contain one byte per pixel.", nameof(alpha));

        for (var x = 0; x < width; x++)
        {
            var sourceOffset = x * bytesPerSourcePixel;
            var destinationOffset = x * 4;
            byte blue, green, red;
            var sourceIsNonBlack = true;
            switch (bitCount)
            {
                case 8:
                {
                    var paletteIndex = source[sourceOffset];
                    if (effect == PixelEffect.Normal)
                    {
                        WriteUInt32(destination, destinationOffset, ColorTable8To32[paletteIndex]);
                        if (!alpha.IsEmpty)
                            SetAlpha(destination, destinationOffset, alpha[x]);
                        continue;
                    }
                    if (effect == PixelEffect.Gray)
                    {
                        WriteUInt32(destination, destinationOffset, ColorTableGray8To32[paletteIndex]);
                        if (!alpha.IsEmpty)
                            SetAlpha(destination, destinationOffset, alpha[x]);
                        continue;
                    }
                    WriteUInt32(destination, destinationOffset, ColorTableBright8To32[paletteIndex]);
                    if (!alpha.IsEmpty)
                        SetAlpha(destination, destinationOffset, alpha[x]);
                    continue;
                }
                case 16:
                {
                    var packed = ReadUInt16(source, sourceOffset);
                    if (effect == PixelEffect.Normal)
                    {
                        WriteUInt32(destination, destinationOffset, ColorTable16To32[packed]);
                        if (!alpha.IsEmpty)
                            SetAlpha(destination, destinationOffset, alpha[x]);
                        continue;
                    }
                    if (effect == PixelEffect.Gray)
                    {
                        WriteUInt32(destination, destinationOffset, ColorTableGray16To32[packed]);
                        if (!alpha.IsEmpty)
                            SetAlpha(destination, destinationOffset, alpha[x]);
                        continue;
                    }
                    WriteUInt32(destination, destinationOffset, ColorTableBright16To32[packed]);
                    if (!alpha.IsEmpty)
                        SetAlpha(destination, destinationOffset, alpha[x]);
                    continue;
                }
                case 24:
                    blue = source[sourceOffset];
                    green = source[sourceOffset + 1];
                    red = source[sourceOffset + 2];
                    sourceIsNonBlack = blue != 0 || green != 0 || red != 0;
                    break;
                default:
                {
                    var pixel = ReadUInt32(source, sourceOffset);
                    blue = (byte)pixel;
                    green = (byte)(pixel >> 8);
                    red = (byte)(pixel >> 16);
                    // The normal Delphi 32-bit path tests the whole Cardinal, so an
                    // alpha-only value still writes the RGB destination bytes. Gray
                    // and bright paths instead test the three color channels.
                    sourceIsNonBlack = effect == PixelEffect.Normal
                        ? pixel != 0
                        : (pixel & 0x00FFFFFF) != 0;
                    break;
                }
            }

            if (sourceIsNonBlack)
            {
                if (effect == PixelEffect.Gray)
                {
                    // The original lookup table repeats 0..255 three times, so this is floor((R+G+B)/3).
                    var gray = (byte)Grays[red + green + blue];
                    blue = green = red = gray;
                }
                else if (effect == PixelEffect.Bright)
                {
                    blue = ScaleBright(blue);
                    green = ScaleBright(green);
                    red = ScaleBright(red);
                }
                destination[destinationOffset] = blue;
                destination[destinationOffset + 1] = green;
                destination[destinationOffset + 2] = red;
                destination[destinationOffset + 3] = 255;
            }
            // Delphi leaves an all-black RGB pixel's destination color untouched.
            if (!alpha.IsEmpty)
                SetAlpha(destination, destinationOffset, alpha[x]);
        }
    }

    public static Texture? NewTexture(DibImage source, DibImage? alpha = null) =>
        CreateTextureFromDib(source, alpha, PixelEffect.Normal);

    public static Texture? NewTextureGray(DibImage source, DibImage? alpha = null) =>
        CreateTextureFromDib(source, alpha, PixelEffect.Gray);

    public static Texture? NewTextureBright(DibImage source, DibImage? alpha = null) =>
        CreateTextureFromDib(source, alpha, PixelEffect.Bright);

    private static Texture? CreateTextureFromDib(DibImage source, DibImage? alpha, PixelEffect effect)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (alpha is not null && (alpha.Width < source.Width || alpha.Height < source.Height))
            throw new ArgumentException("The alpha image must be at least as large as the source image.", nameof(alpha));

        var texture = RequireDevice().CreateTexture(source.Width, source.Height);
        if (texture is null)
            return null;
        for (var y = 0; y < source.Height; y++)
        {
            var sourceRow = source.GetScanLine(y);
            var destinationRow = texture.GetScanLine(y);
            ReadOnlySpan<byte> alphaRow = alpha is null ? ReadOnlySpan<byte>.Empty : alpha.GetScanLine(y);
            ConvertLine(sourceRow, destinationRow, source.Width, source.BitCount, source.ColorTable, alphaRow, effect);
        }
        return texture;
    }

    /// <summary>Equivalent to the overload that tries DXT1/3/5/2/4, then Texture_Load.</summary>
    public static Texture? NewTexture(ReadOnlyMemory<byte> fileData, int fileSize, int width, int height,
        uint transparentColor, bool useD3DFormat, DibImage? alpha = null)
    {
        if (fileSize < 0 || fileSize > fileData.Length)
            throw new ArgumentOutOfRangeException(nameof(fileSize));
        var data = fileData[..fileSize];
        var device = RequireDevice();
        if (useD3DFormat)
        {
            foreach (var format in new[] { DdsFormat.Dxt1, DdsFormat.Dxt3, DdsFormat.Dxt5, DdsFormat.Dxt2, DdsFormat.Dxt4 })
            {
                var texture = device.LoadDds(data, format, mipmaps: false);
                if (texture is not null)
                    return texture;
            }
        }
        // Width, height, transparentColor, and alpha are unused in the original implementation too.
        return device.Load(data, mipmaps: false);
    }

    public static Texture? NewTextureFromGraphic(IGraphicToDibAdapter? graphic)
    {
        if (graphic is null)
            return null;
        using var dib = graphic.ToDib();
        return NewTexture(dib);
    }

    /// <summary>
    /// Copies nonzero pixels. With blend=true the source replaces RGB and its alpha byte
    /// becomes the weighted grayscale value, matching the legacy routine's behavior.
    /// </summary>
    public static void CopyTexture(Texture? source, Texture? target, int x, int y, bool blend = false)
    {
        if (source is null || target is null || x >= target.Width || y >= target.Height)
            return;

        var sourceLeft = x < 0 ? -x : 0;
        var sourceWidth = x < 0 ? source.Width + x : source.Width;
        if (x < 0) x = 0;
        var sourceTop = y < 0 ? -y : 0;
        var sourceBottom = y < 0 ? sourceTop + source.Height + y : source.Height;
        if (y < 0) y = 0;

        if (sourceLeft + sourceWidth > source.Width)
            sourceWidth = source.Width - sourceLeft;
        sourceBottom = Math.Min(sourceBottom, source.Height);
        if (x + sourceWidth > target.Width)
            sourceWidth = target.Width - x;
        if (y + sourceBottom - sourceTop > target.Height)
            sourceBottom = target.Height - y + sourceTop;
        if (sourceWidth <= 0 || sourceBottom <= 0 || sourceLeft >= source.Width || sourceTop >= source.Height)
            return;

        // Preserve the source loop's j < sourceWidth bound, including its historical
        // shortened copy when clipping the left edge.
        for (var row = sourceTop; row < sourceBottom; row++)
        {
            var sourceRow = source.GetScanLine(row);
            var targetRow = target.GetScanLine(y + row - sourceTop);
            for (var column = sourceLeft; column < sourceWidth; column++)
            {
                var sourceOffset = column * 4;
                var targetOffset = (x + column - sourceLeft) * 4;
                var pixel = ReadUInt32(sourceRow, sourceOffset);
                if (pixel == 0)
                    continue;
                WriteUInt32(targetRow, targetOffset, pixel);
                if (blend)
                {
                    var gray = (30 * targetRow[targetOffset] + 59 * targetRow[targetOffset + 1] + 11 * targetRow[targetOffset + 2]) / 100;
                    targetRow[targetOffset + 3] = (byte)gray;
                }
            }
        }
    }

    /// <summary>Requires a GDI/THGEFont adapter; Win32 font handles are not part of the BCL.</summary>
    public static Texture? GetTextTexture(ITextTextureAdapter font, IReadOnlyList<string> lines)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(lines);
        return font.RenderWhiteText(lines, RequireDevice());
    }

    private static ITextureDevice RequireDevice() =>
        TextureDevice ?? throw new InvalidOperationException("Assign a DirectX/HGE texture device adapter before creating textures.");

    private static byte ScaleBright(byte value) =>
        (byte)Math.Min(255, (int)Math.Round(value * 1.3, MidpointRounding.ToEven));

    private static ushort ToRgb565(byte red, byte green, byte blue) =>
        (ushort)(((red << 8) & 0xF800) | ((green << 3) & 0x07E0) | (blue >> 3));

    private static ushort ToA1R5G5B5(byte red, byte green, byte blue) =>
        (ushort)(0x8000 | ((red * 31 / 255) << 10) | ((green * 31 / 255) << 5) | (blue * 31 / 255));

    private static uint PackBgra(byte blue, byte green, byte red, byte alpha) =>
        (uint)(blue | (green << 8) | (red << 16) | (alpha << 24));

    private static void SetAlpha(Span<byte> pixels, int offset, byte alpha) => pixels[offset + 3] = alpha;
    private static ushort ReadUInt16(ReadOnlySpan<byte> data, int offset) => (ushort)(data[offset] | (data[offset + 1] << 8));
    private static uint ReadUInt32(ReadOnlySpan<byte> data, int offset) =>
        (uint)(data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16) | (data[offset + 3] << 24));
    private static void WriteUInt16(Span<byte> data, int offset, ushort value)
    {
        data[offset] = (byte)value;
        data[offset + 1] = (byte)(value >> 8);
    }
    private static void WriteUInt32(Span<byte> data, int offset, uint value)
    {
        data[offset] = (byte)value;
        data[offset + 1] = (byte)(value >> 8);
        data[offset + 2] = (byte)(value >> 16);
        data[offset + 3] = (byte)(value >> 24);
    }
    private static void ValidateWidth(int width)
    {
        if (width < 0 || width > MaxPixelCount)
            throw new ArgumentOutOfRangeException(nameof(width));
    }
    private static void RequireLengths(ReadOnlySpan<byte> source, Span<byte> destination, int sourceLength, int destinationLength)
    {
        if (source.Length < sourceLength)
            throw new ArgumentException("Source pixel buffer is too short.", nameof(source));
        if (destination.Length < destinationLength)
            throw new ArgumentException("Destination pixel buffer is too short.", nameof(destination));
    }

    private enum PixelEffect { Normal, Gray, Bright }
}

/// <summary>TRGBQuad's little-endian byte layout is blue, green, red, reserved.</summary>
public readonly record struct RgbQuad(byte Blue, byte Green, byte Red, byte Reserved)
{
    public uint PackedValue => (uint)(Blue | (Green << 8) | (Red << 16) | (Reserved << 24));
}

/// <summary>Top-down DIB data with explicit row stride and palette.</summary>
public sealed class DibImage : IDisposable
{
    private readonly byte[][] _rows;
    public int Width { get; }
    public int Height { get; }
    public int BitCount { get; }
    public IReadOnlyList<RgbQuad> ColorTable { get; }

    public DibImage(int width, int height, int bitCount, IReadOnlyList<RgbQuad>? colorTable = null, int? stride = null)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "DIB dimensions must be positive.");
        if (bitCount is not (8 or 16 or 24 or 32))
            throw new ArgumentOutOfRangeException(nameof(bitCount));
        Width = width;
        Height = height;
        BitCount = bitCount;
        ColorTable = colorTable ?? Array.Empty<RgbQuad>();
        var minimumStride = checked((width * bitCount + 7) / 8);
        var actualStride = stride ?? minimumStride;
        if (actualStride < minimumStride)
            throw new ArgumentOutOfRangeException(nameof(stride));
        _rows = new byte[height][];
        for (var y = 0; y < height; y++)
            _rows[y] = new byte[actualStride];
    }

    public Span<byte> GetScanLine(int y) => _rows[y];
    public void Dispose() { }
}

/// <summary>Managed BGRA texture staging buffer with row pitch.</summary>
public sealed class Texture
{
    private readonly byte[] _pixels;
    public int Width { get; }
    public int Height { get; }
    public int Pitch { get; }

    public Texture(int width, int height, int? pitch = null)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        Width = width;
        Height = height;
        Pitch = pitch ?? checked(width * 4);
        if (Pitch < width * 4)
            throw new ArgumentOutOfRangeException(nameof(pitch));
        _pixels = new byte[checked(Pitch * height)];
    }

    public Span<byte> GetScanLine(int y) => _pixels.AsSpan(checked(y * Pitch), Pitch);
    public uint GetPixel(int x, int y)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
            throw new ArgumentOutOfRangeException(nameof(x));
        var offset = checked(y * Pitch + x * 4);
        return (uint)(_pixels[offset] | (_pixels[offset + 1] << 8) | (_pixels[offset + 2] << 16) | (_pixels[offset + 3] << 24));
    }
    public ReadOnlyMemory<byte> PixelData => _pixels;
}

public enum DdsFormat { Dxt1, Dxt3, Dxt5, Dxt2, Dxt4 }

/// <summary>Adapter boundary for HGE/DirectX texture creation and file decoding.</summary>
public interface ITextureDevice
{
    Texture? CreateTexture(int width, int height);
    Texture? LoadDds(ReadOnlyMemory<byte> data, DdsFormat format, bool mipmaps);
    Texture? Load(ReadOnlyMemory<byte> data, bool mipmaps);
}

/// <summary>Adapter for VCL TGraphic to the managed DIB representation.</summary>
public interface IGraphicToDibAdapter
{
    DibImage ToDib();
}

/// <summary>Adapter for THGEFont plus Win32 CreateDIBSection/DrawText.</summary>
public interface ITextTextureAdapter
{
    Texture? RenderWhiteText(IReadOnlyList<string> lines, ITextureDevice textureDevice);
}
