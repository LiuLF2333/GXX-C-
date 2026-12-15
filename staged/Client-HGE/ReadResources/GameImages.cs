using System.Buffers.Binary;
using System.Collections.ObjectModel;
using System.Diagnostics;

namespace GameOfGeeM2.CSharp.ClientHge.ReadResources;

public enum GameImageVariant
{
    Normal,
    Gray,
    Bright
}

public enum GameImageLibraryType
{
    UseCache,
    LoadBitmap,
    LoadBitmapFile,
    LoadMemory
}

/// <summary>
/// Decoded logical image pixels. Indexed pixels have one byte per pixel and a BGRA
/// palette (1024 bytes); 16-bit pixels use RGB565; 24-bit pixels are BGR; 32-bit
/// pixels are BGRA. Rows are top-down here. WIS/WZL adapters should normalize their
/// file-specific DIB orientation before returning this value.
/// </summary>
public sealed record GameImagePixels(
    int Width,
    int Height,
    short OriginX,
    short OriginY,
    int BitsPerPixel,
    ReadOnlyMemory<byte> Pixels,
    ReadOnlyMemory<byte> Palette = default)
{
    public void Validate()
    {
        if (Width <= 0 || Height <= 0 || Width > GameImages.MaxImageWidth || Height > GameImages.MaxImageHeight)
            throw new InvalidDataException($"Invalid game image dimensions {Width}x{Height}.");
        if (checked((long)Width * Height) > GameImages.MaxImageSize)
            throw new InvalidDataException("Game image exceeds the legacy MAX_IMAGE_SIZE limit.");
        if (BitsPerPixel is not (8 or 16 or 24 or 32))
            throw new InvalidDataException($"Unsupported game image depth: {BitsPerPixel}.");
        int bytesPerPixel = BitsPerPixel / 8;
        if (Pixels.Length < checked(Width * Height * bytesPerPixel))
            throw new InvalidDataException("Decoded game image pixel buffer is truncated.");
        if (BitsPerPixel == 8 && Palette.Length < 1024)
            throw new InvalidDataException("An indexed image requires a 256-entry BGRA palette.");
    }
}

/// <summary>WIL/WIS/WZL readers implement this archive boundary.</summary>
public interface IGameImageArchive : IDisposable
{
    int ImageCount { get; }
    string FileName { get; }
    bool TryGetImageSize(int index, out int width, out int height, out short originX, out short originY);
    GameImagePixels? ReadImage(int index, GameImageVariant variant, bool resetWzlAlpha = false);
}

/// <summary>
/// Host implementation owns HGE/DirectX texture construction and any native bitmap type.
/// The cache manager disposes values through this interface when they are evicted.
/// </summary>
public interface IGameImageRenderer
{
    object CreateTexture(GameImagePixels image, GameImageVariant variant, uint transparentColor, bool d3dFormat);
    object CreateBitmap(GameImagePixels image);
    void DrawZoom(object canvas, object bitmap, int x, int y, int width, int height);
    /// <summary>
    /// Draws the bitmap scaled to the target dimensions. With leftZero false, the
    /// rendered image is positioned above y by its target height, matching Delphi.
    /// </summary>
    void DrawZoomEx(object canvas, int x, int y, object bitmap, int width, int height, bool leftZero);
    void DisposeResource(object resource);
}

public sealed class GameImageEntry
{
    public ushort Width { get; internal set; }
    public ushort Height { get; internal set; }
    public short OriginX { get; internal set; }
    public short OriginY { get; internal set; }
    public object? Surface { get; internal set; }
    public object? Gray { get; internal set; }
    public object? Bright { get; internal set; }
    public object? Bitmap { get; internal set; }
    public uint LatestTime { get; internal set; }
    public uint LatestGrayTime { get; internal set; }
    public uint LatestBrightTime { get; internal set; }
    public bool UpdateStart { get; set; }
    public uint UpdateStartTick { get; set; }
    public bool UpdateStop { get; set; }
}

/// <summary>
/// Managed cache and pixel conversion layer for the Delphi TGameImages base class.
/// Concrete archive parsing is delegated to IGameImageArchive and native rendering to
/// IGameImageRenderer. Cache lists preserve the legacy per-variant touch order and the
/// 5-second/15-second idle eviction policy.
/// </summary>
public sealed class GameImages : IDisposable
{
    public const int MaxImageSize = 8 << 10 << 10;
    public const int MaxImageWidth = 3200;
    public const int MaxImageHeight = 3200;

    private readonly object _gate = new();
    private readonly IGameImageArchive _archive;
    private readonly IGameImageRenderer _renderer;
    private readonly List<int> _normalOrder = new();
    private readonly List<int> _grayOrder = new();
    private readonly List<int> _brightOrder = new();
    private readonly Action<string, bool>? _debugOutput;
    private readonly Func<uint> _tickCount;
    // Delphi's FreeOldMemorys_Ex throttles this lightweight sweep to one pass
    // every ten seconds; archive readers invoke it before lazy texture loads.
    private uint _lastMemorySweep;
    private bool _disposed;

    public GameImages(IGameImageArchive archive, IGameImageRenderer renderer, Action<string, bool>? debugOutput = null, Func<uint>? tickCount = null)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(renderer);
        _archive = archive;
        _renderer = renderer;
        _debugOutput = debugOutput;
        _tickCount = tickCount ?? (() => unchecked((uint)Environment.TickCount));
        FileName = archive.FileName;
        ImageCount = archive.ImageCount;
        Entries = Enumerable.Range(0, ImageCount).Select(_ => new GameImageEntry()).ToArray();
        LibraryType = GameImageLibraryType.UseCache;
        BitCount = 8;
        TransparentColor = 0xFF000000;
        IndexFileName = DeriveIndexFileName(FileName);
        Initialized = true;
        NeedUpdate = true;
    }

    public string FileName { get; private set; }
    public string IndexFileName { get; set; }
    public int ImageCount { get; }
    public byte BitCount { get; set; }
    public bool Initialized { get; set; }
    public GameImageLibraryType LibraryType { get; set; }
    public uint TransparentColor { get; set; }
    public bool D3DFormat { get; set; }
    public bool ResetWzlAlpha { get; set; }
    public bool NeedUpdate { get; set; }
    public IReadOnlyList<GameImageEntry> Entries { get; }
    public IReadOnlyList<int> NormalCacheOrder { get { lock (_gate) return new ReadOnlyCollection<int>(_normalOrder.ToArray()); } }
    public IReadOnlyList<int> GrayCacheOrder { get { lock (_gate) return new ReadOnlyCollection<int>(_grayOrder.ToArray()); } }
    public IReadOnlyList<int> BrightCacheOrder { get { lock (_gate) return new ReadOnlyCollection<int>(_brightOrder.ToArray()); } }

    public static string DeriveIndexFileName(string fileName)
    {
        string extension = Path.GetExtension(fileName);
        string indexExtension = extension.Equals(".wil", StringComparison.OrdinalIgnoreCase) ? ".wix"
            : extension.Equals(".wzl", StringComparison.OrdinalIgnoreCase) ? ".wzx"
            : extension;
        return Path.ChangeExtension(fileName, indexExtension);
    }

    public bool TryLock() => Monitor.TryEnter(_gate);
    public void Lock() => Monitor.Enter(_gate);
    public void Unlock() => Monitor.Exit(_gate);

    public GameImageEntry? GetEntry(int index) => IsValidIndex(index) ? Entries[index] : null;
    public object? GetImageArray(int index) => GetEntry(index)?.Surface;
    public object? GetGrayArray(int index) => GetEntry(index)?.Gray;
    public object? GetBrightArray(int index) => GetEntry(index)?.Bright;
    public bool GetNeedUpdate(int index) => NeedUpdate && IsValidIndex(index) && !Entries[index].UpdateStop;

    public object? GetCachedImage(int index, out int originX, out int originY) => GetCached(index, GameImageVariant.Normal, out originX, out originY);
    public object? GetCachedGrayImage(int index, out int originX, out int originY) => GetCached(index, GameImageVariant.Gray, out originX, out originY);
    public object? GetCachedBrightImage(int index, out int originX, out int originY) => GetCached(index, GameImageVariant.Bright, out originX, out originY);

    private object? GetCached(int index, GameImageVariant variant, out int originX, out int originY)
    {
        originX = originY = 0;
        ThrowIfDisposed();
        if (!IsValidIndex(index)) return null;
        lock (_gate)
        {
            FreeOldMemorysEx();
            GameImageEntry entry = Entries[index];
            originX = entry.OriginX;
            originY = entry.OriginY;
            object? value = GetVariant(entry, variant);
            if (value is not null)
            {
                Touch(index, variant);
                SetTimestamp(entry, variant, _tickCount());
                return value;
            }

            GameImagePixels? decoded = _archive.ReadImage(index, variant, ResetWzlAlpha);
            if (decoded is null) return null;
            decoded.Validate();
            entry.Width = checked((ushort)decoded.Width);
            entry.Height = checked((ushort)decoded.Height);
            entry.OriginX = decoded.OriginX;
            entry.OriginY = decoded.OriginY;
            originX = entry.OriginX;
            originY = entry.OriginY;

            value = variant == GameImageVariant.Normal
                ? _renderer.CreateTexture(decoded, variant, TransparentColor, D3DFormat)
                : _renderer.CreateTexture(decoded, variant, TransparentColor, D3DFormat);
            SetVariant(entry, variant, value);
            SetTimestamp(entry, variant, _tickCount());
            Touch(index, variant);
            return value;
        }
    }

    public object? GetBitmap(int index, out int originX, out int originY)
    {
        originX = originY = 0;
        ThrowIfDisposed();
        if (!IsValidIndex(index)) return null;
        lock (_gate)
        {
            GameImageEntry entry = Entries[index];
            originX = entry.OriginX;
            originY = entry.OriginY;
            if (entry.Bitmap is not null) return entry.Bitmap;
            GameImagePixels? decoded = _archive.ReadImage(index, GameImageVariant.Normal, ResetWzlAlpha);
            if (decoded is null) return null;
            decoded.Validate();
            entry.Width = checked((ushort)decoded.Width);
            entry.Height = checked((ushort)decoded.Height);
            entry.OriginX = decoded.OriginX;
            entry.OriginY = decoded.OriginY;
            originX = entry.OriginX;
            originY = entry.OriginY;
            entry.Bitmap = _renderer.CreateBitmap(decoded);
            return entry.Bitmap;
        }
    }

    public bool TryGetImageSize(int index, out (int Width, int Height) size, out (short X, short Y) point)
    {
        size = default;
        point = default;
        if (!IsValidIndex(index) || !_archive.TryGetImageSize(index, out int width, out int height, out short x, out short y)) return false;
        size = (width, height);
        point = (x, y);
        GameImageEntry entry = Entries[index];
        entry.Width = checked((ushort)width);
        entry.Height = checked((ushort)height);
        entry.OriginX = x;
        entry.OriginY = y;
        return true;
    }

    public void ClearCache()
    {
        ThrowIfDisposed();
        lock (_gate)
        {
            _normalOrder.Clear();
            _grayOrder.Clear();
            _brightOrder.Clear();
            foreach (GameImageEntry entry in Entries)
            {
                entry.Surface = ReleaseResource(entry.Surface);
                entry.Gray = ReleaseResource(entry.Gray);
                entry.Bright = ReleaseResource(entry.Bright);
                entry.Bitmap = ReleaseResource(entry.Bitmap);
            }
        }
    }

    public void ClearCacheFilter(IEnumerable<int> indexes)
    {
        ArgumentNullException.ThrowIfNull(indexes);
        ThrowIfDisposed();
        lock (_gate)
        {
            foreach (int index in indexes.Distinct())
            {
                if (!IsValidIndex(index)) continue;
                Entries[index].Surface = ReleaseResource(Entries[index].Surface);
                Entries[index].Gray = ReleaseResource(Entries[index].Gray);
                Entries[index].Bright = ReleaseResource(Entries[index].Bright);
                Entries[index].Bitmap = ReleaseResource(Entries[index].Bitmap);
                _normalOrder.Remove(index);
                _grayOrder.Remove(index);
                _brightOrder.Remove(index);
            }
        }
    }

    /// <summary>Evict non-current normal textures idle for five seconds.</summary>
    public void FreeOldMemorys(int currentIndex, int budgetMilliseconds = 10) => Evict(_normalOrder, GameImageVariant.Normal, currentIndex, 5_000, budgetMilliseconds);
    public void FreeOldGrayMemorys(int currentIndex, int budgetMilliseconds = 6) => Evict(_grayOrder, GameImageVariant.Gray, currentIndex, 5_000, budgetMilliseconds);
    public void FreeOldBrightMemorys(int currentIndex, int budgetMilliseconds = 6) => Evict(_brightOrder, GameImageVariant.Bright, currentIndex, 5_000, budgetMilliseconds);

    /// <summary>
    /// Periodic sweep matching TGameImages.FreeOldMemorys: normal textures age out
    /// after 15s (10s for a one-minute clear pass), while gray/bright effects age out
    /// after 3s. A bounded scan prevents cache cleanup from stalling a render frame.
    /// </summary>
    public void FreeOldMemorys(bool clearOneMinute = false, int budgetMilliseconds = 10)
    {
        uint normalLimit = clearOneMinute ? 10_000u : 15_000u;
        Evict(_normalOrder, GameImageVariant.Normal, -1, normalLimit, budgetMilliseconds);
        Evict(_grayOrder, GameImageVariant.Gray, -1, 3_000, budgetMilliseconds);
        Evict(_brightOrder, GameImageVariant.Bright, -1, 3_000, budgetMilliseconds);
    }

    private void Evict(List<int> order, GameImageVariant variant, int protectedIndex, uint idleLimit, int budgetMilliseconds)
    {
        if (!Initialized || budgetMilliseconds < 0 || !TryLock()) return;
        try
        {
            uint start = _tickCount();
            int cursor = 0;
            while (cursor < order.Count)
            {
                int index = order[cursor];
                if (!IsValidIndex(index))
                {
                    order.RemoveAt(cursor);
                    continue;
                }
                GameImageEntry entry = Entries[index];
                object? resource = GetVariant(entry, variant);
                uint stamp = GetTimestamp(entry, variant);
                if (index != protectedIndex && (resource is null || unchecked(_tickCount() - stamp) > idleLimit))
                {
                    order.RemoveAt(cursor);
                    ReleaseVariant(entry, variant);
                    continue;
                }
                cursor++;
                if (unchecked(_tickCount() - start) > (uint)budgetMilliseconds) break;
            }
        }
        finally { Unlock(); }
    }

    /// <summary>
    /// Short sweep used by the Delphi WIL/WIS/WZL readers before lazy loads.
    /// It runs at most once per ten seconds and releases resources idle for
    /// more than three seconds.
    /// </summary>
    private void FreeOldMemorysEx()
    {
        uint now = _tickCount();
        if (unchecked(now - _lastMemorySweep) < 10_000u)
            return;
        _lastMemorySweep = now;

        // Delphi's FreeOldMemorys_Ex walks each index list from the end to the
        // beginning without a time budget.  The normal FreeOldMemorys overloads
        // intentionally use a bounded cursor, but applying that budget here can
        // leave stale entries behind for another ten-second sweep (and changes
        // the order in which duplicate/null entries are removed).  Keep the
        // dedicated Ex path as a complete, reverse-order sweep.
        SweepEx(_normalOrder, GameImageVariant.Normal, now);
        SweepEx(_brightOrder, GameImageVariant.Bright, now);
        SweepEx(_grayOrder, GameImageVariant.Gray, now);
    }

    private void SweepEx(List<int> order, GameImageVariant variant, uint now)
    {
        for (int cursor = order.Count - 1; cursor >= 0; cursor--)
        {
            int index = order[cursor];
            // Delphi leaves out-of-range list entries untouched in this
            // compatibility routine; only valid image slots participate in
            // the nil/stale checks below.
            if (!IsValidIndex(index))
                continue;

            GameImageEntry entry = Entries[index];
            object? resource = GetVariant(entry, variant);
            if (resource is null || unchecked(now - GetTimestamp(entry, variant)) > 3_000u)
            {
                order.RemoveAt(cursor);
                if (resource is not null)
                    ReleaseVariant(entry, variant);
            }
        }
    }

    private void Touch(int index, GameImageVariant variant)
    {
        List<int> order = GetOrder(variant);
        order.Remove(index);
        order.Add(index);
    }

    private static object? GetVariant(GameImageEntry entry, GameImageVariant variant) => variant switch
    {
        GameImageVariant.Normal => entry.Surface,
        GameImageVariant.Gray => entry.Gray,
        GameImageVariant.Bright => entry.Bright,
        _ => throw new ArgumentOutOfRangeException(nameof(variant))
    };

    private static void SetVariant(GameImageEntry entry, GameImageVariant variant, object? value)
    {
        switch (variant)
        {
            case GameImageVariant.Normal: entry.Surface = value; break;
            case GameImageVariant.Gray: entry.Gray = value; break;
            case GameImageVariant.Bright: entry.Bright = value; break;
            default: throw new ArgumentOutOfRangeException(nameof(variant));
        }
    }

    private static uint GetTimestamp(GameImageEntry entry, GameImageVariant variant) => variant switch
    {
        GameImageVariant.Normal => entry.LatestTime,
        GameImageVariant.Gray => entry.LatestGrayTime,
        GameImageVariant.Bright => entry.LatestBrightTime,
        _ => 0
    };

    private static void SetTimestamp(GameImageEntry entry, GameImageVariant variant, uint tick)
    {
        switch (variant)
        {
            case GameImageVariant.Normal: entry.LatestTime = tick; break;
            case GameImageVariant.Gray: entry.LatestGrayTime = tick; break;
            case GameImageVariant.Bright: entry.LatestBrightTime = tick; break;
        }
    }

    private List<int> GetOrder(GameImageVariant variant) => variant switch
    {
        GameImageVariant.Normal => _normalOrder,
        GameImageVariant.Gray => _grayOrder,
        GameImageVariant.Bright => _brightOrder,
        _ => throw new ArgumentOutOfRangeException(nameof(variant))
    };

    private void ReleaseVariant(GameImageEntry entry, GameImageVariant variant)
    {
        switch (variant)
        {
            case GameImageVariant.Normal: entry.Surface = ReleaseResource(entry.Surface); break;
            case GameImageVariant.Gray: entry.Gray = ReleaseResource(entry.Gray); break;
            case GameImageVariant.Bright: entry.Bright = ReleaseResource(entry.Bright); break;
        }
    }

    private object? ReleaseResource(object? resource)
    {
        if (resource is not null)
        {
            try { _renderer.DisposeResource(resource); }
            catch (Exception ex) { _debugOutput?.Invoke($"[Exception] Texture.Free: {ex.Message}", true); }
        }
        return null;
    }

    public static int WidthBytes(byte bitCount, int width)
    {
        if (width < 0) throw new ArgumentOutOfRangeException(nameof(width));
        return checked(((width * bitCount + 31) / 32) * 4);
    }

    /// <summary>Returns the next power of two, with the legacy minimum of 2.</summary>
    public static int ANS(int value)
    {
        if (value <= 1) return 2;
        if ((value & (value - 1)) == 0) return value;
        if (value > 1 << 30) throw new ArgumentOutOfRangeException(nameof(value));
        return checked((int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)value));
    }

    public static byte[] FileData32(GameImagePixels source) => ToBitmap(source, GameImageVariant.Normal);
    public static byte[] FileDataBright32(GameImagePixels source) => ToBitmap(source, GameImageVariant.Bright);
    public static byte[] FileDataGray32(GameImagePixels source) => ToBitmap(source, GameImageVariant.Gray);

    public static byte[] ToBitmap(GameImagePixels source, GameImageVariant variant)
    {
        source.Validate();
        int width = source.Width, height = source.Height;
        int stride = checked(width * 4);
        byte[] result = CreateBitmapHeader(width, height, 32, stride * height, Array.Empty<byte>());
        Span<byte> output = result.AsSpan(54);
        for (int y = 0; y < height; y++)
        {
            ReadOnlySpan<byte> row = source.Pixels.Span.Slice(y * width * (source.BitsPerPixel / 8), width * (source.BitsPerPixel / 8));
            Span<byte> dst = output.Slice(y * stride, stride);
            for (int x = 0; x < width; x++)
            {
                (byte b, byte g, byte r, byte a) = ReadBgra(source, row, x);
                if (variant == GameImageVariant.Normal)
                {
                    dst[x * 4] = b; dst[x * 4 + 1] = g; dst[x * 4 + 2] = r;
                    dst[x * 4 + 3] = source.BitsPerPixel == 32 ? a : (byte)255;
                }
                else if ((r | g | b) == 0)
                {
                    dst.Slice(x * 4, 4).Clear();
                }
                else if (variant == GameImageVariant.Gray)
                {
                    byte gray = (byte)((r + g + b) / 3);
                    dst[x * 4] = dst[x * 4 + 1] = dst[x * 4 + 2] = gray;
                    dst[x * 4 + 3] = 0; // TGameImages writes rgbReserved := 0 for derived DIBs.
                }
                else
                {
                    dst[x * 4] = Bright(b); dst[x * 4 + 1] = Bright(g); dst[x * 4 + 2] = Bright(r);
                    dst[x * 4 + 3] = 0;
                }
            }
        }
        return result;
    }

    private static (byte B, byte G, byte R, byte A) ReadBgra(GameImagePixels image, ReadOnlySpan<byte> row, int x)
    {
        switch (image.BitsPerPixel)
        {
            case 8:
                int paletteOffset = row[x] * 4;
                ReadOnlySpan<byte> palette = image.Palette.Span.Slice(paletteOffset, 4);
                byte alpha = palette[3] == 0 && palette[0] == 0 && palette[1] == 0 && palette[2] == 0 ? (byte)0 : (byte)255;
                return (palette[0], palette[1], palette[2], alpha);
            case 16:
                ushort rgb = BinaryPrimitives.ReadUInt16LittleEndian(row.Slice(x * 2, 2));
                if (rgb == 0) return (0, 0, 0, 0);
                byte b = (byte)((rgb & 0x1F) << 3);
                byte g = (byte)(((rgb >> 5) & 0x3F) << 2);
                byte r = (byte)(((rgb >> 11) & 0x1F) << 3);
                return (b, g, r, 255);
            case 24:
                int i24 = x * 3;
                return (row[i24], row[i24 + 1], row[i24 + 2], 255);
            case 32:
                int i32 = x * 4;
                return (row[i32], row[i32 + 1], row[i32 + 2], row[i32 + 3]);
            default: throw new InvalidDataException("Unsupported pixel depth.");
        }
    }

    private static byte Bright(byte value) => (byte)Math.Min(255, (int)Math.Round(value * 1.3, MidpointRounding.ToEven));

    public static byte[] CreateBitmapHeader(int width, int height, int bitsPerPixel, int pixelDataSize, ReadOnlySpan<byte> palette)
    {
        if (width <= 0 || height <= 0 || bitsPerPixel is not (8 or 16 or 24 or 32)) throw new ArgumentOutOfRangeException();
        int paletteSize = bitsPerPixel == 8 ? 1024 : 0;
        if (bitsPerPixel == 8 && palette.Length < paletteSize) throw new ArgumentException("8-bit bitmap requires 1024 palette bytes.", nameof(palette));
        int dataOffset = checked(14 + 40 + paletteSize);
        int fileSize = checked(dataOffset + pixelDataSize);
        byte[] bytes = new byte[fileSize];
        Span<byte> span = bytes;
        span[0] = (byte)'B'; span[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(span[2..6], fileSize);
        BinaryPrimitives.WriteInt32LittleEndian(span[10..14], dataOffset);
        BinaryPrimitives.WriteInt32LittleEndian(span[14..18], 40);
        BinaryPrimitives.WriteInt32LittleEndian(span[18..22], width);
        BinaryPrimitives.WriteInt32LittleEndian(span[22..26], -height); // top-down DIB, as in the Delphi source
        BinaryPrimitives.WriteUInt16LittleEndian(span[26..28], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(span[28..30], checked((ushort)bitsPerPixel));
        BinaryPrimitives.WriteUInt32LittleEndian(span[30..34], 0);
        BinaryPrimitives.WriteInt32LittleEndian(span[34..38], pixelDataSize);
        if (paletteSize != 0) palette[..paletteSize].CopyTo(span[54..]);
        return bytes;
    }

    public byte[]? GetBitmapFile(int index, GameImageVariant variant = GameImageVariant.Normal)
    {
        if (!IsValidIndex(index)) return null;
        GameImagePixels? pixels = _archive.ReadImage(index, variant, ResetWzlAlpha);
        return pixels is null ? null : ToBitmap(pixels, variant);
    }

    public void DrawZoom(object canvas, int x, int y, int index, double zoom)
    {
        if (!double.IsFinite(zoom) || zoom <= 0) return;
        object? bitmap = GetBitmap(index, out _, out _);
        GameImageEntry? entry = GetEntry(index);
        if (bitmap is null || entry is null) return;
        int width = checked((int)Math.Round(entry.Width * zoom, MidpointRounding.ToEven));
        int height = checked((int)Math.Round(entry.Height * zoom, MidpointRounding.ToEven));
        if (width > 0 && height > 0) _renderer.DrawZoom(canvas, bitmap, x, y, width, height);
    }

    public void DrawZoomEx(object canvas, int x, int y, int index, double zoom, bool leftZero)
    {
        if (!double.IsFinite(zoom) || zoom <= 0) return;
        object? bitmap = GetBitmap(index, out _, out _);
        GameImageEntry? entry = GetEntry(index);
        if (bitmap is null || entry is null) return;
        int width = checked((int)Math.Round(entry.Width * zoom, MidpointRounding.ToEven));
        int height = checked((int)Math.Round(entry.Height * zoom, MidpointRounding.ToEven));
        if (width > 0 && height > 0) _renderer.DrawZoomEx(canvas, x, y, bitmap, width, height, leftZero);
    }

    private bool IsValidIndex(int index) => (uint)index < (uint)ImageCount;
    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    public void Dispose()
    {
        if (_disposed) return;
        lock (_gate)
        {
            if (_disposed) return;
            foreach (GameImageEntry entry in Entries)
            {
                entry.Surface = ReleaseResource(entry.Surface);
                entry.Gray = ReleaseResource(entry.Gray);
                entry.Bright = ReleaseResource(entry.Bright);
                entry.Bitmap = ReleaseResource(entry.Bitmap);
            }
            _normalOrder.Clear(); _grayOrder.Clear(); _brightOrder.Clear();
            _archive.Dispose();
            _disposed = true;
        }
        GC.SuppressFinalize(this);
    }
}
