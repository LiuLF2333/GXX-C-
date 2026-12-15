using System.Buffers.Binary;
using System.IO.Compression;

namespace GameOfGeeM2.CSharp.ClientHge.ReadResources;

/// <summary>
/// Pixel format ordinal stored by Delphi's Graphics.TPixelFormat in a WZL image record.
/// The values are intentionally explicit because the WZL file stores the Delphi enum byte.
/// </summary>
public enum WzlPixelFormat : byte
{
    Device = 0,
    OneBit = 1,
    FourBit = 2,
    EightBit = 3,
    FifteenBit = 4,
    SixteenBit = 5,
    TwentyFourBit = 6,
    ThirtyTwoBit = 7,
    Custom = 8
}

/// <summary>On-disk WZL image header. Delphi's short string occupies 41 bytes.</summary>
public readonly record struct WzlImageHeader(
    string Title,
    int ImageCount,
    int ColorCount,
    int PaletteSize,
    int VersionFlag,
    int Flag);

/// <summary>On-disk WZL image metadata; the Delphi record occupies 16 bytes.</summary>
public readonly record struct WzlImageInfo(
    WzlPixelFormat PixelFormat,
    byte CompressionFlag,
    byte Reserved,
    byte CompressionLevel,
    short Width,
    short Height,
    short X,
    short Y,
    int CompressedLength);

/// <summary>
/// Decoded WZL pixel data in the source DIB layout. Rows are four-byte aligned and stored
/// bottom-up, matching the Delphi TDIB buffer. AlphaData is present only when the legacy
/// ResetWZLAlpha option was requested and the payload contains the expected alpha plane.
/// </summary>
public sealed record WzlDecodedImage(
    int Index,
    WzlImageInfo Info,
    byte[] PixelData,
    byte[]? AlphaData);

/// <summary>
/// Reads WZL archives and their WZX sidecar index. This ports the binary/index/decompression
/// portion of TWzlImages. VCL TDIB, HGE/Direct3D texture creation, cache eviction, and the
/// client update-engine callbacks are engine-specific and belong in the rendering integration.
/// </summary>
public sealed class WzlArchiveReader : IGameImageArchive
{
    public const int MaxImageWidth = 3200;
    public const int MaxImageHeight = 3200;
    public const int MaxImageSize = 8 << 10 << 10;

    private const int WzlHeaderSize = 64;
    private const int WzxHeaderSize = 48;
    private const int ImageInfoSize = 16;

    private readonly FileStream _stream;
    private readonly object _streamLock = new();
    private readonly int[] _imageOffsets;
    private readonly byte[] _paletteBgra;
    private bool _disposed;

    public string FileName { get; }
    public string IndexFileName { get; }
    public WzlImageHeader Header { get; }
    public int ImageCount => Header.ImageCount;
    public int IndexCount => _imageOffsets.Length;

    /// <param name="paletteBgra">The host's 256-entry BGRA palette for indexed WZL images.</param>
    public WzlArchiveReader(string fileName, string? indexFileName = null,
        ReadOnlyMemory<byte> paletteBgra = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        FileName = Path.GetFullPath(fileName);
        IndexFileName = Path.GetFullPath(indexFileName ?? Path.ChangeExtension(FileName, ".WZX"));
        _paletteBgra = paletteBgra.ToArray();

        _stream = new FileStream(FileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        try
        {
            Header = ReadWzlHeader(_stream);
            _imageOffsets = LoadIndex(IndexFileName);
        }
        catch
        {
            _stream.Dispose();
            throw;
        }
    }

    /// <summary>Returns metadata without decompressing the image payload.</summary>
    public bool TryGetImageInfo(int index, out WzlImageInfo info)
    {
        ThrowIfDisposed();
        info = default;
        if (!HasIndexedImage(index))
            return false;

        var position = _imageOffsets[index];
        if (!IsValidImageRecordPosition(position))
            return false;

        lock (_streamLock)
        {
            _stream.Position = position;
            Span<byte> bytes = stackalloc byte[ImageInfoSize];
            if (!TryReadExactly(_stream, bytes))
                return false;
            info = ParseImageInfo(bytes);
        }

        return true;
    }

    /// <summary>Returns the image size and drawing origin from the indexed record.</summary>
    public bool TryGetImageSize(int index, out (int Width, int Height) size, out (int X, int Y) origin)
    {
        if (TryGetImageInfo(index, out var info))
        {
            size = (info.Width, info.Height);
            origin = (info.X, info.Y);
            return true;
        }

        size = default;
        origin = default;
        return false;
    }

    /// <summary>IGameImageArchive metadata projection with the shared short-origin contract.</summary>
    public bool TryGetImageSize(int index, out int width, out int height,
        out short originX, out short originY)
    {
        width = height = 0;
        originX = originY = 0;
        if (!TryGetImageInfo(index, out var info))
            return false;
        width = info.Width;
        height = info.Height;
        originX = info.X;
        originY = info.Y;
        return true;
    }

    /// <summary>
    /// Reads one image into its original DIB byte layout. Invalid/empty/missing records return
    /// null; malformed compressed data throws InvalidDataException.
    /// </summary>
    public WzlDecodedImage? ReadImage(int index, bool resetWzlAlpha = false)
    {
        ThrowIfDisposed();
        if (!TryGetImageInfo(index, out var info))
            return null;

        // These bounds mirror TWzlImages.LoadDxImage, including its historical nHeight test
        // against the X origin. The actual dimensions are checked immediately afterward.
        if (Math.Abs((int)info.X) > MaxImageWidth || Math.Abs((int)info.Height) > MaxImageHeight ||
            info.CompressedLength < 0 || info.CompressedLength >= MaxImageSize ||
            info.Width >= MaxImageWidth || info.Height >= MaxImageHeight ||
            info.Width <= 0 || info.Height <= 0)
            return null;

        var bitsPerPixel = GetBitsPerPixel(info.PixelFormat);
        if (bitsPerPixel == 0)
            return null;

        var rowBytes = WidthBytes(bitsPerPixel, info.Width);
        var pixelBytes = checked(rowBytes * info.Height);
        var payload = ReadPayload(index, info, pixelBytes);
        if (payload.Length < pixelBytes)
            throw new InvalidDataException($"WZL image {index} expands to {payload.Length} bytes; {pixelBytes} required.");

        var pixels = payload.AsSpan(0, pixelBytes).ToArray();
        byte[]? alpha = null;
        if (resetWzlAlpha)
        {
            var sourceAlphaSize = payload.Length - pixelBytes;
            var expectedAlphaSize = (info.Width * info.Height) / 2;
            if (sourceAlphaSize == expectedAlphaSize)
                alpha = ExpandLegacyAlpha(payload.AsSpan(pixelBytes), info.Width, info.Height);
        }

        return new WzlDecodedImage(index, info, pixels, alpha);
    }

    /// <summary>
    /// Shared archive projection used by <see cref="GameImages"/>. WZL stores DIB
    /// rows bottom-up; this method normalizes them to the top-down contract used by
    /// the managed cache while preserving the Delphi pixel depth and origin.
    /// </summary>
    public GameImagePixels? ReadImage(int index, GameImageVariant variant, bool resetWzlAlpha = false)
    {
        _ = variant; // Gray/Bright transforms are renderer responsibilities for WZL.
        var decoded = ReadImage(index, resetWzlAlpha);
        if (decoded is null)
            return null;

        int bits = GetBitsPerPixel(decoded.Info.PixelFormat);
        if (bits is not (8 or 16 or 24 or 32))
            return null;
        int stride = WidthBytes(bits, decoded.Info.Width);
        var topDown = FlipRows(decoded.PixelData, stride, decoded.Info.Height);
        ReadOnlyMemory<byte> palette = bits == 8 ? _paletteBgra : default;

        if (decoded.AlphaData is { Length: > 0 } alphaBottomUp)
        {
            var alphaTopDown = FlipRows(alphaBottomUp, decoded.Info.Width, decoded.Info.Height);
            topDown = ComposeAlpha(topDown, alphaTopDown, bits, decoded.Info.Width,
                decoded.Info.Height, palette);
            bits = 32;
            palette = default;
        }

        return new GameImagePixels(decoded.Info.Width, decoded.Info.Height,
            decoded.Info.X, decoded.Info.Y, bits, topDown, palette);
    }

    private byte[] ReadPayload(int index, WzlImageInfo info, int expectedPixelBytes)
    {
        var position = _imageOffsets[index];
        var payloadOffset = checked((long)position + ImageInfoSize);
        var payloadLength = info.CompressedLength == 0 ? expectedPixelBytes : info.CompressedLength;
        if (payloadOffset < 0 || payloadLength < 0 || payloadOffset + payloadLength > _stream.Length)
            throw new InvalidDataException($"WZL image {index} payload extends past the archive.");

        var input = new byte[payloadLength];
        lock (_streamLock)
        {
            _stream.Position = payloadOffset;
            ReadExactly(_stream, input);
        }

        if (info.CompressedLength == 0)
            return input;

        using var source = new MemoryStream(input, writable: false);
        using var inflater = new ZLibStream(source, CompressionMode.Decompress);
        using var result = new MemoryStream(Math.Min(MaxImageSize * 2, expectedPixelBytes + info.Width * info.Height / 2));
        var buffer = new byte[81920];
        var maxExpandedBytes = checked(expectedPixelBytes + (info.Width * info.Height));
        int read;
        while ((read = inflater.Read(buffer, 0, buffer.Length)) != 0)
        {
            if (result.Length + read > maxExpandedBytes)
                throw new InvalidDataException($"WZL image {index} expands beyond its maximum supported size.");
            result.Write(buffer, 0, read);
        }

        return result.ToArray();
    }

    private static byte[] ExpandLegacyAlpha(ReadOnlySpan<byte> source, int width, int height)
    {
        var alpha = new byte[checked(width * height)];
        var halfWidth = width / 2;
        for (var y = 0; y < height; y++)
        {
            // Delphi computes y * Width div 2 (integer arithmetic), which differs from
            // y * (Width div 2) for odd widths.
            var sourceRow = checked(y * width) / 2;
            // TDIB.ScanLine[0] points at the last physical row (bottom-up DIB storage).
            var targetRow = checked((height - 1 - y) * width);
            for (var x = 0; x < width; x++)
            {
                var sourceIndex = x / 2;
                var firstIndex = sourceRow + sourceIndex;
                var first = firstIndex < source.Length ? source[firstIndex] : (byte)0;
                if ((x & 1) == 0)
                {
                    alpha[targetRow + x] = first;
                }
                else
                {
                    var secondIndex = firstIndex + 1;
                    var second = secondIndex < source.Length ? source[secondIndex] : first;
                    alpha[targetRow + x] = (byte)((first + second) / 2);
                }
            }
        }

        return alpha;
    }

    private bool HasIndexedImage(int index) => index >= 0 && index < ImageCount && index < _imageOffsets.Length;

    private bool IsValidImageRecordPosition(int position) =>
        position > 0 && (long)position + ImageInfoSize <= _stream.Length;

    private static WzlImageHeader ReadWzlHeader(Stream stream)
    {
        if (stream.Length < WzlHeaderSize)
            throw new InvalidDataException("WZL file is shorter than its 64-byte header.");
        Span<byte> bytes = stackalloc byte[WzlHeaderSize];
        ReadExactly(stream, bytes);
        var title = ReadShortString(bytes[..41]);
        var imageCount = BinaryPrimitives.ReadInt32LittleEndian(bytes[44..48]);
        if (imageCount < 0 || imageCount > 10_000_000)
            throw new InvalidDataException($"Invalid WZL image count: {imageCount}.");
        return new WzlImageHeader(
            title,
            imageCount,
            BinaryPrimitives.ReadInt32LittleEndian(bytes[48..52]),
            BinaryPrimitives.ReadInt32LittleEndian(bytes[52..56]),
            BinaryPrimitives.ReadInt32LittleEndian(bytes[56..60]),
            BinaryPrimitives.ReadInt32LittleEndian(bytes[60..64]));
    }

    private static int[] LoadIndex(string indexFileName)
    {
        if (!File.Exists(indexFileName))
            return Array.Empty<int>(); // TWzlImages may request an index update through its client-only update engine.

        using var stream = new FileStream(indexFileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (stream.Length < WzxHeaderSize)
            throw new InvalidDataException("WZX file is shorter than its 48-byte header.");

        Span<byte> header = stackalloc byte[WzxHeaderSize];
        ReadExactly(stream, header);
        var count = BinaryPrimitives.ReadInt32LittleEndian(header[44..48]);
        if (count < 0 || count > 10_000_000 || WzxHeaderSize + (long)count * sizeof(int) > stream.Length)
            throw new InvalidDataException($"Invalid WZX index count: {count}.");

        var offsets = new int[count];
        Span<byte> item = stackalloc byte[sizeof(int)];
        for (var i = 0; i < offsets.Length; i++)
        {
            ReadExactly(stream, item);
            offsets[i] = BinaryPrimitives.ReadInt32LittleEndian(item);
        }
        return offsets;
    }

    private static WzlImageInfo ParseImageInfo(ReadOnlySpan<byte> bytes)
    {
        // Graphics.TPixelFormat is a byte-sized Delphi enum; shortint fields follow at offset 4.
        return new WzlImageInfo(
            (WzlPixelFormat)bytes[0],
            bytes[1],
            bytes[2],
            bytes[3],
            BinaryPrimitives.ReadInt16LittleEndian(bytes[4..6]),
            BinaryPrimitives.ReadInt16LittleEndian(bytes[6..8]),
            BinaryPrimitives.ReadInt16LittleEndian(bytes[8..10]),
            BinaryPrimitives.ReadInt16LittleEndian(bytes[10..12]),
            BinaryPrimitives.ReadInt32LittleEndian(bytes[12..16]));
    }

    private static string ReadShortString(ReadOnlySpan<byte> bytes)
    {
        var length = Math.Min(bytes[0], (byte)(bytes.Length - 1));
        return System.Text.Encoding.Latin1.GetString(bytes.Slice(1, length));
    }

    private static int GetBitsPerPixel(WzlPixelFormat pixelFormat) => pixelFormat switch
    {
        WzlPixelFormat.EightBit => 8,
        WzlPixelFormat.FifteenBit or WzlPixelFormat.SixteenBit => 16,
        WzlPixelFormat.TwentyFourBit => 24,
        WzlPixelFormat.ThirtyTwoBit => 32,
        _ => 0
    };

    private static int WidthBytes(int bitsPerPixel, int width) => checked((((width * bitsPerPixel) + 31) / 32) * 4);

    private static byte[] FlipRows(byte[] source, int stride, int height)
    {
        var result = new byte[source.Length];
        for (int row = 0; row < height; row++)
            source.AsSpan((height - row - 1) * stride, stride)
                .CopyTo(result.AsSpan(row * stride, stride));
        return result;
    }

    private static byte[] ComposeAlpha(byte[] color, byte[] alpha, int bits, int width,
        int height, ReadOnlyMemory<byte> palette)
    {
        var output = new byte[checked(width * height * 4)];
        int stride = WidthBytes(bits, width);
        ReadOnlySpan<byte> paletteSpan = palette.Span;
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int dst = (y * width + x) * 4;
            int src = y * stride + x * (bits / 8);
            switch (bits)
            {
                case 8:
                    if (paletteSpan.Length < 1024)
                        throw new InvalidDataException("An indexed WZL image requires a 256-entry BGRA palette when alpha is present.");
                    int p = color[src] * 4;
                    output[dst] = paletteSpan[p];
                    output[dst + 1] = paletteSpan[p + 1];
                    output[dst + 2] = paletteSpan[p + 2];
                    break;
                case 16:
                    ushort value = BinaryPrimitives.ReadUInt16LittleEndian(color.AsSpan(src, 2));
                    if ((value & 0x8000) != 0)
                    {
                        output[dst] = (byte)((value & 0x1f) * 255 / 31);
                        output[dst + 1] = (byte)(((value >> 5) & 0x3f) * 255 / 63);
                        output[dst + 2] = (byte)(((value >> 11) & 0x1f) * 255 / 31);
                    }
                    else
                    {
                        output[dst] = (byte)((value & 0x1f) * 255 / 31);
                        output[dst + 1] = (byte)(((value >> 5) & 0x1f) * 255 / 31);
                        output[dst + 2] = (byte)(((value >> 10) & 0x1f) * 255 / 31);
                    }
                    break;
                case 24:
                    color.AsSpan(src, 3).CopyTo(output.AsSpan(dst, 3));
                    break;
                case 32:
                    color.AsSpan(src, 4).CopyTo(output.AsSpan(dst, 4));
                    break;
            }
            output[dst + 3] = alpha[y * width + x];
        }
        return output;
    }

    private static bool TryReadExactly(Stream stream, Span<byte> buffer)
    {
        var read = 0;
        while (read < buffer.Length)
        {
            var count = stream.Read(buffer[read..]);
            if (count == 0)
                return false;
            read += count;
        }
        return true;
    }

    private static void ReadExactly(Stream stream, Span<byte> buffer)
    {
        if (!TryReadExactly(stream, buffer))
            throw new EndOfStreamException("Unexpected end of WZL/WZX data.");
    }

    private static void ReadExactly(Stream stream, byte[] buffer) => ReadExactly(stream, buffer.AsSpan());

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _stream.Dispose();
    }
}
