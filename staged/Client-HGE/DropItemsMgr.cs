using System.Text;
using GameOfGeeM2.CSharp.ClientHge;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>Small subset of the host's TShowItem needed to decide whether its name is drawn.</summary>
public sealed record DropItemDisplayInfo(bool ShowName, object? HostItem = null);

/// <summary>Host services used by the drop manager; rendering and item databases remain outside this unit.</summary>
public interface IDropItemsRuntime
{
    uint TickCount { get; }
    bool PluginEnabled { get; }
    DropItemEffectList.Entry? GetEffect(int effectIndex);
    DropItemDisplayInfo? FindShowItem(string databaseName);
}

/// <summary>Coordinate encoding hooks for the optional ENCRYPOINT build.</summary>
public interface IDropCoordinateCodec
{
    ushort Encode(ushort coordinate);
    ushort Decode(ushort coordinate);
}

public sealed class IdentityDropCoordinateCodec : IDropCoordinateCodec
{
    public static readonly IdentityDropCoordinateCodec Instance = new();
    private IdentityDropCoordinateCodec() { }
    public ushort Encode(ushort coordinate) => coordinate;
    public ushort Decode(ushort coordinate) => coordinate;
}

/// <summary>Managed equivalent of the mutable Delphi TDropItem record.</summary>
public sealed class DropItem
{
    public int ID { get; internal set; }
    public ushort X { get; internal set; }
    public ushort Y { get; internal set; }
    public bool Visible { get; set; }
    public bool ShowName { get; set; }
    public bool ShowFlash { get; set; }
    public byte FlashStep { get; set; }
    public ushort Looks { get; set; }
    public ushort OverlapCount { get; set; }
    public bool IsValueItem { get; set; }
    public uint ItemColor { get; set; }
    public string Name { get; set; } = string.Empty;
    public string DBName { get; internal set; } = string.Empty;
    public uint FlashTime { get; set; }
    public uint FlashStepTime { get; set; }
    public object? ItemTexture { get; set; }
    public int TextureWidth { get; set; }
    public int TextureHeight { get; set; }
    public uint ShowNameTime { get; set; }
    public DropItemDisplayInfo? ShowItem { get; set; }
    public DropItemNameImageInfo NameImageInfo { get; } = new();
    public uint GhostTick { get; set; }
    public uint GJExcludeTick { get; set; }
    public DropItemEffect ItemEffect { get; set; }
    public int ItemEffectFrame { get; set; }
    public uint ItemEffectTick { get; set; }
    public int ValueItemEffectFrame { get; set; }
    public uint ValueItemEffectTick { get; set; }

    internal void Reset(int id, ushort x, ushort y, string databaseName, Encoding? shortStringEncoding)
    {
        ID = id;
        X = x;
        Y = y;
        Visible = true;
        ShowName = false;
        ShowFlash = false;
        FlashStep = 0;
        Looks = 0;
        OverlapCount = 0;
        IsValueItem = false;
        ItemColor = 0;
        Name = string.Empty;
        DBName = DelphiShortString(databaseName, shortStringEncoding);
        FlashTime = 0;
        FlashStepTime = 0;
        ItemTexture = null;
        TextureWidth = 0;
        TextureHeight = 0;
        ShowNameTime = 0;
        ShowItem = null;
        NameImageInfo.Clear();
        GhostTick = 0;
        GJExcludeTick = 0;
        ItemEffect = default;
        ItemEffectFrame = 0;
        ItemEffectTick = 0;
        ValueItemEffectFrame = 0;
        ValueItemEffectTick = 0;
    }

    private static string DelphiShortString(string value, Encoding? encoding)
    {
        value ??= string.Empty;
        Encoding actual = encoding ?? Encoding.Latin1;
        byte[] bytes = actual.GetBytes(value);
        if (bytes.Length <= 60) return value;
        return actual.GetString(bytes.AsSpan(0, 60));
    }
}

public sealed class DropItemNameImageInfo
{
    public int[]? ImageIndices { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    internal void Clear() { ImageIndices = null; Width = 0; Height = 0; }
}

/// <summary>Items at one tile, including the source's transient three-entry draw list.</summary>
public sealed class PointDropItemList
{
    private readonly List<DropItem> _items = new();
    private readonly List<DropItem> _drawItems = new(3);
    private readonly TDropItemsMgr _owner;

    internal PointDropItemList(TDropItemsMgr owner, ushort x, ushort y)
    {
        _owner = owner;
        X = x;
        Y = y;
    }

    public ushort X { get; }
    public ushort Y { get; }
    public int Count => _items.Count;
    public int DrawCount => _drawItems.Count;
    public DropItem? this[int index] => (uint)index < (uint)_items.Count ? _items[index] : null;
    public DropItem this[int index, bool drawItem] => drawItem ? _drawItems[index] : _items[index];
    public IReadOnlyList<DropItem> AllItems => _items;
    public IReadOnlyList<DropItem> DrawItems => _drawItems;

    public void Clear()
    {
        _items.Clear();
        _drawItems.Clear();
    }

    public void RefreshDrawList(bool resetShowItem = false)
    {
        _drawItems.Clear();
        foreach (DropItem item in _items)
        {
            if (_owner.Runtime.PluginEnabled && resetShowItem)
                item.ShowItem = _owner.Runtime.FindShowItem(item.DBName);

            if (item.ShowItem is { ShowName: true } && item.Visible)
            {
                if (_drawItems.Count < 3)
                    _drawItems.Add(item);
                else
                    item.NameImageInfo.Clear();
            }
            else
                item.NameImageInfo.Clear();
        }

        if (_drawItems.Count >= 3) return;
        foreach (DropItem item in _items)
        {
            if (!_drawItems.Contains(item) && item.Visible)
                _drawItems.Add(item);
            if (_drawItems.Count >= 3) break;
        }
    }

    internal bool RemoveById(int id)
    {
        int index = _items.FindIndex(item => item.ID == id);
        if (index < 0) return false;
        _items.RemoveAt(index);
        // The Delphi DelDropItem removes the record only from FList. The draw list
        // remains a transient snapshot until RefreshDrawList clears/rebuilds it; the
        // item is already Visible=false, so consumers can skip it while preserving
        // the source's observable DrawCount and pointer lifetime in this interval.
        return true;
    }
}

/// <summary>
/// Managed port of the ID and point indexes, record reuse pool, and explicit critical-section API
/// from Client-HGE/DropItemsMgr.pas. As in Delphi, callers synchronize compound operations with
/// Lock/UnLock; individual methods do not acquire the lock implicitly.
/// </summary>
public class TDropItemsMgr : IDisposable
{
    private const int InitialPoolSize = 512;
    private readonly List<DropItem> _itemsById = new(256);
    private readonly List<DropItem> _unusedItems = new(512);
    private readonly List<PointDropItemList> _points = new(256);
    private readonly object _criticalSection = new();
    private bool _disposed;

    public TDropItemsMgr(IDropItemsRuntime runtime, IDropCoordinateCodec? coordinateCodec = null, Encoding? shortStringEncoding = null)
    {
        Runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        CoordinateCodec = coordinateCodec ?? IdentityDropCoordinateCodec.Instance;
        ShortStringEncoding = shortStringEncoding ?? CreateDefaultShortStringEncoding();
        for (int i = 0; i < InitialPoolSize; i++) _unusedItems.Add(new DropItem());
    }

    internal IDropItemsRuntime Runtime { get; }
    internal IDropCoordinateCodec CoordinateCodec { get; }
    private Encoding? ShortStringEncoding { get; }
    public int Count => _points.Count;
    public int ActiveItemCount => _itemsById.Count;
    public int AvailableItemCount => _unusedItems.Count;
    public PointDropItemList? this[int index] => (uint)index < (uint)_points.Count ? _points[index] : null;

    public void Lock() { ThrowIfDisposed(); Monitor.Enter(_criticalSection); }
    public void UnLock() => Monitor.Exit(_criticalSection);

    public void Clear()
    {
        ThrowIfDisposed();
        foreach (DropItem item in _itemsById)
        {
            if (_unusedItems.Count >= InitialPoolSize) continue;
            _unusedItems.Add(item);
        }
        _itemsById.Clear();
        foreach (PointDropItemList point in _points) point.Clear();
        _points.Clear();
    }

    public void RefreshDrawList(bool resetShowItem = false)
    {
        ThrowIfDisposed();
        foreach (PointDropItemList point in _points) point.RefreshDrawList(resetShowItem);
    }

    public DropItem? GetItemByID(int id)
    {
        ThrowIfDisposed();
        return IDSearch(id, out int index) ? _itemsById[index] : null;
    }

    public PointDropItemList? GetItemListByPoint(ushort x, ushort y)
    {
        ThrowIfDisposed();
        return PointSearch(x, y, out int index) ? _points[index] : null;
    }

    public int GetItemListIndexByY(ushort y)
    {
        ThrowIfDisposed();
        PointSearch(ushort.MaxValue, y, out int index);
        return index;
    }

    public DropItem AddDropItem(int id, ushort x, ushort y, string databaseName, int effectIndex, out bool isNew)
    {
        ThrowIfDisposed();
        if (IDSearch(id, out int idIndex))
        {
            DropItem existing = _itemsById[idIndex];
            existing.DBName = ShortString(databaseName);
            isNew = false;
            return existing;
        }

        isNew = true;
        DropItem item;
        if (_unusedItems.Count > 0)
        {
            item = _unusedItems[0];
            _unusedItems.RemoveAt(0);
        }
        else item = new DropItem();

        item.Reset(id, CoordinateCodec.Encode(x), CoordinateCodec.Encode(y), databaseName, ShortStringEncoding);
        if (Runtime.PluginEnabled) item.ShowItem = Runtime.FindShowItem(item.DBName);
        _itemsById.Insert(idIndex, item);

        PointDropItemList point;
        if (PointSearch(x, y, out int pointIndex))
            point = _points[pointIndex];
        else
        {
            point = new PointDropItemList(this, CoordinateCodec.Encode(x), CoordinateCodec.Encode(y));
            _points.Insert(pointIndex, point);
        }

        DropItemEffectList.Entry? effectEntry = effectIndex > 0 ? Runtime.GetEffect(effectIndex) : null;
        if (effectEntry is not null)
        {
            item.ItemEffect = effectEntry.Value;
            item.ItemEffectFrame = effectEntry.Value.StartIndex;
            item.ItemEffectTick = Runtime.TickCount;
            item.FlashTime = Runtime.TickCount;
            item.ShowFlash = false;
            item.FlashStepTime = Runtime.TickCount;
            item.FlashStep = 0;
        }
        else
        {
            var emptyEffect = item.ItemEffect;
            emptyEffect.FileIndex = -1;
            item.ItemEffect = emptyEffect;
        }

        if (effectEntry is not null && point.Count > 0)
            InsertAtFront(point, item);
        else
            AddToPoint(point, item);
        return item;
    }

    public DropItem? DelDropItem(int id, out ushort x, out ushort y)
    {
        ThrowIfDisposed();
        x = 0;
        y = 0;
        if (!IDSearch(id, out int index)) return null;

        DropItem item = _itemsById[index];
        _itemsById.RemoveAt(index);
        item.Visible = false;
        x = CoordinateCodec.Decode(item.X);
        y = CoordinateCodec.Decode(item.Y);

        if (PointSearch(x, y, out int pointIndex))
        {
            PointDropItemList point = _points[pointIndex];
            point.RemoveById(item.ID);
            if (point.Count == 0) _points.RemoveAt(pointIndex);
        }

        _unusedItems.Add(item);
        return item;
    }

    public void Dispose()
    {
        if (_disposed) return;
        Clear();
        _unusedItems.Clear();
        _disposed = true;
    }

    private string ShortString(string value)
    {
        value ??= string.Empty;
        Encoding encoding = ShortStringEncoding ?? Encoding.Latin1;
        byte[] bytes = encoding.GetBytes(value);
        return bytes.Length <= 60 ? value : encoding.GetString(bytes.AsSpan(0, 60));
    }

    private static Encoding CreateDefaultShortStringEncoding()
    {
        // This Delphi client targets Simplified Chinese Windows; callers hosting it under another
        // ANSI code page can pass that encoding explicitly.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    /// <summary>Delphi's protected virtual ID ordering hook.</summary>
    protected virtual int IDCompare(int id1, int id2) => unchecked(id1 - id2);

    /// <summary>Delphi's protected virtual ID binary-search hook.</summary>
    protected virtual bool IDSearch(int id, out int index)
    {
        int low = 0, high = _itemsById.Count - 1;
        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);
            int comparison = IDCompare(_itemsById[middle].ID, id);
            if (comparison < 0) low = middle + 1;
            else
            {
                high = middle - 1;
                if (comparison == 0) { index = middle; return true; }
            }
        }
        index = low;
        return false;
    }

    /// <summary>Delphi's protected virtual point ordering hook.</summary>
    protected virtual int PointCompare(ushort x1, ushort y1, ushort x2, ushort y2)
    {
        uint key1 = (uint)x1 | ((uint)y1 << 16);
        uint key2 = (uint)x2 | ((uint)y2 << 16);
        return unchecked((int)key1 - (int)key2);
    }

    /// <summary>Delphi's protected virtual point binary-search hook.</summary>
    protected virtual bool PointSearch(ushort x, ushort y, out int index)
    {
        int low = 0, high = _points.Count - 1;
        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);
            PointDropItemList point = _points[middle];
            ushort storedX = CoordinateCodec.Decode(point.X);
            ushort storedY = CoordinateCodec.Decode(point.Y);
            int comparison = PointCompare(storedX, storedY, x, y);
            if (comparison < 0) low = middle + 1;
            else
            {
                high = middle - 1;
                if (comparison == 0) { index = middle; return true; }
            }
        }
        index = low;
        return false;
    }

    private static void AddToPoint(PointDropItemList point, DropItem item)
    {
        var list = (List<DropItem>)point.AllItems;
        list.Add(item);
    }

    private static void InsertAtFront(PointDropItemList point, DropItem item)
    {
        var list = (List<DropItem>)point.AllItems;
        list.Insert(0, item);
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
