using System.Buffers.Binary;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge.ReadResources;

/// <summary>Header values read from the 56-byte WIL header prefix.</summary>
public readonly record struct WilImageHeader(string Title, int ImageCount, int ColorCount,
    int PaletteSize, int VersionFlag);

/// <summary>The compact on-disk WIL image header (four signed little-endian Int16 values).</summary>
public readonly record struct WilImageInfo(short Width, short Height, short OriginX, short OriginY);

/// <summary>
/// WIL/WIX archive reader for the WEMADE indexed image format used by Client-HGE.
///
/// The original TWMImages always repairs a nonzero VerFlag to the compact 8-byte image
/// header, and also uses that header when ColorCount is 65536. The archive reader retains
/// those decisions, the WIX index ordering, palette location and DIB row alignment. Native
/// TDIB/TBitmap/HGE texture operations stay behind <see cref="IGameImageArchive"/>'s existing
/// renderer boundary; returned GameImagePixels rows are normalized top-down.
/// </summary>
public sealed class WilImageArchive : IGameImageArchive
{
    private const int WilHeaderPrefixSize = 56;
    private const int WilHeaderReadSize = 60;
    private const int WixHeaderPrefixSize = 48;
    private const int PaletteEntryCount = 256;
    private const int PaletteEntrySize = 4;
    private const int ImageInfoSize = 8;
    private const int MaximumImageCount = 10_000_000;
    private const int MaximumDimension = 3200;
    private const int MaximumBitmapPixels = 2_999_999;

    private readonly FileStream _stream;
    private readonly object _streamLock = new();
    private readonly int[] _imageOffsets;
    private readonly byte[] _paletteBgra;
    private bool _disposed;

    public string FileName { get; }
    public WilImageHeader Header { get; }
    public int ImageCount => Header.ImageCount;
    public int IndexCount => _imageOffsets.Length;
    public int BitsPerPixel { get; }
    public bool UsesCompactImageInfo { get; }
    public ReadOnlyMemory<byte> PaletteBgra => _paletteBgra;
    public IReadOnlyList<int> ImageOffsets => _imageOffsets;

    public WilImageArchive(string fileName, string? indexFileName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        FileName = Path.GetFullPath(fileName);
        string wixFile = Path.GetFullPath(indexFileName ?? Path.ChangeExtension(FileName, ".wix"));
        _stream = new FileStream(FileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        try
        {
            Header = ReadWilHeader(_stream);
            // The source checks the repaired VerFlag, not the original value. Since the
            // repair sets it to zero, this is true for every accepted source file.
            UsesCompactImageInfo = Header.VersionFlag == 0 || Header.ColorCount == 65_536;
            BitsPerPixel = Header.ColorCount switch
            {
                256 => 8,
                65_536 => 16,
                16_777_216 => 24,
                _ => 32
            };
            _paletteBgra = ReadPalette(_stream);
            _imageOffsets = LoadWixIndex(wixFile);
        }
        catch
        {
            _stream.Dispose();
            throw;
        }
    }

    /// <summary>Get dimensions and origin without reading pixel bytes.</summary>
    public bool TryGetImageSize(int index, out int width, out int height,
        out short originX, out short originY)
    {
        width = height = 0;
        originX = originY = 0;
        if (_disposed || !IsIndexed(index) || !TryReadImageInfo(index, out var info))
            return false;

        width = info.Width;
        height = info.Height;
        originX = info.OriginX;
        originY = info.OriginY;
        return true;
    }

    /// <summary>Reads and normalizes one image. Missing or legacy 1x1/2x2 records return null.</summary>
    public GameImagePixels? ReadImage(int index, GameImageVariant variant, bool resetWzlAlpha = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _ = variant; // WIL variants are color transforms applied by the downstream renderer.
        _ = resetWzlAlpha; // This option applies only to WZL data.
        if (!IsIndexed(index) || !TryReadImageInfo(index, out var info))
            return null;

        int width = info.Width;
        int height = info.Height;
        if (!IsSourceValidImage(info) || (long)width * height <= 4)
            return null;

        int sourceStride = GetDibStride(BitsPerPixel, width);
        int sourceLength = checked(sourceStride * height);
        long dataPosition = checked((long)_imageOffsets[index] + ImageInfoSize);
        if (dataPosition < WilHeaderPrefixSize || dataPosition + sourceLength > _stream.Length)
            return null;

        var sourceBottomUp = new byte[sourceLength];
        lock (_streamLock)
        {
            _stream.Position = dataPosition;
            if (!ReadExactly(_stream, sourceBottomUp))
                return null;
        }

        // TDIB stores ScanLine[0] at the last physical row. GameImages' archive contract
        // uses top-down pixels, so reverse complete padded rows while preserving stride.
        var topDown = new byte[sourceLength];
        for (int row = 0; row < height; row++)
        {
            sourceBottomUp.AsSpan((height - row - 1) * sourceStride, sourceStride)
                .CopyTo(topDown.AsSpan(row * sourceStride, sourceStride));
        }

        return new GameImagePixels(width, height, info.OriginX, info.OriginY,
            BitsPerPixel, topDown, BitsPerPixel == 8 ? _paletteBgra : default);
    }

    /// <summary>Parses a WIX header and returns its absolute WIL image offsets.</summary>
    public static int[] ReadIndexFile(string wixFile, int maximumCount = MaximumImageCount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(wixFile);
        using var stream = new FileStream(wixFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (stream.Length < WixHeaderPrefixSize)
            throw new InvalidDataException("WIX file is shorter than its 48-byte compact header.");

        Span<byte> prefix = stackalloc byte[WixHeaderPrefixSize];
        ReadExactlyOrThrow(stream, prefix, "WIX header");
        int count = BinaryPrimitives.ReadInt32LittleEndian(prefix[44..48]);
        if (count < 0 || count > maximumCount)
            throw new InvalidDataException($"Invalid WIX index count: {count}.");

        long requiredBytes = checked((long)count * sizeof(int));
        if (requiredBytes > stream.Length - WixHeaderPrefixSize)
            throw new InvalidDataException("WIX offset table is truncated.");

        var offsets = new int[count];
        Span<byte> intBuffer = stackalloc byte[4];
        for (int i = 0; i < count; i++)
        {
            ReadExactlyOrThrow(stream, intBuffer, "WIX offset table");
            offsets[i] = BinaryPrimitives.ReadInt32LittleEndian(intBuffer);
        }
        return offsets;
    }

    /// <summary>WIL's DIB row size in bytes, including four-byte scan-line alignment.</summary>
    public static int GetDibStride(int bitsPerPixel, int width)
    {
        if (bitsPerPixel is not (8 or 16 or 24 or 32) || width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        return checked(((width * bitsPerPixel + 31) / 32) * 4);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _stream.Dispose();
    }

    private bool IsIndexed(int index) => index >= 0 && index < Header.ImageCount && index < _imageOffsets.Length;

    private bool TryReadImageInfo(int index, out WilImageInfo info)
    {
        info = default;
        int offset = _imageOffsets[index];
        if (offset <= 0 || (long)offset + ImageInfoSize > _stream.Length)
            return false;

        Span<byte> bytes = stackalloc byte[ImageInfoSize];
        lock (_streamLock)
        {
            _stream.Position = offset;
            if (!ReadExactly(_stream, bytes))
                return false;
        }

        info = new WilImageInfo(
            BinaryPrimitives.ReadInt16LittleEndian(bytes),
            BinaryPrimitives.ReadInt16LittleEndian(bytes[2..]),
            BinaryPrimitives.ReadInt16LittleEndian(bytes[4..]),
            BinaryPrimitives.ReadInt16LittleEndian(bytes[6..]));
        return true;
    }

    private static bool IsSourceValidImage(WilImageInfo info) =>
        Math.Abs((int)info.OriginX) <= MaximumDimension &&
        Math.Abs((int)info.OriginY) <= MaximumDimension &&
        info.Width > 0 && info.Height > 0 &&
        info.Width < MaximumDimension && info.Height < MaximumDimension;

    private static WilImageHeader ReadWilHeader(Stream stream)
    {
        if (stream.Length < WilHeaderReadSize)
            throw new InvalidDataException("WIL file is shorter than the Delphi 60-byte image header.");

        Span<byte> bytes = stackalloc byte[WilHeaderReadSize];
        ReadExactlyOrThrow(stream, bytes, "WIL header");
        string title = ReadShortString(bytes[..41]);
        int imageCount = BinaryPrimitives.ReadInt32LittleEndian(bytes[44..48]);
        int colorCount = BinaryPrimitives.ReadInt32LittleEndian(bytes[48..52]);
        int paletteSize = BinaryPrimitives.ReadInt32LittleEndian(bytes[52..56]);
        int versionFlag = BinaryPrimitives.ReadInt32LittleEndian(bytes[56..60]);
        if (imageCount < 0 || imageCount > MaximumImageCount)
            throw new InvalidDataException($"Invalid WIL image count: {imageCount}.");

        // Preserve the source's forced repair for mounted/repacked WIL archives.
        if (versionFlag != 0)
        {
            versionFlag = 0;
            colorCount = 256;
        }
        return new WilImageHeader(title, imageCount, colorCount, paletteSize, versionFlag);
    }

    private static byte[] ReadPalette(Stream stream)
    {
        if (stream.Length < WilHeaderPrefixSize + PaletteEntryCount * PaletteEntrySize)
            throw new InvalidDataException("WIL palette is truncated.");
        var palette = new byte[PaletteEntryCount * PaletteEntrySize];
        stream.Position = WilHeaderPrefixSize;
        ReadExactlyOrThrow(stream, palette, "WIL palette");
        return palette;
    }

    private int[] LoadWixIndex(string wixFile)
    {
        if (!File.Exists(wixFile))
            return Array.Empty<int>();
        return ReadIndexFile(wixFile);
    }

    private static string ReadShortString(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty)
            return string.Empty;
        int length = Math.Min(bytes[0], bytes.Length - 1);
        return Encoding.Latin1.GetString(bytes.Slice(1, length));
    }

    private static bool ReadExactly(Stream stream, Span<byte> destination)
    {
        int total = 0;
        while (total < destination.Length)
        {
            int read = stream.Read(destination[total..]);
            if (read == 0)
                return false;
            total += read;
        }
        return true;
    }

    private static bool ReadExactly(Stream stream, byte[] destination) => ReadExactly(stream, destination.AsSpan());

    private static void ReadExactlyOrThrow(Stream stream, Span<byte> destination, string field)
    {
        if (!ReadExactly(stream, destination))
            throw new InvalidDataException($"Truncated {field}.");
    }
}
