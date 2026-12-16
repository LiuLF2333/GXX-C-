// C# port of GameOfGeeM2/M2Engine/ClientPickItemsCfg.pas.
// The original unit has no INI/file persistence or mutable config defaults:
// it stores the client-uploaded little-endian array of 16-bit pickup entries.
// Delphi Windows/TClientPickItems pointers and Move() are replaced by spans.

using System.Buffers.Binary;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Compact client-uploaded pickup configuration. Each word stores priority
/// in bit 15, pickup-enabled in bit 14, and an item index in bits 0..13.
/// Item index zero is retained for the coin special case described by source.
/// </summary>
public sealed class ClientPickItemsCfg
{
    public const ushort PriorityMask = 0x8000;
    public const ushort EnablePickupMask = 0x4000;
    public const ushort ItemIndexMask = 0x3FFF;
    public const int EntrySize = sizeof(ushort);

    private ushort[] _items = Array.Empty<ushort>();

    public int Count => _items.Length;

    public void Clear() => _items = Array.Empty<ushort>();

    /// <summary>
    /// Replaces entries from the same little-endian byte layout accepted by
    /// Delphi SetData. An odd byte count is ignored and leaves current data
    /// untouched, matching the Pascal early exit.
    /// </summary>
    public void SetData(ReadOnlySpan<byte> buffer)
    {
        if ((buffer.Length & 1) != 0)
            return;

        var entries = new ushort[buffer.Length / EntrySize];
        for (var i = 0; i < entries.Length; i++)
            entries[i] = BinaryPrimitives.ReadUInt16LittleEndian(buffer.Slice(i * EntrySize, EntrySize));

        if (entries.Length > 1)
            Sort(entries, 0, entries.Length - 1);
        _items = entries;
    }

    public void SetData(byte[]? buffer, int bufferLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bufferLength);
        if (buffer is null)
        {
            if (bufferLength != 0)
                throw new ArgumentNullException(nameof(buffer));
            SetData(ReadOnlySpan<byte>.Empty);
            return;
        }
        if (bufferLength > buffer.Length)
            throw new ArgumentOutOfRangeException(nameof(bufferLength));
        SetData(buffer.AsSpan(0, bufferLength));
    }

    /// <summary>Returns the sorted packed words in the original wire byte order.</summary>
    public byte[] GetData()
    {
        var result = new byte[checked(_items.Length * EntrySize)];
        for (var i = 0; i < _items.Length; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(i * EntrySize, EntrySize), _items[i]);
        return result;
    }

    public bool CheckPriorityPickup(int itemIndex)
    {
        var position = SearchItem(itemIndex);
        return position >= 0 && (_items[position] & PriorityMask) != 0;
    }

    public bool CheckEnablePickup(int itemIndex)
    {
        var position = SearchItem(itemIndex);
        return position >= 0 && (_items[position] & EnablePickupMask) != 0;
    }

    public bool CheckCanPickItem(int itemIndex)
    {
        var position = SearchItem(itemIndex);
        return position >= 0 && (_items[position] & (PriorityMask | EnablePickupMask)) != 0;
    }

    /// <summary>Sorted position for an item key, or -1 when it is not present.</summary>
    public int SearchItem(int itemIndex)
    {
        var low = 0;
        var high = _items.Length - 1;
        var result = -1;
        while (low <= high)
        {
            var middle = low + ((high - low) >> 1);
            var currentItem = _items[middle] & ItemIndexMask;
            // M2Engine's Delphi build uses unchecked Integer arithmetic. In
            // particular, an out-of-range negative lookup key must compare as a
            // wrapped value even when this C# slice is built with checked math.
            var comparison = unchecked(currentItem - itemIndex);
            if (comparison < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
                if (comparison == 0)
                {
                    low = middle;
                    result = middle;
                }
            }
        }
        return result;
    }

    /// <summary>
    /// Exposed for compatibility with Delphi's public quicksort routine.
    /// Sorts only by the 14-bit item key; flag bits do not affect ordering.
    /// </summary>
    public void Sort(int left, int right)
    {
        if (left < 0 || right >= _items.Length)
            throw new ArgumentOutOfRangeException(left < 0 ? nameof(left) : nameof(right));
        if (left < right)
            Sort(_items, left, right);
    }

    private static int CompareItem(ushort[] items, int index1, int index2) =>
        (items[index1] & ItemIndexMask) - (items[index2] & ItemIndexMask);

    // Direct port of the source's in-place quicksort, including pivot-index
    // correction when a swap moves the pivot entry.
    private static void Sort(ushort[] items, int left, int right)
    {
        var l = left;
        var r = right;
        while (true)
        {
            var i = l;
            var j = r;
            var pivot = (l + r) >> 1;
            do
            {
                while (CompareItem(items, i, pivot) < 0) i++;
                while (CompareItem(items, j, pivot) > 0) j--;
                if (i <= j)
                {
                    if (i != j)
                        (items[i], items[j]) = (items[j], items[i]);

                    if (pivot == i)
                        pivot = j;
                    else if (pivot == j)
                        pivot = i;
                    i++;
                    j--;
                }
            } while (i <= j);

            if (l < j)
                Sort(items, l, j);
            l = i;
            if (i >= r)
                break;
        }
    }
}
