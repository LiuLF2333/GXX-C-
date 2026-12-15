using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>Wire-compatible packed record used for bag-item fields.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 16)]
public struct TBagItemRecord
{
    public int MakeIndex;
    public byte StdMode;
    public byte Shape;
    public ushort Reserved;
    public int AC1;
    public int MAC1;
}

/// <summary>Mutable item view returned by the sorted bag index.</summary>
public interface IBagItem
{
    int MakeIndex { get; set; }
    byte StdMode { get; set; }
    byte Shape { get; set; }
    ushort Reserved { get; set; }
    int AC1 { get; set; }
    int MAC1 { get; set; }
}

/// <summary>Reference-backed item object. Repeated Add calls return the same object.</summary>
public sealed class TBagItem : IBagItem
{
    public int MakeIndex { get; set; }
    public byte StdMode { get; set; }
    public byte Shape { get; set; }
    public ushort Reserved { get; set; }
    public int AC1 { get; set; }
    public int MAC1 { get; set; }

    public TBagItemRecord ToRecord() => new()
    {
        MakeIndex = MakeIndex,
        StdMode = StdMode,
        Shape = Shape,
        Reserved = Reserved,
        AC1 = AC1,
        MAC1 = MAC1
    };

    public static TBagItem FromRecord(in TBagItemRecord record) => new()
    {
        MakeIndex = record.MakeIndex,
        StdMode = record.StdMode,
        Shape = record.Shape,
        Reserved = record.Reserved,
        AC1 = record.AC1,
        MAC1 = record.MAC1
    };
}

/// <summary>
/// Sorted unique index of bag items, ported from RunGate-NewIOCP2/BagItemList.pas.
/// Callers retain the Delphi locking convention: Lock/UnLock protect compound operations.
/// </summary>
public sealed class TBagItemList : IDisposable
{
    private readonly List<TBagItem> _items;
    private readonly object _locker = new();
    private bool _disposed;

    public TBagItemList(int capacity)
    {
        if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        _items = new List<TBagItem>(capacity);
    }

    /// <summary>List capacity; setting below Count follows List&lt;T&gt; and throws.</summary>
    public int Capacity
    {
        get => _items.Capacity;
        set => _items.Capacity = value;
    }

    /// <summary>Whether Search chooses the first equal index if duplicates exist.</summary>
    public bool Duplicates { get; set; }

    /// <summary>Exposed for safe enumeration by C# hosts; Delphi left Count commented out.</summary>
    public int Count => _items.Count;

    /// <summary>
    /// Returns the matching mutable item or inserts a zero-initialized item at the sorted
    /// insertion point. The Pascal Add method does not insert duplicates, even when the
    /// Duplicates flag is true.
    /// </summary>
    public IBagItem Add(int makeIndex)
    {
        ThrowIfDisposed();
        bool found = Search(makeIndex, out int index);
        if (found) return _items[index];
        var item = new TBagItem { MakeIndex = makeIndex };
        _items.Insert(index, item);
        return item;
    }

    public IBagItem? Find(int makeIndex)
    {
        ThrowIfDisposed();
        return Search(makeIndex, out int index) ? _items[index] : null;
    }

    public void Clear()
    {
        ThrowIfDisposed();
        _items.Clear();
    }

    /// <summary>Out-of-range indexes are ignored, matching the Delphi unit.</summary>
    public void Delete(int index)
    {
        ThrowIfDisposed();
        if ((uint)index < (uint)_items.Count) _items.RemoveAt(index);
    }

    public void Remove(int makeIndex)
    {
        ThrowIfDisposed();
        if (Search(makeIndex, out int index)) _items.RemoveAt(index);
    }

    /// <summary>Removes this exact reference if it belongs to the list; otherwise no-op.</summary>
    public void Remove(IBagItem? bagItem)
    {
        ThrowIfDisposed();
        if (bagItem is TBagItem item) _items.Remove(item);
    }

    /// <summary>Acquires the reentrant critical section, matching TIocpCriticalSection.</summary>
    public void Lock()
    {
        ThrowIfDisposed();
        Monitor.Enter(_locker);
    }

    /// <summary>Releases the critical section; a non-owning thread gets Monitor's error.</summary>
    public void UnLock()
    {
        ThrowIfDisposed();
        Monitor.Exit(_locker);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _items.Clear();
        _disposed = true;
    }

    private bool Search(int makeIndex, out int index)
    {
        int low = 0;
        int high = _items.Count - 1;
        bool found = false;

        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);
            int comparison = unchecked(_items[middle].MakeIndex - makeIndex);
            if (comparison < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
                if (comparison == 0)
                {
                    found = true;
                    if (!Duplicates) low = middle;
                }
            }
        }

        index = low;
        return found;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
