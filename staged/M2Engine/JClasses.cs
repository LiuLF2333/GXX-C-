using System.Collections;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>List error raised by the Delphi JClasses CList compatibility implementation.</summary>
public sealed class EListError : Exception
{
    public EListError(string message) : base(message) { }
}

public enum TListNotification { lnAdded, lnExtracted, lnDeleted }
public enum TListAssignOp { laCopy, laAnd, laOr, laXor, laSrcUnique, laDestUnique }

/// <summary>
/// Managed port of JClasses.CList. Values are opaque pointer-sized tokens; the list
/// never owns or frees the referenced objects. Notification and collection-operation
/// quirks follow the Delphi source, including the ListB overload behavior.
/// </summary>
public class CList : IDisposable, IEnumerable<nint>
{
    public delegate int TListSortCompare(nint item1, nint item2);

    private List<nint> _items;
    private bool _disposed;

    public CList() => _items = new List<nint>();

    public int Capacity
    {
        get => _items.Capacity;
        set
        {
            if (value < Count || value > MaxListSize)
                Error($"List capacity out of bounds ({value})", value);
            if (_items.Capacity != value) _items.Capacity = value;
        }
    }

    public int Count
    {
        get => _items.Count;
        set => SetCount(value);
    }

    public nint this[int index]
    {
        get
        {
            CheckIndex(index);
            return _items[index];
        }
        set
        {
            CheckIndex(index);
            nint old = _items[index];
            if (old == value) return;
            _items[index] = value;
            if (old != 0) Notify(old, TListNotification.lnDeleted);
            if (value != 0) Notify(value, TListNotification.lnAdded);
        }
    }

    // Delphi's MaxInt div 16. Keeping the bound prevents impossible list sizes from
    // being accepted before the underlying managed allocation is attempted.
    public const int MaxListSize = int.MaxValue / 16;

    public int Add(nint item)
    {
        int result = Count;
        if (result == Capacity) Grow();
        _items.Add(item);
        if (item != 0) Notify(item, TListNotification.lnAdded);
        return result;
    }

    public virtual void Clear()
    {
        SetCount(0);
        Capacity = 0;
    }

    public void Delete(int index)
    {
        CheckIndex(index);
        nint item = _items[index];
        _items.RemoveAt(index);
        if (item != 0) Notify(item, TListNotification.lnDeleted);
    }

    public void Exchange(int index1, int index2)
    {
        CheckIndex(index1);
        CheckIndex(index2);
        (_items[index1], _items[index2]) = (_items[index2], _items[index1]);
    }

    public CList Expand()
    {
        if (Count == Capacity) Grow();
        return this;
    }

    public nint Extract(nint item)
    {
        int index = IndexOf(item);
        if (index < 0) return 0;
        _items[index] = 0;
        _items.RemoveAt(index);
        Notify(item, TListNotification.lnExtracted);
        return item;
    }

    public nint First() => this[0];
    public nint Last() => this[Count - 1];

    public int IndexOf(nint item) => _items.IndexOf(item);

    public void Insert(int index, nint item)
    {
        if (index < 0 || index > Count) Error($"List index out of bounds ({index})", index);
        if (Count == Capacity) Grow();
        _items.Insert(index, item);
        if (item != 0) Notify(item, TListNotification.lnAdded);
    }

    public void Move(int currentIndex, int newIndex)
    {
        if (currentIndex == newIndex) return;
        if (newIndex < 0 || newIndex >= Count) Error($"List index out of bounds ({newIndex})", newIndex);
        nint item = this[currentIndex];
        _items[currentIndex] = 0;
        Delete(currentIndex); // source suppresses lnDeleted by clearing the slot first
        Insert(newIndex, 0);
        _items[newIndex] = item;
    }

    public int Remove(nint item)
    {
        int index = IndexOf(item);
        if (index >= 0) Delete(index);
        return index;
    }

    public void Pack()
    {
        for (int i = Count - 1; i >= 0; --i)
            if (_items[i] == 0) Delete(i);
    }

    public void Sort(TListSortCompare compare)
    {
        // Delphi never dereferences the comparator when Count is zero because
        // QuickSort is entered only for a non-empty allocated list.
        if (Count == 0) return;
        ArgumentNullException.ThrowIfNull(compare);
        QuickSort(0, Count - 1, compare);
    }

    public void Assign(CList listA, TListAssignOp operation = TListAssignOp.laCopy, CList? listB = null)
    {
        ArgumentNullException.ThrowIfNull(listA);
        CList source;
        if (listB is not null)
        {
            source = listB;
            Assign(listA);
        }
        else source = listA;

        switch (operation)
        {
            case TListAssignOp.laCopy:
                Clear();
                Capacity = source.Capacity;
                for (int i = 0; i < source.Count; i++) Add(source[i]);
                break;
            case TListAssignOp.laAnd:
                for (int i = Count - 1; i >= 0; i--)
                    if (source.IndexOf(this[i]) < 0) Delete(i);
                break;
            case TListAssignOp.laOr:
                for (int i = 0; i < source.Count; i++)
                    if (IndexOf(source[i]) < 0) Add(source[i]);
                break;
            case TListAssignOp.laXor:
            {
                using var temp = new CList { Capacity = source.Count };
                for (int i = 0; i < source.Count; i++)
                    if (IndexOf(source[i]) < 0) temp.Add(source[i]);
                for (int i = Count - 1; i >= 0; i--)
                    if (source.IndexOf(this[i]) >= 0) Delete(i);
                if (Capacity < Count + temp.Count) Capacity = Count + temp.Count;
                for (int i = 0; i < temp.Count; i++) Add(temp[i]);
                break;
            }
            case TListAssignOp.laSrcUnique:
                for (int i = Count - 1; i >= 0; i--)
                    if (source.IndexOf(this[i]) >= 0) Delete(i);
                break;
            case TListAssignOp.laDestUnique:
            {
                using var temp = new CList { Capacity = source.Count };
                for (int i = source.Count - 1; i >= 0; i--)
                    if (IndexOf(source[i]) < 0) temp.Add(source[i]);
                Assign(temp);
                break;
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(operation));
        }
    }

    protected virtual void Notify(nint item, TListNotification action) { }

    protected virtual void Grow()
    {
        int capacity = Capacity;
        int delta = capacity > 64 ? capacity / 4 : capacity > 8 ? 16 : 4;
        Capacity = checked(capacity + delta);
    }

    public virtual void Error(string message, int data) =>
        throw new EListError(string.Format(System.Globalization.CultureInfo.InvariantCulture, message, data));

    private void CheckIndex(int index)
    {
        if (index < 0 || index >= Count) Error($"List index out of bounds ({index})", index);
    }

    private void SetCount(int newCount)
    {
        if (newCount < 0 || newCount > MaxListSize) Error($"List count out of bounds ({newCount})", newCount);
        if (newCount > Capacity) Capacity = newCount;
        while (Count > newCount) Delete(Count - 1);
        while (Count < newCount) _items.Add(0);
    }

    private void QuickSort(int left, int right, TListSortCompare compare)
    {
        int l = left, r = right;
        do
        {
            int i = l, j = r;
            nint pivot = _items[(l + r) >> 1];
            do
            {
                while (compare(_items[i], pivot) < 0) i++;
                while (compare(_items[j], pivot) > 0) j--;
                if (i <= j)
                {
                    (_items[i], _items[j]) = (_items[j], _items[i]);
                    i++; j--;
                }
            } while (i <= j);
            if (l < j) QuickSort(l, j, compare);
            l = i;
        } while (l < r);
    }

    public IEnumerator<nint> GetEnumerator() => _items.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public void Dispose()
    {
        if (_disposed) return;
        Clear();
        _disposed = true;
        GC.SuppressFinalize(this);
    }
}
