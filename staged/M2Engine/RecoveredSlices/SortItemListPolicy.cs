namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Managed equivalent of an allocated Delphi TSortItem node.</summary>
public sealed class SortItem
{
    public SortItem(int itemIdx, string itemName)
    {
        ItemIdx = itemIdx;
        ItemName = itemName;
    }

    public int ItemIdx { get; set; }
    public string ItemName { get; set; }
}

/// <summary>
/// Allocation hooks corresponding to New/Dispose in TSortItemList. The
/// production adapter simply creates managed nodes; a native owner can supply
/// a different allocator without changing collection semantics.
/// </summary>
public interface ISortItemAllocator
{
    SortItem Allocate(int itemIdx, string itemName);
    void Release(SortItem item);
}

public sealed class ManagedSortItemAllocator : ISortItemAllocator
{
    public SortItem Allocate(int itemIdx, string itemName) => new(itemIdx, itemName);
    public void Release(SortItem item) { }
}

/// <summary>Explicit lock adapter for Delphi Initialize/Enter/LeaveCriticalSection.</summary>
public interface ISortItemLock
{
    void Enter();
    void Exit();
}

public sealed class MonitorSortItemLock : ISortItemLock
{
    private readonly object _gate = new();
    public void Enter() => Monitor.Enter(_gate);
    public void Exit() => Monitor.Exit(_gate);
}

/// <summary>
/// Exact policy of M2Share.pas TSortItemList.
///
/// Add appends without duplicate checking. FindItem is a binary search and
/// therefore intentionally assumes the list has already been sorted. Sort is
/// the source's in-place quicksort, including its pivot-index updates and
/// unchecked ItemIdx subtraction; this preserves the source tie ordering and
/// integer-overflow behavior instead of substituting a stable List.Sort.
/// Lock/Unlock are explicit operations, matching the Delphi class (methods do
/// not implicitly lock themselves).
/// </summary>
public sealed class SortItemListPolicy : IDisposable
{
    private readonly List<SortItem> _items = [];
    private readonly ISortItemAllocator _allocator;
    private readonly ISortItemLock _lock;
    private bool _disposed;

    public SortItemListPolicy(ISortItemAllocator? allocator = null, ISortItemLock? lockAdapter = null)
    {
        _allocator = allocator ?? new ManagedSortItemAllocator();
        _lock = lockAdapter ?? new MonitorSortItemLock();
    }

    public int Count => _items.Count;

    public SortItem this[int index] => _items[index];

    public void Add(int itemIdx, string itemName)
    {
        ThrowIfDisposed();
        _items.Add(_allocator.Allocate(itemIdx, itemName));
    }

    public void Clear()
    {
        ThrowIfDisposed();
        for (var i = 0; i < _items.Count; i++) _allocator.Release(_items[i]);
        _items.Clear();
    }

    public SortItem? FindItem(int itemIdx)
    {
        ThrowIfDisposed();
        var low = 0;
        var high = _items.Count - 1;
        while (low <= high)
        {
            var mid = (low + high) >> 1;
            var compare = unchecked(_items[mid].ItemIdx - itemIdx);
            if (compare < 0)
            {
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
                if (compare == 0) return _items[mid];
            }
        }
        return null;
    }

    public void Sort()
    {
        ThrowIfDisposed();
        if (_items.Count > 0) QuickSort(0, _items.Count - 1);
    }

    public void Lock()
    {
        ThrowIfDisposed();
        _lock.Enter();
    }

    public void Unlock()
    {
        ThrowIfDisposed();
        _lock.Exit();
    }

    public void Dispose()
    {
        if (_disposed) return;
        Clear();
        _disposed = true;
    }

    private void QuickSort(int left, int right)
    {
        int i;
        do
        {
            i = left;
            var j = right;
            var pivot = (left + right) >> 1;
            do
            {
                while (Compare(i, pivot) < 0) i++;
                while (Compare(j, pivot) > 0) j--;
                if (i <= j)
                {
                    (_items[i], _items[j]) = (_items[j], _items[i]);
                    if (pivot == i) pivot = j;
                    else if (pivot == j) pivot = i;
                    i++;
                    j--;
                }
            } while (i <= j);

            if (left < j) QuickSort(left, j);
            left = i;
        } while (i < right);
    }

    private int Compare(int first, int second) => unchecked(_items[first].ItemIdx - _items[second].ItemIdx);

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(SortItemListPolicy));
    }
}
