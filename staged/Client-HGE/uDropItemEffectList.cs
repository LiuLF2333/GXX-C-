using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Packed Client-HGE/Grobal2 effect record. Delphi's Win32 Boolean is one byte;
/// all fields are byte-packed, for a total of 16 bytes.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 16)]
public struct DropItemEffect
{
    public ushort ItemEffectIndex;
    public short FileIndex;
    public ushort StartIndex;
    public ushort Time;
    public byte ImageCount;
    [MarshalAs(UnmanagedType.I1)] public bool DrawCenter;
    [MarshalAs(UnmanagedType.I1)] public bool NoBlend;
    [MarshalAs(UnmanagedType.I1)] public bool BelowItem;
    public short OffsetX;
    public short OffsetY;
}

/// <summary>
/// Managed port of TDropItemEffectList. List entries are stable mutable objects, matching
/// Delphi's separately allocated PDropItemEffect values: replacing a duplicate index updates
/// the object in place, so existing consumers that hold the returned reference observe it.
/// </summary>
public sealed class DropItemEffectList : IDisposable
{
    private readonly List<Entry> _items = new();
    private bool _isSorted;
    private bool _disposed;

    public int Count => _items.Count;

    /// <summary>Returns null for an out-of-range index, as Delphi GetItems does.</summary>
    public Entry? this[int index] => (uint)index < (uint)_items.Count ? _items[index] : null;

    /// <summary>Add or replace by ItemEffectIndex. Duplicate updates keep their current list position.</summary>
    public Entry Add(DropItemEffect effect)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        int index = IndexOf(effect.ItemEffectIndex);
        if (index < 0)
        {
            var entry = new Entry(effect);
            _items.Add(entry);
            _isSorted = false;
            return entry;
        }

        Entry existing = _items[index];
        existing.Replace(effect);
        return existing;
    }

    public int IndexOf(int itemEffectIndex)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_items.Count == 0) return -1;

        if (_isSorted)
        {
            int low = 0, high = _items.Count - 1;
            while (low <= high)
            {
                int middle = (low + high) >> 1;
                int comparison = _items[middle].Value.ItemEffectIndex - itemEffectIndex;
                if (comparison < 0)
                    low = middle + 1;
                else
                {
                    high = middle - 1;
                    if (comparison == 0) return middle;
                }
            }
            return -1;
        }

        for (int i = 0; i < _items.Count; i++)
            if (_items[i].Value.ItemEffectIndex == itemEffectIndex) return i;
        return -1;
    }

    public Entry? Get(int itemEffectIndex)
    {
        int index = IndexOf(itemEffectIndex);
        return index < 0 ? null : _items[index];
    }

    /// <summary>
    /// Sort uses the source's in-place quicksort and comparison (unsigned Word index
    /// subtraction promoted to signed Integer). An empty sort leaves the sorted flag as-is.
    /// </summary>
    public void Sort()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_items.Count > 0)
        {
            QuickSort(0, _items.Count - 1);
            _isSorted = true;
        }
    }

    public void Clear()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _items.Clear();
        _isSorted = false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _items.Clear();
        _isSorted = false;
        _disposed = true;
    }

    private void QuickSort(int left, int right)
    {
        int l = left, r = right;
        do
        {
            int i = l, j = r;
            int pivot = (l + r) >> 1;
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

            if (l < j) QuickSort(l, j);
            l = i;
        } while (l < right);
    }

    private int Compare(int index1, int index2) =>
        _items[index1].Value.ItemEffectIndex - _items[index2].Value.ItemEffectIndex;

    public sealed class Entry
    {
        private DropItemEffect _value;

        internal Entry(DropItemEffect value) => _value = value;

        /// <summary>
        /// Exposes the stored packed record by reference, like Delphi's PDropItemEffect.
        /// Callers may update individual fields and the list observes those changes.
        /// </summary>
        public ref DropItemEffect Value => ref _value;

        internal void Replace(DropItemEffect value) => _value = value;
    }
}

/// <summary>ABI validation helpers for the packed record used in server/client messages.</summary>
public static class DropItemEffectLayout
{
    public static void Validate()
    {
        if (Marshal.SizeOf<DropItemEffect>() != 16 ||
            Marshal.OffsetOf<DropItemEffect>(nameof(DropItemEffect.FileIndex)).ToInt32() != 2 ||
            Marshal.OffsetOf<DropItemEffect>(nameof(DropItemEffect.DrawCenter)).ToInt32() != 9 ||
            Marshal.OffsetOf<DropItemEffect>(nameof(DropItemEffect.OffsetX)).ToInt32() != 12)
            throw new TypeLoadException("DropItemEffect layout must match the 16-byte Delphi packed record.");
    }
}
