using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>A non-owning pointer payload keyed by an exact string.</summary>
public sealed class THashObjItem
{
    internal THashObjItem(string key, IntPtr item, THashObjItem? next)
    {
        Key = key;
        Item = item;
        Next = next;
    }

    public string Key { get; }
    public IntPtr Item { get; internal set; }
    public THashObjItem? Next { get; internal set; }
}

/// <summary>
/// Managed port of Common/HashObjList.pas. This is a bucket array of linked
/// chains, not an insertion-order list: IndexOf returns the bucket number,
/// Objects[index] addresses the head node of that bucket, Delete removes that
/// head, and Add prepends (so duplicate-key lookup/removal selects the newest
/// duplicate). Stored IntPtr values are opaque and never owned or freed.
///
/// Delphi HashOf passes Length(Name) bytes from the native string pointer into
/// its CRC routine. Modern Delphi stores string as UTF-16, so the default path
/// hashes the first Length(Name) raw UTF-16LE bytes, including unpaired surrogates.
/// Supply an ANSI encoding when matching an older AnsiString Delphi build.
/// </summary>
public class THashObjectList : IDisposable
{
    private const int TableSize = 256;
    private static readonly ushort[] Crc16Table = BuildCrc16Table();
    private readonly THashObjItem?[] _buckets;
    private readonly bool _useRawUtf16Storage;
    private bool _disposed;

    public THashObjectList(int size = 256, Encoding? delphiStringEncoding = null)
    {
        if (size < 0)
            throw new ArgumentOutOfRangeException(nameof(size));
        _buckets = new THashObjItem?[size];
        _useRawUtf16Storage = delphiStringEncoding is null;
        DelphiStringEncoding = delphiStringEncoding ?? Encoding.Unicode;
    }

    /// <summary>Encoding used to materialize native Delphi string storage for HashOf.</summary>
    public Encoding DelphiStringEncoding { get; }

    /// <summary>Legacy property name; this reports bucket capacity, not item count.</summary>
    public int MaxCount => _buckets.Length;

    /// <summary>Number of records across all bucket chains.</summary>
    public int Count { get; private set; }

    /// <summary>
    /// Returns the head payload for a bucket, not the Nth inserted item. An
    /// empty bucket yields IntPtr.Zero; setting an empty bucket is a no-op.
    /// </summary>
    public IntPtr this[int index]
    {
        get
        {
            ThrowIfDisposed();
            THashObjItem? head = _buckets[index];
            return head?.Item ?? IntPtr.Zero;
        }
        set
        {
            ThrowIfDisposed();
            if (_buckets[index] is { } head)
                head.Item = value;
        }
    }

    public virtual uint HashOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        byte[] storage;
        if (_useRawUtf16Storage)
        {
            storage = new byte[name.Length];
            for (int index = 0; index < storage.Length; index++)
            {
                char codeUnit = name[index / 2];
                storage[index] = (byte)(index % 2 == 0 ? codeUnit : codeUnit >> 8);
            }
        }
        else
        {
            storage = DelphiStringEncoding.GetBytes(name);
        }
        // Delphi passes Length(string) as a byte count even where each code
        // unit occupies two bytes. This odd truncation is part of the hash.
        return Crc16(storage, 0);
    }

    /// <summary>Returns the hash bucket index (the original method is named IndexOf).</summary>
    public int IndexOf(string name)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(name);
        return (int)(HashOf(name) % (uint)_buckets.Length);
    }

    /// <summary>Frees only chain nodes; the list never owns the pointer payloads.</summary>
    public void Clear()
    {
        ThrowIfDisposed();
        Array.Clear(_buckets);
        Count = 0;
    }

    /// <summary>Remove the first exact match in the chain, i.e. newest duplicate.</summary>
    public void Remove(string name)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(name);
        int bucketIndex = IndexOf(name);
        THashObjItem? current = _buckets[bucketIndex];
        THashObjItem? previous = null;
        while (current is not null && !string.Equals(current.Key, name, StringComparison.Ordinal))
        {
            previous = current;
            current = current.Next;
        }

        if (current is null)
            return;
        if (previous is null)
            _buckets[bucketIndex] = current.Next;
        else
            previous.Next = current.Next;
        current.Next = null;
        Count--;
    }

    /// <summary>Remove one bucket's head node, preserving the remainder of its chain.</summary>
    public void Delete(int index)
    {
        ThrowIfDisposed();
        THashObjItem? head = _buckets[index];
        if (head is null)
            return;
        _buckets[index] = head.Next;
        head.Next = null;
        Count--;
    }

    /// <summary>
    /// The source routine's mutation was commented out and its Boolean result
    /// was never assigned. This deterministic port reports false and leaves
    /// the list unchanged, rather than pretending the requested update worked.
    /// </summary>
    public bool Modify(string name, string value)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);
        _ = Find(name);
        return false;
    }

    /// <summary>Add a node at the bucket head; duplicate keys are accepted.</summary>
    public bool Add(string name, IntPtr item)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(name);
        if (_buckets.Length == 0)
            throw new DivideByZeroException("THashObjectList was created with zero buckets.");

        int bucketIndex = IndexOf(name);
        _buckets[bucketIndex] = new THashObjItem(name, item, _buckets[bucketIndex]);
        Count++;
        // The Delphi source never assigns Result; return true for successful insertion.
        return true;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        Array.Clear(_buckets);
        Count = 0;
        _disposed = true;
    }

    /// <summary>Integer helper retained from the unit; hashes decimal text then reduces modulo 2000.</summary>
    public static int HashIndex(int value, Encoding? delphiStringEncoding = null)
    {
        string text = value.ToString(CultureInfo.InvariantCulture);
        Encoding encoding = delphiStringEncoding ?? Encoding.Unicode;
        byte[] storage = encoding.GetBytes(text);
        return Crc16(storage.AsSpan(0, Math.Min(text.Length, storage.Length)), 0) % 2000;
    }

    protected THashObjItem? Find(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (_buckets.Length == 0)
            throw new DivideByZeroException("THashObjectList was created with zero buckets.");
        THashObjItem? current = _buckets[HashOf(name) % (uint)_buckets.Length];
        while (current is not null && !string.Equals(current.Key, name, StringComparison.Ordinal))
            current = current.Next;
        return current;
    }

    private static ushort Crc16(ReadOnlySpan<byte> data, ushort oldCrc)
    {
        uint crc = 0xFFFF;
        int step = data.Length < 32 ? 1 : data.Length / 32 + 1;
        int limit = data.Length < 32 ? data.Length : Math.Max(0, data.Length - 1);
        for (int i = 0; i < limit; i += step)
            crc = Crc16Byte(crc, data[i]);

        for (int i = 0; i < 2; i++)
        {
            crc = Crc16Byte(crc, (byte)(oldCrc >> 8));
            oldCrc = unchecked((ushort)(oldCrc << 8));
        }
        return (ushort)crc;
    }

    private static uint Crc16Byte(uint crc, byte value)
        => Crc16Table[(crc >> 8) & 0xFF] ^ ((crc << 8) & 0xFFFF) ^ value;

    private static ushort[] BuildCrc16Table()
    {
        var table = new ushort[TableSize];
        for (uint i = 0; i < TableSize; i++)
        {
            uint crc = i << 8;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc & 0x8000) != 0 ? ((crc << 1) ^ 0x1021) : (crc << 1);
            table[i] = (ushort)crc;
        }
        return table;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
