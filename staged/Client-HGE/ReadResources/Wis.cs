using System.Buffers.Binary;
using System.Collections.Concurrent;

namespace GameOfGeeM2.CSharp.ClientHge.ReadResources;

/// <summary>
/// One entry in the WIS file's trailing index. The on-disk record is three
/// little-endian signed 32-bit integers (offset, compressed length, reserved).
/// </summary>
public readonly record struct WisIndexEntry(int Offset, int Length, int Reserved);

/// <summary>Image metadata stored immediately before each WIS pixel stream.</summary>
public readonly record struct WisImageInfo(
    byte Encryption0,
    byte Encryption1,
    byte Reserved0,
    byte Reserved1,
    short Width,
    short Height,
    short OriginX,
    short OriginY);

public enum WisImageVariant
{
    Normal,
    Gray,
    Bright
}

/// <summary>
/// Palette-indexed pixels decoded from a WIS image. WIS uses the game's shared
/// 8-bit color table; the rendering adapter owns palette expansion and texture
/// creation because those operations depend on the original HGE/DirectX layer.
/// </summary>
public sealed record WisDecodedImage(
    ReadOnlyMemory<byte> Pixels,
    int Width,
    int Height,
    int OriginX,
    int OriginY);

/// <summary>
/// Boundary for the legacy DIB, game palette and DirectX texture operations.
/// Implementations should preserve the original NewTexture[Gray|Bright] and
/// TBitmap palette behavior. Returned objects are disposed when this reader is.
/// </summary>
public interface IWisImageRenderer
{
    object CreateTexture(WisDecodedImage image, WisImageVariant variant);
    object CreateBitmap(WisDecodedImage image);
}

/// <summary>
/// Reads the WISA/WIS indexed image container. The original unit used either a
/// TFileStream or a memory-mapped TMapStream; this port snapshots the file bytes
/// so that seeking, decoding and metadata reads are deterministic and safe.
/// </summary>
public sealed class WisImages : IDisposable
{
    private const int FileHeaderSize = 0x200;
    private const int IndexEntrySize = 12;
    private const int ImageInfoSize = 12;
    private const int MaxPixelCount = 999_998;

    private readonly object _gate = new();
    private readonly IWisImageRenderer _renderer;
    private readonly ConcurrentDictionary<(int Index, WisImageVariant Variant), object> _textures = new();
    private readonly ConcurrentDictionary<int, object> _bitmaps = new();
    private byte[]? _fileData;
    private WisIndexEntry[] _index = Array.Empty<WisIndexEntry>();
    private WisImageInfo?[] _metadata = Array.Empty<WisImageInfo?>();
    private bool _disposed;

    public WisImages(string fileName, IWisImageRenderer renderer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(renderer);
        FileName = fileName;
        _renderer = renderer;
    }

    public string FileName { get; }
    public bool Initialized { get { lock (_gate) return _fileData is not null; } }
    public int ImageCount { get { lock (_gate) return _index.Length; } }
    public IReadOnlyList<WisIndexEntry> Index => _index;

    /// <summary>Loads the file and scans its trailing array of 12-byte records.</summary>
    public void Initialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var bytes = File.ReadAllBytes(FileName);
        if (bytes.Length < FileHeaderSize)
            throw new InvalidDataException("The WIS file is shorter than its 512-byte header.");

        var entriesReverse = new List<WisIndexEntry>();
        var cursor = bytes.Length;
        while (cursor > FileHeaderSize)
        {
            cursor -= IndexEntrySize;
            if (cursor < FileHeaderSize)
                break;

            var entry = ReadIndexEntry(bytes.AsSpan(cursor, IndexEntrySize));
            if (entry.Offset < FileHeaderSize || entry.Offset >= bytes.Length || entry.Length < 1 ||
                (long)entry.Offset + ImageInfoSize + entry.Length > bytes.Length)
                break;

            entriesReverse.Add(entry);
            // The first image normally starts at byte 512. This is the stopping
            // condition used by the Delphi reader when walking back from EOF.
            if (entry.Offset <= FileHeaderSize)
                break;
        }

        entriesReverse.Reverse();
        lock (_gate)
        {
            ClearCaches();
            _fileData = bytes;
            _index = entriesReverse.ToArray();
            _metadata = new WisImageInfo?[_index.Length];
        }
    }

    /// <summary>
    /// Returns image dimensions and origin without decoding the pixel stream.
    /// Unlike an inherited cache-list guard in the Delphi implementation, this
    /// checks the actual image index so metadata can be queried before drawing.
    /// </summary>
    public bool TryGetImageSize(int index, out int width, out int height, out int originX, out int originY)
    {
        width = height = originX = originY = 0;
        lock (_gate)
        {
            if (_fileData is null || (uint)index >= (uint)_index.Length || !TryReadInfo(_fileData, _index[index], out var info))
                return false;
            width = info.Width;
            height = info.Height;
            originX = info.OriginX;
            originY = info.OriginY;
            _metadata[index] = info;
            return true;
        }
    }

    public object? GetCachedImage(int index, out int originX, out int originY) =>
        GetTexture(index, WisImageVariant.Normal, out originX, out originY);

    public object? GetCachedGrayImage(int index, out int originX, out int originY) =>
        GetTexture(index, WisImageVariant.Gray, out originX, out originY);

    public object? GetCachedBrightImage(int index, out int originX, out int originY) =>
        GetTexture(index, WisImageVariant.Bright, out originX, out originY);

    public object? GetBitmap(int index, out int originX, out int originY)
    {
        originX = originY = 0;
        if (!TryGetDecodedImage(index, out var decoded))
            return null;
        originX = decoded.OriginX;
        originY = decoded.OriginY;
        return _bitmaps.GetOrAdd(index, _ => _renderer.CreateBitmap(decoded));
    }

    /// <summary>Releases all cached renderer objects and the loaded file snapshot.</summary>
    public void Close()
    {
        lock (_gate)
        {
            ClearCaches();
            _fileData = null;
            _index = Array.Empty<WisIndexEntry>();
            _metadata = Array.Empty<WisImageInfo?>();
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        Close();
        _disposed = true;
    }

    /// <summary>
    /// Decodes the WIS run stream. A nonzero control byte repeats the next byte
    /// that many times; a zero byte is followed by a literal count and bytes.
    /// The decoder clips runs at the requested image size like the old pointer
    /// loop, while rejecting reads beyond the compressed span.
    /// </summary>
    public static bool TryDecodeWis(ReadOnlySpan<byte> source, int width, int height, out byte[] pixels)
    {
        pixels = Array.Empty<byte>();
        if (width <= 0 || height <= 0 || (long)width * height > MaxPixelCount)
            return false;

        var pixelCount = checked(width * height);
        pixels = new byte[pixelCount];
        var input = 0;
        var output = 0;
        while (input < source.Length && output < pixelCount)
        {
            var count = source[input++];
            if (count == 0)
            {
                if (input >= source.Length)
                    return false;
                var literalCount = source[input++];
                var copyCount = Math.Min(Math.Min((int)literalCount, source.Length - input), pixelCount - output);
                source.Slice(input, copyCount).CopyTo(pixels.AsSpan(output));
                input += copyCount;
                output += copyCount;
                if (copyCount != literalCount)
                    return false;
            }
            else
            {
                if (input >= source.Length)
                    return false;
                var repeat = source[input++];
                var writeCount = Math.Min((int)count, pixelCount - output);
                pixels.AsSpan(output, writeCount).Fill(repeat);
                output += writeCount;
            }
        }

        return output == pixelCount;
    }

    private object? GetTexture(int index, WisImageVariant variant, out int originX, out int originY)
    {
        originX = originY = 0;
        if (!TryGetDecodedImage(index, out var decoded))
            return null;
        originX = decoded.OriginX;
        originY = decoded.OriginY;
        return _textures.GetOrAdd((index, variant), _ => _renderer.CreateTexture(decoded, variant));
    }

    private bool TryGetDecodedImage(int index, out WisDecodedImage decoded)
    {
        decoded = null!;
        byte[]? bytes;
        WisIndexEntry entry;
        WisImageInfo info;
        lock (_gate)
        {
            if (_fileData is null || (uint)index >= (uint)_index.Length)
                return false;
            bytes = _fileData;
            entry = _index[index];
            if (_metadata[index] is { } cached)
                info = cached;
            else if (TryReadInfo(bytes, entry, out info))
                _metadata[index] = info;
            else
                return false;
        }

        var pixelsSize = (long)info.Width * info.Height;
        if (info.Width <= 0 || info.Height <= 0 || pixelsSize <= 4 || pixelsSize > MaxPixelCount)
            return false;

        var payloadOffset = (long)entry.Offset + ImageInfoSize;
        var payloadEnd = payloadOffset + entry.Length;
        if (payloadOffset < 0 || payloadEnd > bytes.Length)
            return false;
        var payload = bytes.AsSpan((int)payloadOffset, entry.Length);
        byte[] pixels;
        if (info.Encryption0 == 1)
        {
            if (!TryDecodeWis(payload, info.Width, info.Height, out pixels))
                return false;
        }
        else
        {
            if (payload.Length < pixelsSize)
                return false;
            pixels = payload[..(int)pixelsSize].ToArray();
        }

        decoded = new WisDecodedImage(pixels, info.Width, info.Height, info.OriginX, info.OriginY);
        return true;
    }

    private static bool TryReadInfo(ReadOnlySpan<byte> bytes, WisIndexEntry entry, out WisImageInfo info)
    {
        info = default;
        var position = (long)entry.Offset;
        if (position < 0 || position + ImageInfoSize > bytes.Length)
            return false;
        var span = bytes.Slice((int)position, ImageInfoSize);
        info = new WisImageInfo(
            span[0], span[1], span[2], span[3],
            BinaryPrimitives.ReadInt16LittleEndian(span[4..]),
            BinaryPrimitives.ReadInt16LittleEndian(span[6..]),
            BinaryPrimitives.ReadInt16LittleEndian(span[8..]),
            BinaryPrimitives.ReadInt16LittleEndian(span[10..]));
        return true;
    }

    private static WisIndexEntry ReadIndexEntry(ReadOnlySpan<byte> bytes) => new(
        BinaryPrimitives.ReadInt32LittleEndian(bytes),
        BinaryPrimitives.ReadInt32LittleEndian(bytes[4..]),
        BinaryPrimitives.ReadInt32LittleEndian(bytes[8..]));

    private void ClearCaches()
    {
        foreach (var value in _textures.Values)
            (value as IDisposable)?.Dispose();
        foreach (var value in _bitmaps.Values)
            (value as IDisposable)?.Dispose();
        _textures.Clear();
        _bitmaps.Clear();
    }
}
