using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Managed port of Common/HashList.pas. It preserves the source's distinct
/// insertion-order list and bucket chains, including duplicate-key behavior:
/// bucket lookup/removal/modify sees the newest duplicate, Add appends to the
/// ordered list, and Insert prepends. The source does not lock individual
/// operations; callers use the explicit Lock/TryLock API around compound work.
/// </summary>
public sealed class THashItem
{
    internal THashItem(TLinkItem link, IntPtr item)
    {
        Link = link;
        Item = item;
    }

    public TLinkItem Link { get; }
    public THashItem? Prev { get; internal set; }
    public THashItem? Next { get; internal set; }
    public IntPtr Item { get; internal set; }
    public string Key => Link.Key;
}

/// <summary>Bucket-chain node corresponding to Delphi TLinkItem.</summary>
public sealed class TLinkItem
{
    internal TLinkItem(string key) => Key = key;
    public TLinkItem? Next { get; internal set; }
    public THashItem Item { get; internal set; } = null!;
    public string Key { get; }
}

/// <summary>
/// CRC-based hash list used by the legacy engine. Pointer payloads remain
/// IntPtr values because their ownership belongs to the Delphi/game host.
/// </summary>
public class THashList : IDisposable
{
    private static readonly byte[] Crc8Table = BuildCrc8Table();
    private static readonly ushort[] Crc16Table = BuildCrc16Table();
    private static readonly uint[] Crc32Table = BuildCrc32Table();

    private readonly TLinkItem?[] _buckets;
    private readonly object _criticalSection = new();
    private readonly Func<string, uint> _selectedHash;
    private readonly int _size;
    private THashItem? _first;
    private THashItem? _last;
    private int _count;
    private bool _disposed;

    public THashList(uint size = 256)
    {
        if (size > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(size), "The bucket array exceeds the managed array limit.");

        _size = (int)size;
        _buckets = new TLinkItem?[_size];
        _selectedHash = _size <= 256 ? HashOf8 : _size <= 65536 ? HashOf16 : HashOf32;
    }

    public THashItem? First => _first;
    public THashItem? Last => _last;
    public int Count => _count;
    public int Size => _size;

    public bool TryLock() => Monitor.TryEnter(_criticalSection);
    public void Lock() => Monitor.Enter(_criticalSection);
    public void UnLock() => Monitor.Exit(_criticalSection);
    public void Unlock() => UnLock();

    /// <summary>Add at the tail of iteration order and head of the bucket chain.</summary>
    public void Add(string key, IntPtr item) => AddCore(key, item, insertAtHead: false);

    /// <summary>Insert at the head of iteration order and head of the bucket chain.</summary>
    public void Insert(string key, IntPtr item) => AddCore(key, item, insertAtHead: true);

    public IntPtr Find(string key)
    {
        TLinkItem? link = FindLink(key);
        return link?.Item.Item ?? IntPtr.Zero;
    }

    public THashItem? GetKey(string key) => FindLink(key)?.Item;

    public THashItem? this[string key] => GetKey(key);

    /// <summary>
    /// Preserves the Delphi implementation's 32-bit pointer-to-decimal-string
    /// lookup, which returns the hash bucket index rather than list position.
    /// </summary>
    public int IndexOf(IntPtr item)
    {
        string key = unchecked((int)item.ToInt64()).ToString(CultureInfo.InvariantCulture);
        return ExistsPos(key);
    }

    public virtual bool Exists(string key) => FindLink(key) is not null;

    /// <summary>Returns the bucket index on hit (the source does not return list position).</summary>
    public virtual int ExistsPos(string key)
    {
        uint bucket = GetBucketIndex(key);
        return FindLinkInBucket(key, bucket) is null ? -1 : checked((int)bucket);
    }

    /// <summary>Changes the newest matching duplicate only.</summary>
    public bool Modify(string key, IntPtr item)
    {
        TLinkItem? link = FindLink(key);
        if (link is null) return false;
        link.Item.Item = item;
        return true;
    }

    /// <summary>Removes the newest matching duplicate from both list and bucket chain.</summary>
    public void Remove(string key)
    {
        uint bucketIndex = GetBucketIndex(key);
        TLinkItem? current = _buckets[bucketIndex];
        TLinkItem? previous = null;
        while (current is not null && !string.Equals(current.Key, key, StringComparison.Ordinal))
        {
            previous = current;
            current = current.Next;
        }

        if (current is null) return;
        if (previous is null) _buckets[bucketIndex] = current.Next;
        else previous.Next = current.Next;
        RemoveItem(current.Item);
        _count--;
    }

    /// <summary>
    /// Source-compatible overload: it removes by the supplied node's key, not
    /// by node identity. With duplicate keys that can remove another node.
    /// </summary>
    public void Remove(THashItem? hashItem)
    {
        if (hashItem is not null) Remove(hashItem.Link.Key);
    }

    public THashItem? Prev(THashItem? item) => item?.Prev;
    public THashItem? Next(THashItem? item) => item?.Next;

    public void Clear()
    {
        while (_first is not null)
            Remove(_first);
        _count = 0;
        _first = null;
        _last = null;
        Array.Clear(_buckets);
    }

    /// <summary>Exposes the selected legacy hash before bucket reduction.</summary>
    public uint GetHash(string key) => _selectedHash(key);

    private void AddCore(string key, IntPtr item, bool insertAtHead)
    {
        ArgumentNullException.ThrowIfNull(key);
        ThrowIfDisposed();
        uint hash = GetBucketIndex(key);
        var link = new TLinkItem(key) { Next = _buckets[hash] };
        var node = new THashItem(link, item);
        link.Item = node;
        _buckets[hash] = link;

        if (_first is null)
        {
            _first = _last = node;
        }
        else if (insertAtHead)
        {
            node.Next = _first;
            _first.Prev = node;
            _first = node;
        }
        else
        {
            node.Prev = _last;
            _last!.Next = node;
            _last = node;
        }

        _count++;
    }

    private TLinkItem? FindLink(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        ThrowIfDisposed();
        return FindLinkInBucket(key, GetBucketIndex(key));
    }

    private TLinkItem? FindLinkInBucket(string key, uint bucketIndex)
    {
        TLinkItem? link = _buckets[bucketIndex];
        while (link is not null && !string.Equals(link.Key, key, StringComparison.Ordinal))
            link = link.Next;
        return link;
    }

    private uint GetBucketIndex(string key)
    {
        if (_size == 0) throw new DivideByZeroException("THashList was created with zero buckets.");
        uint hash = _selectedHash(key);
        if (_size > 65536)
            hash &= unchecked((uint)(_size - 1)); // HashOf32 already applies this source mask.
        return hash % (uint)_size;
    }

    private uint HashOf8(string key)
    {
        byte crc = 0;
        foreach (char ch in key)
            crc = Crc8Table[crc ^ unchecked((byte)ch)];
        return crc;
    }

    private uint HashOf16(string key)
    {
        // Delphi UnicodeString's Length is UTF-16 code units, but HashOf16 passes
        // that count as bytes over the UTF-16LE string storage.
        int byteCount = key.Length;
        uint crc = 0xFFFF;
        int step = byteCount < 32 ? 1 : byteCount / 32 + 1;
        int limit = byteCount < 32 ? byteCount : Math.Max(0, byteCount - 1);
        for (int index = 0; index < limit; index += step)
            crc = Crc16Byte(crc, GetUtf16Byte(key, index));
        for (int i = 0; i < 2; i++)
            crc = Crc16Byte(crc, 0);
        return crc & 0xFFFF;
    }

    private uint HashOf32(string key)
    {
        int byteCount = checked(key.Length * 2);
        uint crc = 0xFFFFFFFF;
        int step = byteCount < 32 ? 1 : byteCount / 32 + 1;
        int limit = byteCount < 32 ? byteCount : Math.Max(0, byteCount - 1);
        for (int index = 0; index < limit; index += step)
            crc = Crc32Byte(crc, GetUtf16Byte(key, index));
        return crc & unchecked((uint)(_size - 1));
    }

    private static byte GetUtf16Byte(string key, int byteIndex)
    {
        char ch = key[byteIndex >> 1];
        return (byte)(((byteIndex & 1) == 0) ? ch : ch >> 8);
    }

    private static uint Crc16Byte(uint crc, byte value) =>
        ((uint)Crc16Table[(crc >> 8) & 0xFF] ^ (crc << 8) ^ value) & 0xFFFF;

    private static uint Crc32Byte(uint crc, byte value) =>
        Crc32Table[(crc >> 24) & 0xFF] ^ (crc << 8) ^ value;

    private void RemoveItem(THashItem bucket)
    {
        THashItem? next = bucket.Next;
        THashItem? prev = bucket.Prev;
        if (next is not null) next.Prev = prev;
        else
        {
            _last = prev;
            if (_last is not null) _last.Next = null;
        }

        if (prev is not null) prev.Next = next;
        else
        {
            _first = next;
            if (_first is not null) _first.Prev = null;
        }
    }

    private static byte[] BuildCrc8Table()
    {
        var table = new byte[256];
        for (int value = 0; value < table.Length; value++)
        {
            int crc = value;
            for (int bit = 0; bit < 8; bit++) crc = (crc & 0x80) != 0 ? ((crc << 1) ^ 0x07) : crc << 1;
            table[value] = (byte)crc;
        }
        return table;
    }

    private static ushort[] BuildCrc16Table()
    {
        var table = new ushort[256];
        for (int value = 0; value < table.Length; value++)
        {
            int crc = value << 8;
            for (int bit = 0; bit < 8; bit++) crc = (crc & 0x8000) != 0 ? ((crc << 1) ^ 0x1021) : crc << 1;
            table[value] = (ushort)crc;
        }
        return table;
    }

    private static uint[] BuildCrc32Table()
    {
        var table = new uint[256];
        for (uint value = 0; value < table.Length; value++)
        {
            uint crc = value << 24;
            for (int bit = 0; bit < 8; bit++) crc = (crc & 0x80000000) != 0 ? (crc << 1) ^ 0x04C11DB7 : crc << 1;
            table[value] = crc;
        }
        return table;
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(THashList));
    }

    public void Dispose()
    {
        if (_disposed) return;
        Clear();
        _disposed = true;
        GC.SuppressFinalize(this);
    }
}
