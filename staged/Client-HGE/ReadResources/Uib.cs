using GameOfGeeM2.CSharp.ClientHge.ReadResources;

namespace GameOfGeeM2.CSharp.ClientHge.ReadResources;

/// <summary>
/// Decodes one named UIB image file into the common pixel representation. The legacy
/// implementation delegates this work to TDIB.LoadFromFile; a Windows DIB adapter can
/// preserve its palette, origin, bit depth and bottom-up row conventions here.
/// </summary>
public interface IUibImageDecoder
{
    GameImagePixels? Load(string fileName);
}

/// <summary>Adapter for the update engine used when a named UIB image is absent.</summary>
public interface IUibImageUpdateHost
{
    bool AutoUpdate { get; }
    bool DeviceInitialized { get; }
    bool Add(string fileName, int imageIndex, Action<Stream?> completed);
}

/// <summary>
/// Managed port of TUibImages. UIB is a name-indexed collection of standalone DIB image
/// files rather than a WIL/WIS/WZL archive. The source loads files lazily, caches normal,
/// grayscale and bright textures independently, and requests missing files from the update
/// engine. File parsing and native texture creation remain explicit adapters.
/// </summary>
public sealed class TUibImages : IDisposable
{
    private sealed class Entry
    {
        public object? Surface;
        public object? Gray;
        public object? Bright;
        public int Width;
        public int Height;
        public short OriginX;
        public short OriginY;
        public uint LastNormal;
        public uint LastGray;
        public uint LastBright;
        public bool UpdateStarted;
        public bool UpdateStopped;
    }

    private readonly object _gate = new();
    private readonly List<string> _fileList = new();
    private readonly List<Entry> _entries = new();
    private readonly List<int> _normalOrder = new();
    private readonly List<int> _grayOrder = new();
    private readonly List<int> _brightOrder = new();
    private readonly IUibImageDecoder _decoder;
    private readonly IGameImageRenderer _renderer;
    private readonly IUibImageUpdateHost? _updates;
    private readonly Func<uint> _tickCount;
    private readonly Action<string>? _debug;
    private uint _lastMemorySweep;
    private bool _disposed;

    public TUibImages(IUibImageDecoder decoder, IGameImageRenderer renderer,
        IUibImageUpdateHost? updates = null, Func<uint>? tickCount = null,
        Action<string>? debugOutput = null)
    {
        _decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));
        _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
        _updates = updates;
        _tickCount = tickCount ?? (() => unchecked((uint)Environment.TickCount));
        _debug = debugOutput;
    }

    public bool Initialized { get; private set; }
    public int ImageCount { get { lock (_gate) return _fileList.Count; } }
    public byte BitCount { get; private set; } = 8;
    public uint TransparentColor { get; set; } = 0xff000000;
    public bool D3DFormat { get; set; }
    public IReadOnlyList<string> FileNames { get { lock (_gate) return _fileList.ToArray(); } }

    /// <summary>Mirrors Initialize: index slots follow all names currently registered.</summary>
    public void Initialize()
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            if (Initialized) return;
            BitCount = 8;
            EnsureEntryCount(_fileList.Count);
            Initialized = true;
        }
    }

    /// <summary>
    /// Delphi's indexed Names property appends an unknown case-insensitive name and returns
    /// its index. Slots grow safely if names are added after Initialize.
    /// </summary>
    public int GetIndexByName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        lock (_gate)
        {
            ThrowIfDisposed();
            for (var i = 0; i < _fileList.Count; i++)
                if (string.Equals(_fileList[i], name, StringComparison.OrdinalIgnoreCase)) return i;
            _fileList.Add(name);
            EnsureEntryCount(_fileList.Count);
            return _fileList.Count - 1;
        }
    }

    public object? GetSurfaceByName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        lock (_gate)
        {
            ThrowIfDisposed();
            // The Delphi indexed Names property is inert before Initialize. In particular,
            // it must not register a name that cannot yet have a corresponding image slot.
            if (!Initialized) return null;

            int index = GetIndexByName(name);
            if (!Valid(index)) return null;
            var entry = _entries[index];

            // GetSurfaceByName has a distinct source path from GetCachedImage: it directly
            // calls LoadDxImage and never starts an automatic update for a missing file.
            // LoadDxImage also declines tiny images (width * height <= 4).
            if (entry.Surface is null)
            {
                var pixels = LoadPixels(index);
                if (pixels is not null && pixels.Width * pixels.Height > 4)
                {
                    entryDimensions(index, pixels);
                    entry.Surface = _renderer.CreateTexture(pixels, GameImageVariant.Normal,
                        TransparentColor, D3DFormat);
                }
            }

            // Delphi updates the normal-image timestamp on both cache hits and misses,
            // including a failed/missing load.
            entry.LastNormal = _tickCount();
            return entry.Surface;
        }
    }

    public object? GetCachedImage(int index, out int px, out int py) => GetCached(index, GameImageVariant.Normal, out px, out py);
    public object? GetCachedGrayImage(int index, out int px, out int py) => GetCached(index, GameImageVariant.Gray, out px, out py);
    public object? GetCachedBrightImage(int index, out int px, out int py) => GetCached(index, GameImageVariant.Bright, out px, out py);

    public bool GetCachedImageSize(int index, out int width, out int height, out int px, out int py)
    {
        lock (_gate)
        {
            width = height = px = py = 0;
            if (!Initialized || !Valid(index)) return false;
            var entry = _entries[index];

            FreeOldMemorys();
            // Preserve the current Delphi implementation exactly: TDXImage.nWidth and
            // nHeight are never assigned by UIB.LoadDxImage, so this condition remains
            // true for UIB entries. Each call appends the index and reloads the DIB; the
            // API returns true with the record's default zero metadata. This routine is
            // marked unvalidated/unused in the Pascal source, but callers can observe it.
            if (entry.Width * entry.Height == 0)
            {
                _normalOrder.Add(index);
                var pixels = LoadPixels(index);
                if (pixels is not null && (long)pixels.Width * pixels.Height > 4)
                {
                    entry.LastNormal = _tickCount();
                    entry.Surface = _renderer.CreateTexture(pixels, GameImageVariant.Normal,
                        TransparentColor, D3DFormat);
                }

                if (entry.Surface is null) MaybeRequestUpdate(index, _fileList[index]);
            }
            else
            {
                entry.LastNormal = _tickCount();
            }

            width = entry.Width;
            height = entry.Height;
            px = entry.OriginX;
            py = entry.OriginY;
            return true;
        }
    }

    /// <summary>Stops automatic retries for a missing image until the library is finalized.</summary>
    public void StopUpdate(int index)
    {
        lock (_gate)
            if (Valid(index)) _entries[index].UpdateStopped = true;
    }

    /// <summary>
    /// Releases the current device-backed image cache while keeping the UIB library
    /// reusable, matching TUibImages.Finalize during graphics-device resets.
    /// </summary>
    public void ReleaseGraphicsResources()
    {
        lock (_gate)
        {
            Initialized = false;
            _normalOrder.Clear();
            _grayOrder.Clear();
            _brightOrder.Clear();
            foreach (var entry in _entries)
            {
                Dispose(entry.Surface);
                Dispose(entry.Gray);
                Dispose(entry.Bright);
                entry.Surface = entry.Gray = entry.Bright = null;
                entry.Width = entry.Height = 0;
                entry.OriginX = entry.OriginY = 0;
                entry.UpdateStarted = false;
                entry.UpdateStopped = false;
            }
            _entries.Clear();
        }
    }

    private object? GetCached(int index, GameImageVariant variant, out int px, out int py)
    {
        lock (_gate)
        {
            px = py = 0;
            ThrowIfDisposed();
            if (!Initialized || !Valid(index)) return null;
            FreeOldMemorys();
            var entry = _entries[index];
            px = entry.OriginX;
            py = entry.OriginY;
            var cached = GetVariant(entry, variant);
            if (cached is not null)
            {
                SetTimestamp(entry, variant, _tickCount());
                Touch(index, variant);
                return cached;
            }

            var pixels = LoadPixels(index);
            if (pixels is null)
            {
                MaybeRequestUpdate(index, _fileList[index]);
                return null;
            }
            pixels.Validate();
            entryDimensions(index, pixels);
            px = pixels.OriginX;
            py = pixels.OriginY;
            cached = _renderer.CreateTexture(pixels, variant, TransparentColor, D3DFormat);
            SetVariant(entry, variant, cached);
            SetTimestamp(entry, variant, _tickCount());
            Touch(index, variant);
            return cached;
        }
    }

    private GameImagePixels? LoadPixels(int index)
    {
        try
        {
            var pixels = _decoder.Load(_fileList[index]);
            if (pixels is null) return null;
            pixels.Validate();
            return pixels;
        }
        catch (Exception ex)
        {
            _debug?.Invoke("[Exception] UIB.LoadImage;" + ex.Message);
            return null;
        }
    }

    private void MaybeRequestUpdate(int index, string fileName)
    {
        var entry = _entries[index];
        if (_updates is null || !_updates.AutoUpdate || !_updates.DeviceInitialized || entry.UpdateStopped || entry.UpdateStarted || fileName.Length == 0)
            return;
        try
        {
            if (_updates.Add(fileName, index, stream => StreamSaveToFile(stream, index, fileName)))
                entry.UpdateStarted = true;
        }
        catch (Exception ex)
        {
            _debug?.Invoke("[Exception] UIB.Update;" + ex.Message);
        }
    }

    /// <summary>Callback equivalent of StreamSaveToFile; null marks the file as unavailable.</summary>
    public void StreamSaveToFile(Stream? stream, int index, string fileName)
    {
        lock (_gate)
        {
            if (!Valid(index)) return;
            var entry = _entries[index];
            if (stream is null)
            {
                entry.UpdateStarted = false;
                entry.UpdateStopped = true;
                return;
            }
            try
            {
                var directory = Path.GetDirectoryName(fileName);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                using var output = new FileStream(fileName, FileMode.Create, FileAccess.Write, FileShare.Read);
                if (stream.CanSeek) stream.Position = 0;
                stream.CopyTo(output);
            }
            catch (Exception ex) { _debug?.Invoke("[Exception] UIB.StreamSaveToFile;" + ex.Message); }
            finally
            {
                entry.UpdateStarted = false;
                stream.Dispose();
            }
        }
    }

    private void FreeOldMemorys()
    {
        var now = _tickCount();
        if (unchecked(now - _lastMemorySweep) < 10_000) return;
        _lastMemorySweep = now;
        Evict(_normalOrder, GameImageVariant.Normal, now);
        Evict(_grayOrder, GameImageVariant.Gray, now);
        Evict(_brightOrder, GameImageVariant.Bright, now);
    }

    private void Evict(List<int> order, GameImageVariant variant, uint now)
    {
        for (var i = 0; i < order.Count;)
        {
            var index = order[i];
            if (!Valid(index)) { order.RemoveAt(i); continue; }
            var entry = _entries[index];
            var last = GetTimestamp(entry, variant);
            if (GetVariant(entry, variant) is null || unchecked(now - last) > 3_000)
            {
                Dispose(GetVariant(entry, variant));
                SetVariant(entry, variant, null);
                order.RemoveAt(i);
                continue;
            }
            i++;
        }
    }

    private void Touch(int index, GameImageVariant variant)
    {
        var order = GetOrder(variant);
        order.Remove(index);
        order.Add(index);
    }

    private object? GetVariant(Entry entry, GameImageVariant variant) => variant switch
    {
        GameImageVariant.Normal => entry.Surface,
        GameImageVariant.Gray => entry.Gray,
        _ => entry.Bright
    };

    private static void SetVariant(Entry entry, GameImageVariant variant, object? value)
    {
        if (variant == GameImageVariant.Normal) entry.Surface = value;
        else if (variant == GameImageVariant.Gray) entry.Gray = value;
        else entry.Bright = value;
    }

    private static uint GetTimestamp(Entry entry, GameImageVariant variant) => variant switch
    {
        GameImageVariant.Normal => entry.LastNormal,
        GameImageVariant.Gray => entry.LastGray,
        _ => entry.LastBright
    };

    private static void SetTimestamp(Entry entry, GameImageVariant variant, uint value)
    {
        if (variant == GameImageVariant.Normal) entry.LastNormal = value;
        else if (variant == GameImageVariant.Gray) entry.LastGray = value;
        else entry.LastBright = value;
    }

    private List<int> GetOrder(GameImageVariant variant) => variant switch
    {
        GameImageVariant.Normal => _normalOrder,
        GameImageVariant.Gray => _grayOrder,
        _ => _brightOrder
    };

    private void EnsureEntryCount(int count)
    {
        while (_entries.Count < count) _entries.Add(new Entry());
    }

    private bool Valid(int index) => index >= 0 && index < _entries.Count;

    private void entryDimensions(int index, GameImagePixels pixels)
    {
        var entry = _entries[index];
        entry.Width = pixels.Width;
        entry.Height = pixels.Height;
        entry.OriginX = pixels.OriginX;
        entry.OriginY = pixels.OriginY;
    }
    private void Dispose(object? resource) { if (resource is not null) _renderer.DisposeResource(resource); }
    private void ThrowIfDisposed() { ObjectDisposedException.ThrowIf(_disposed, this); }

    public void Dispose()
    {
        if (_disposed) return;
        ReleaseGraphicsResources();
        _disposed = true;
    }
}
