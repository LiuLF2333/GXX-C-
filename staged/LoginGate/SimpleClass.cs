// Managed port of LoginGate/SimpleClass.pas.
// Delphi's Pointer payloads are represented by managed object references. The
// source is 32-bit oriented; this port preserves bounded container behavior
// while leaving unmanaged pointer ownership to an explicit host adapter.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.LoginGate;

public static class SimpleClassConstants
{
    public const int DEFAULT_LIST_SIZE = 128;
    public const int MaxListSize = int.MaxValue / 16;
}

public class EQueue : Exception
{
    public EQueue(string message) : base(message) { }
}

/// <summary>Managed counterpart of the linked nodes used in the fixed queue ring.</summary>
public sealed class TQueueNode
{
    public object? Data { get; internal set; }
    public int Def { get; internal set; }
    public TQueueNode? NextNode { get; internal set; }
    public TQueueNode? PrevNode { get; internal set; }
}

/// <summary>
/// Fixed-capacity circular queue. Node handles returned by Peek/Last mirror the
/// source's actual implementation (it returns node pointers there, while Item
/// and Pop return payloads); callers that need a value should use Item/Pop.
/// </summary>
public sealed class TQueue : IDisposable
{
    private readonly TQueueNode _realHeader;
    private TQueueNode _header;
    private TQueueNode _tail;
    private int _inUseSize;
    private readonly int _maxSize;
    private bool _disposed;

    public int InUseSize => _inUseSize;
    public int MaxSize => _maxSize;
    public bool IsEmpty => _inUseSize == 0;
    public Action<object?, object?>? OnFreeEvent { get; set; }

    public TQueue(int maxSize)
    {
        if (maxSize < 0) throw new ArgumentOutOfRangeException(nameof(maxSize));
        _maxSize = maxSize;
        _realHeader = new TQueueNode();
        _header = _tail = _realHeader;
        TQueueNode previous = _realHeader;
        for (int i = 0; i < maxSize; i++)
        {
            var next = new TQueueNode { PrevNode = previous };
            previous.NextNode = next;
            previous = next;
        }
        previous.NextNode = _realHeader;
        _realHeader.PrevNode = previous;
        _header = _realHeader;
        _tail = _header.NextNode ?? _realHeader;
    }

    public object? this[int index]
    {
        get
        {
            if (index < 0 || index >= _inUseSize) return null;
            TQueueNode node = _tail;
            for (int i = 0; i < index; i++) node = node.NextNode ?? _realHeader;
            return node.Data;
        }
    }

    public bool Push(object? data)
    {
        ThrowIfDisposed();
        if (_inUseSize >= _maxSize) return false;
        TQueueNode next = _header.NextNode ?? _realHeader;
        next.Data = data;
        _header = next;
        _inUseSize++;
        return true;
    }

    // The Delphi implementation returns FHeader (a node pointer), not FHeader.Data.
    public TQueueNode Peek() => _header;

    public object? Pop()
    {
        ThrowIfDisposed();
        if (_inUseSize == 0) return null;
        object? value = _tail.Data;
        _tail = _tail.NextNode ?? _realHeader;
        _inUseSize--;
        return value;
    }

    // The Delphi implementation returns FTail (a node pointer), not its payload.
    public TQueueNode Last() => _tail;

    public void Dispose()
    {
        if (_disposed) return;
        if (OnFreeEvent is { } onFree)
        {
            while (_inUseSize > 0) onFree(this, Pop());
        }
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(TQueue));
    }
}

public class EStack : Exception
{
    public EStack(string message) : base(message) { }
}

public sealed class TStackNode
{
    public object? Data { get; internal set; }
}

/// <summary>Fixed-capacity stack with source-compatible indexed/bottom access.</summary>
public sealed class TStack : IDisposable
{
    private readonly TStackNode[] _nodes;
    private readonly int _maxSize;
    private int _inUseSize;
    public int InUseSize => _inUseSize;
    public int MaxSize => _maxSize;
    public bool IsEmpty => _inUseSize == 0;

    public TStack(int maxSize)
    {
        if (maxSize < 0) throw new ArgumentOutOfRangeException(nameof(maxSize));
        _maxSize = maxSize;
        _nodes = new TStackNode[maxSize + 1];
        for (int i = 0; i < _nodes.Length; i++) _nodes[i] = new TStackNode();
    }

    public object? this[int index] => index >= 0 && index < _inUseSize ? _nodes[index].Data : null;
    public bool Push(object? data)
    {
        if (_inUseSize >= MaxSize) return false;
        _nodes[++_inUseSize].Data = data;
        return true;
    }
    public object? Peek() => _inUseSize == 0 ? null : _nodes[_inUseSize].Data;
    public object? Pop()
    {
        if (_inUseSize == 0) return null;
        object? value = _nodes[_inUseSize].Data;
        _nodes[_inUseSize--].Data = null;
        return value;
    }
    public object? Last() => _inUseSize == 0 ? null : _nodes[1].Data;
    public void Dispose() { Array.Clear(_nodes); _inUseSize = 0; }
}

/// <summary>Managed iterator node corresponding to Delphi's pointer-valued Iterator.</summary>
public sealed class TListIterator
{
    internal TListIterator(object? value, int def = 0) { Value = value; Def = def; }
    public object? Value { get; set; }
    public TListIterator? Next { get; internal set; }
    public TListIterator? Prior { get; internal set; }
    public int Def { get; set; }
}

public class EList : Exception
{
    public EList(string message) : base(message) { }
}

/// <summary>
/// Bounded linked list backed by a managed node pool. Insert(Position, value)
/// preserves the source's non-standard rule: insertion before FBegin routes to
/// push_back, insertion at FEnd fails, and other positions insert after Position.
/// </summary>
public class TList : IDisposable
{
    private readonly int _maxSize;
    protected TListIterator? FEnd;
    protected TListIterator? FBegin;
    private readonly HashSet<TListIterator> _active = new();

    public int max_size => _maxSize;
    public int size => _active.Count;
    public bool empty => size == 0;
    public TListIterator? Ibegin => FBegin;
    public TListIterator? Iend => FEnd;
    public TListIterator? Irbegin => FEnd;
    public TListIterator? Irend => FBegin;

    public TList(int defaultSize = SimpleClassConstants.DEFAULT_LIST_SIZE)
    {
        if (defaultSize < 0) throw new ArgumentOutOfRangeException(nameof(defaultSize));
        _maxSize = defaultSize;
    }

    public TListIterator? push_front(object? value)
    {
        if (!CanAllocate()) return null;
        var node = new TListIterator(value);
        if (FBegin != null)
        {
            node.Next = FBegin;
            FBegin.Prior = node;
        }
        else
        {
            FEnd = new TListIterator(null);
            FEnd.Prior = node;
            node.Next = FEnd;
        }
        FBegin = node;
        _active.Add(node);
        return node;
    }

    public TListIterator? push_back(object? value)
    {
        if (!CanAllocate()) return null;
        var node = new TListIterator(value);
        if (FEnd != null)
        {
            node.Prior = FEnd.Prior;
            if (FEnd.Prior != null) FEnd.Prior.Next = node;
        }
        else
        {
            FEnd = new TListIterator(null);
            FBegin = node;
        }
        node.Next = FEnd;
        if (FEnd != null) FEnd.Prior = node;
        _active.Add(node);
        return node;
    }

    public TListIterator? find(object? value)
    {
        for (TListIterator? node = FBegin; node != null && node != FEnd; node = node.Next)
            if (ReferenceEquals(node.Value, value)) return node;
        return null;
    }

    public TListIterator? insert(TListIterator? position, object? value)
    {
        if (ReferenceEquals(position, FBegin)) return push_back(value);
        if (position == null || ReferenceEquals(position, FEnd) || !_active.Contains(position) || !CanAllocate()) return null;
        var node = new TListIterator(value) { Prior = position, Next = position.Next };
        if (position.Next != null) position.Next.Prior = node;
        position.Next = node;
        _active.Add(node);
        return node;
    }

    public bool insert(TListIterator? position, TListIterator? first, TListIterator? last)
    {
        bool result = false;
        TListIterator? current = first;
        try
        {
            while (current != last && current != null)
            {
                TListIterator? inserted = insert(position, current.Value);
                if (inserted == null) return false;
                position = inserted;
                current = current.Next;
            }
            result = true;
        }
        catch { return false; }
        return result;
    }

    public bool erase(TListIterator? position)
    {
        if (position == null || !_active.Remove(position)) return false;
        if (ReferenceEquals(position, FEnd)) return false;
        if (position.Prior != null) position.Prior.Next = position.Next;
        else FBegin = position.Next;
        if (position.Next != null) position.Next.Prior = position.Prior;
        // Delphi keeps the erased iterator's links intact. Callers can safely
        // advance with current = current.Next after erasing the current node.
        return true;
    }

    public void Clear()
    {
        _active.Clear();
        FBegin = FEnd = null;
    }

    public void assignN(TListIterator? first, TListIterator? last)
    {
        Clear();
        for (TListIterator? node = first; node != null && node != last; node = node.Next)
            if (push_back(node.Value) == null) break;
    }

    public void assign(TList? list)
    {
        Clear();
        if (list == null) return;
        for (TListIterator? node = list.FBegin; node != null && node != list.FEnd; node = node.Next)
            if (push_back(node.Value) == null) break;
    }

    private bool CanAllocate() => _active.Count < _maxSize;
    public void Dispose() => Clear();
}

public enum TListAssignOp { laCopy, laAnd, laOr, laXor, laSrcUnique, laDestUnique }

public class EVectorError : Exception
{
    public EVectorError(string message) : base(message) { }
}

/// <summary>Pointer-vector port. Capacity and count errors match the source limits.</summary>
public sealed class TVector : IDisposable
{
    private readonly List<object?> _items = new();
    private int _capacity;
    public int Count { get => _items.Count; set => SetCount(value); }
    public int Capacity { get => _capacity; set => SetCapacity(value); }
    public IReadOnlyList<object?> List => _items;
    public object? this[int index] { get => Get(index); set => Put(index, value); }

    public TVector(int defaultSize = SimpleClassConstants.DEFAULT_LIST_SIZE) => SetCapacity(defaultSize);
    public int push_back(object? value)
    {
        int result = Count;
        if (result == _capacity) Grow();
        _items.Add(value);
        return result;
    }
    public void Clear() { _items.Clear(); _capacity = 0; }
    public void erase(int index)
    {
        if (index < 0 || index >= Count) Error($"Vector index out of bounds ({index})", index);
        _items.RemoveAt(index);
    }
    public void Exchange(int index1, int index2)
    {
        CheckIndex(index1); CheckIndex(index2);
        (_items[index1], _items[index2]) = (_items[index2], _items[index1]);
    }
    public TVector Expand() { if (Count == _capacity) Grow(); return this; }
    public object? Extract(object? item)
    {
        int index = IndexOf(item);
        if (index < 0) return null;
        _items[index] = null;
        erase(index);
        return item;
    }
    public object? Ibegin() => Get(0);
    public object? Iend() => Get(Count - 1);
    // Delphi's TVector stores Pointer and compares pointer identity, not object
    // value equality. Use reference identity for managed pointer payloads.
    public int IndexOf(object? item) => _items.FindIndex(value => ReferenceEquals(value, item));
    public void insert(int index, object? item)
    {
        if (index < 0 || index > Count) Error($"Vector index out of bounds ({index})", index);
        if (Count == _capacity) Grow();
        _items.Insert(index, item);
    }
    public void Move(int curIndex, int newIndex)
    {
        if (curIndex == newIndex) return;
        if (newIndex < 0 || newIndex >= Count) Error($"Vector index out of bounds ({newIndex})", newIndex);
        object? item = Get(curIndex);
        _items[curIndex] = null;
        erase(curIndex);
        insert(newIndex, null);
        _items[newIndex] = item;
    }
    public int Remove(object? item)
    {
        int result = IndexOf(item);
        if (result >= 0) erase(result);
        return result;
    }
    public void Pack()
    {
        for (int i = Count - 1; i >= 0; i--) if (_items[i] == null) erase(i);
    }
    public void Sort(Comparison<object?> compare)
    {
        if (_items.Count > 0) _items.Sort(compare);
    }
    public void assign(TVector listA, TListAssignOp op = TListAssignOp.laCopy, TVector? listB = null)
    {
        TVector source = listB ?? listA;
        if (listB != null) assign(listA);
        switch (op)
        {
            case TListAssignOp.laCopy:
                Clear(); SetCapacity(source.Capacity); foreach (object? value in source._items) push_back(value); break;
            case TListAssignOp.laAnd:
                for (int i = Count - 1; i >= 0; i--) if (source.IndexOf(_items[i]) < 0) erase(i); break;
            case TListAssignOp.laOr:
                foreach (object? value in source._items) if (IndexOf(value) < 0) push_back(value); break;
            case TListAssignOp.laXor:
            {
                var uniqueSource = source._items.Where(item => IndexOf(item) < 0).ToList();
                for (int i = Count - 1; i >= 0; i--) if (source.IndexOf(_items[i]) >= 0) erase(i);
                foreach (object? item in uniqueSource) push_back(item);
                break;
            }
            case TListAssignOp.laSrcUnique:
                for (int i = Count - 1; i >= 0; i--) if (source.IndexOf(_items[i]) >= 0) erase(i); break;
            case TListAssignOp.laDestUnique:
                var destUnique = source._items.Where(item => IndexOf(item) < 0).Reverse().ToArray();
                Clear(); foreach (object? item in destUnique) push_back(item); break;
        }
    }
    public void Dispose() => Clear();

    private object? Get(int index) { CheckIndex(index); return _items[index]; }
    private void Put(int index, object? item) { CheckIndex(index); _items[index] = item; }
    private void CheckIndex(int index) { if (index < 0 || index >= Count) Error($"Vector index out of bounds ({index})", index); }
    private void Grow()
    {
        int delta = _capacity > 64 ? _capacity / 4 : _capacity > 8 ? 16 : 4;
        SetCapacity(checked(_capacity + delta));
    }
    private void SetCapacity(int capacity)
    {
        if (capacity < Count || capacity > SimpleClassConstants.MaxListSize)
            Error($"Vector capacity out of bounds ({capacity})", capacity);
        _capacity = capacity;
    }
    private void SetCount(int count)
    {
        if (count < 0 || count > SimpleClassConstants.MaxListSize)
            Error($"Vector count out of bounds ({count})", count);
        if (count > _capacity) SetCapacity(count);
        if (count < Count) _items.RemoveRange(count, Count - count);
        else while (Count < count) _items.Add(null);
    }
    private static void Error(string message, int data) => throw new EVectorError(message);
}

public class EStrToInt : Exception
{
    public EStrToInt(string message) : base(message) { }
}

public static class SimpleNumberConversions
{
    private static readonly int[] LookupIntArray = [1, 10, 100, 1000, 10000, 100000, 1000000, 10000000, 100000000, 1000000000];

    /// <summary>
    /// Preserves source parsing quirks, including its strict byte comparison that
    /// rejects ASCII '9' (the Pascal code tests byte &lt; 57), max ten characters,
    /// and unchecked Int32 arithmetic.
    /// </summary>
    public static int StrToIntEx(ReadOnlySpan<byte> bytes)
    {
        int length = bytes.Length;
        if (length > 10) throw new EStrToInt(string.Format(CultureInfo.CurrentCulture, "{0}长度超过限制:{1}", length, 10));
        int offset = 0;
        bool negative = false;
        if (length > 0 && bytes[0] == (byte)'-') { negative = true; offset++; length--; }
        int result = 0;
        for (int i = length; i >= 1; i--)
        {
            int current = offset + (length - i);
            byte value = bytes[current];
            if (value >= (byte)'0' && value < (byte)'9')
                // Delphi's static array is indexed 1..10; C# arrays start at zero.
                result = unchecked(result + (value - (byte)'0') * LookupIntArray[i - 1]);
            else
                throw new EStrToInt("出现非整数字符:" + (char)value);
        }
        return negative ? unchecked(-result) : result;
    }

    public static int StrToIntEx(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return StrToIntEx(Encoding.ASCII.GetBytes(value));
    }
    public static int StrToIntEx(string value, int length)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (length < 0 || length > value.Length) throw new ArgumentOutOfRangeException(nameof(length));
        return StrToIntEx(Encoding.ASCII.GetBytes(value.AsSpan(0, length).ToString()));
    }

    // These exported Delphi helpers are active no-op bodies in this unit.
    public static IntPtr IntToStrEx(int value, IntPtr buffer) => IntPtr.Zero;
    public static int IntToStrLEx(int value, IntPtr buffer) => 0;
}
