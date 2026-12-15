// Managed port of the active public API in SelGate/SimpleClass.pas.
// Delphi Pointer payloads are represented as IntPtr. Iterator/node addresses are
// managed objects rather than process pointers; expose node objects explicitly.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GameOfGeeM2.CSharp.SelGate;

public class EQueue : Exception { public EQueue(string message) : base(message) { } }
public class EStack : Exception { public EStack(string message) : base(message) { } }
public class EList : Exception { public EList(string message) : base(message) { } }
public class EVectorError : Exception { public EVectorError(string message) : base(message) { } }
public class EStrToInt : Exception { public EStrToInt(string message) : base(message) { } }

public sealed class TQueueNode
{
    public IntPtr Data { get; internal set; }
    public int Def { get; internal set; }
    public TQueueNode? NextNode { get; internal set; }
    public TQueueNode? PrevNode { get; internal set; }
}

/// <summary>Fixed-capacity circular FIFO; callback receives payloads during destruction.</summary>
public sealed class TQueue : IDisposable
{
    public const int DEFAULT_LIST_SIZE = 128;
    private readonly TQueueNode _realHeader;
    private TQueueNode _header;
    private TQueueNode _tail;
    private int _inUse;
    private bool _disposed;
    public int InUseSize => _inUse;
    public int MaxSize { get; }
    public bool IsEmpty => _inUse == 0;
    public Action<TQueue, IntPtr>? OnFreeEvent { get; set; }

    public TQueue(int maxSize)
    {
        if (maxSize < 0) throw new ArgumentOutOfRangeException(nameof(maxSize));
        MaxSize = maxSize;
        _realHeader = new TQueueNode();
        var previous = _realHeader;
        for (var i = 0; i < maxSize; i++)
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

    public IntPtr this[int index]
    {
        get
        {
            if (index < 0 || index >= _inUse) return IntPtr.Zero;
            var node = _tail;
            for (var i = 0; i < index; i++) node = node.NextNode!;
            return node.Data;
        }
    }

    // These source APIs return internal node pointers rather than node.Data.
    // The managed equivalent is the node object; callers can read its Data field.
    public TQueueNode Peek() => _header;
    public TQueueNode Last() => _tail;

    public bool Push(IntPtr data)
    {
        if (_inUse >= MaxSize) return false;
        var next = _header.NextNode;
        if (next is null) return false;
        next.Data = data;
        _header = next;
        _inUse++;
        return true;
    }

    public IntPtr Pop()
    {
        if (_inUse == 0) return IntPtr.Zero;
        var data = _tail.Data;
        _tail = _tail.NextNode!;
        _inUse--;
        return data;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (OnFreeEvent is not null)
            while (_inUse > 0) OnFreeEvent(this, Pop());
    }
}

public sealed class TStackNode { public IntPtr Data { get; internal set; } }

/// <summary>Fixed-capacity LIFO equivalent to TStack.</summary>
public sealed class TStack
{
    private readonly TStackNode[] _nodes;
    private int _useIndex;
    private int _count;
    public int MaxSize { get; }
    public int InUseSize => _count;
    public bool IsEmpty => _count == 0;

    public TStack(int maxSize)
    {
        if (maxSize < 0) throw new ArgumentOutOfRangeException(nameof(maxSize));
        MaxSize = maxSize;
        _nodes = Enumerable.Range(0, maxSize + 1).Select(_ => new TStackNode()).ToArray();
        _useIndex = 0;
    }

    public IntPtr this[int index] => index >= 0 && index < _count ? _nodes[index].Data : IntPtr.Zero;
    public IntPtr Peek() => _count == 0 ? IntPtr.Zero : _nodes[_useIndex].Data;
    // Source reads FHeader.Data (the unused sentinel slot), not the current top.
    public IntPtr Last() => IntPtr.Zero;
    public IntPtr Pop()
    {
        if (_count == 0) return IntPtr.Zero;
        var result = _nodes[_useIndex--].Data;
        _count--;
        return result;
    }
    public bool Push(IntPtr data)
    {
        if (_count >= MaxSize) return false;
        _nodes[++_useIndex].Data = data;
        _count++;
        return true;
    }
}

public sealed class TListIterator
{
    public IntPtr Value { get; set; }
    public TListIterator? Next { get; internal set; }
    public TListIterator? Prior { get; internal set; }
    public int Def { get; set; }
}

/// <summary>
/// List with a sentinel end iterator. Insert(Position, value) intentionally inserts
/// after Position; inserting at Begin follows the Delphi implementation's push_back path.
/// </summary>
public sealed class TList
{
    private TListIterator? _begin;
    private TListIterator? _end;
    private readonly HashSet<TListIterator> _active = new();
    public const int DEFAULT_LIST_SIZE = 128;
    public uint max_size { get; }
    public uint size => _end is null ? 0 : (uint)Math.Max(0, Enumerate().Count() - 1);
    public bool empty => _begin is null || ReferenceEquals(_begin, _end);
    public TListIterator? Ibegin => _begin;
    public TListIterator? Iend => _end;
    public TListIterator? Irbegin => _end;
    public TListIterator? Irend => _begin;
    public TList(uint defaultSize = DEFAULT_LIST_SIZE) => max_size = defaultSize;

    private IEnumerable<TListIterator> Enumerate()
    {
        for (var node = _begin; node is not null; node = node.Next)
        {
            yield return node;
            if (ReferenceEquals(node, _end)) yield break;
        }
    }

    public TListIterator? push_back(IntPtr value)
    {
        if (size >= max_size) return null;
        var node = new TListIterator { Value = value };
        if (_end is not null)
        {
            node.Prior = _end.Prior;
            if (_end.Prior is not null) _end.Prior.Next = node;
            else _begin = node;
            _end.Prior = node;
            node.Next = _end;
        }
        else
        {
            _end = new TListIterator();
            node.Next = _end;
            _end.Prior = node;
            _begin = node;
        }
        _active.Add(node);
        return node;
    }

    public TListIterator? push_front(IntPtr value)
    {
        if (size >= max_size) return null;
        var node = new TListIterator { Value = value };
        if (_begin is not null)
        {
            node.Next = _begin;
            node.Prior = _begin.Prior;
            _begin.Prior = node;
        }
        else
        {
            _end = new TListIterator();
            node.Next = _end;
            _end.Prior = node;
        }
        _begin = node;
        _active.Add(node);
        return node;
    }

    public TListIterator? find(IntPtr value)
    {
        for (var node = _begin; node is not null && !ReferenceEquals(node, _end); node = node.Next)
            if (node.Value == value) return node;
        return null;
    }

    public TListIterator? insert(TListIterator? position, IntPtr value)
    {
        if (ReferenceEquals(position, _begin)) return push_back(value);
        if (position is null || ReferenceEquals(position, _end) || size >= max_size) return null;
        var node = new TListIterator { Value = value, Prior = position, Next = position.Next };
        if (position.Next is not null) position.Next.Prior = node;
        position.Next = node;
        _active.Add(node);
        return node;
    }

    public bool insert(TListIterator? position, TListIterator? first, TListIterator? last)
    {
        var source = first;
        try
        {
            while (source is not null && !ReferenceEquals(source, last))
            {
                position = insert(position, source.Value);
                if (position is null) return false;
                source = source.Next;
            }
            return true;
        }
        catch { return false; }
    }

    public bool erase(TListIterator? position)
    {
        // Delphi first frees Position through this list's fixed-memory allocator.
        // A foreign or already-freed iterator is rejected before relinking.
        if (position is null || ReferenceEquals(position, _end) || !_active.Remove(position)) return false;
        if (position.Prior is not null) position.Prior.Next = position.Next; else _begin = position.Next;
        if (position.Next is not null) position.Next.Prior = position.Prior;
        return true;
    }

    public void Clear() { _active.Clear(); _begin = null; _end = null; }
    public void assignN(TListIterator? first, TListIterator? last)
    {
        Clear();
        for (var node = first; node is not null && !ReferenceEquals(node, last); node = node.Next)
            push_back(node.Value);
    }
    public void assign(TList other) => assignN(other._begin, other._end);
}

public enum TListNotification { lnAdded, lnExtracted, lnerased }
public enum TListAssignOp { laCopy, laAnd, laOr, laXor, laSrcUnique, laDestUnique }

/// <summary>Resizable IntPtr vector mirroring TVector's capacity and list operators.</summary>
public sealed class TVector
{
    public const int DEFAULT_LIST_SIZE = 128;
    public const int MaxListSize = int.MaxValue / 16;
    private readonly List<IntPtr> _items = new();
    private int _capacity;
    public uint Count
    {
        get => (uint)_items.Count;
        set => SetCount(value);
    }
    public uint Capacity
    {
        get => (uint)_capacity;
        set => SetCapacity(value);
    }
    public IntPtr this[int index]
    {
        get { CheckIndex(index, _items.Count); return _items[index]; }
        set { CheckIndex(index, _items.Count); _items[index] = value; }
    }
    public TVector(uint defaultSize = DEFAULT_LIST_SIZE) => SetCapacity(defaultSize);
    public uint push_back(IntPtr value)
    {
        if (_items.Count == _capacity) Grow();
        _items.Add(value);
        return (uint)(_items.Count - 1);
    }
    public void Clear() { _items.Clear(); _capacity = 0; }
    public void erase(int index)
    {
        CheckIndex(index, _items.Count);
        _items.RemoveAt(index);
    }
    public void Exchange(int i, int j) { CheckIndex(i, _items.Count); CheckIndex(j, _items.Count); (_items[i], _items[j]) = (_items[j], _items[i]); }
    public TVector Expand() { if (_items.Count == _capacity) Grow(); return this; }
    public IntPtr Extract(IntPtr item) { var i = IndexOf(item); if (i < 0) return IntPtr.Zero; var value = _items[i]; _items[i] = IntPtr.Zero; erase(i); return value; }
    public IntPtr Ibegin() => _items[0];
    public IntPtr Iend() => _items[^1];
    public int IndexOf(IntPtr value) => _items.IndexOf(value);
    public void insert(int index, IntPtr item)
    {
        if (index < 0 || index > _items.Count) throw IndexError(index);
        if (_items.Count == _capacity) Grow();
        _items.Insert(index, item);
    }
    public void Move(int current, int target)
    {
        if (current == target) return;
        CheckIndex(target, _items.Count);
        var item = _items[current]; _items[current] = IntPtr.Zero; erase(current); insert(target, IntPtr.Zero); _items[target] = item;
    }
    public uint Remove(IntPtr item) { var i = IndexOf(item); if (i < 0) return uint.MaxValue; erase(i); return (uint)i; }
    public void Pack() { for (var i = _items.Count - 1; i >= 0; i--) if (_items[i] == IntPtr.Zero) erase(i); }
    public void Sort(Comparison<IntPtr> compare) => _items.Sort(compare);
    public void assign(TVector listA, TListAssignOp op = TListAssignOp.laCopy, TVector? listB = null)
    {
        var source = listB ?? listA;
        if (listB is not null) { Clear(); foreach (var value in listA._items) push_back(value); }
        switch (op)
        {
            case TListAssignOp.laCopy:
                Clear(); SetCapacity((uint)source._capacity); foreach (var value in source._items) push_back(value); break;
            case TListAssignOp.laAnd:
                for (var i = _items.Count - 1; i >= 0; i--) if (!source._items.Contains(_items[i])) erase(i); break;
            case TListAssignOp.laOr:
                foreach (var value in source._items) if (!_items.Contains(value)) push_back(value); break;
            case TListAssignOp.laXor:
                var unique = source._items.Where(x => !_items.Contains(x)).ToArray();
                for (var i = _items.Count - 1; i >= 0; i--) if (source._items.Contains(_items[i])) erase(i);
                foreach (var value in unique) push_back(value); break;
            case TListAssignOp.laSrcUnique:
                for (var i = _items.Count - 1; i >= 0; i--) if (source._items.Contains(_items[i])) erase(i); break;
            case TListAssignOp.laDestUnique:
                var destOnly = source._items.Where(x => !_items.Contains(x)).ToArray();
                Clear(); foreach (var value in destOnly) push_back(value); break;
        }
    }
    private void SetCount(uint value)
    {
        if (value > MaxListSize) throw new EVectorError($"Vector count out of bounds ({value})");
        if (value > _capacity) SetCapacity(value);
        while (_items.Count < value) _items.Add(IntPtr.Zero);
        if (_items.Count > value) _items.RemoveRange((int)value, _items.Count - (int)value);
    }
    private void SetCapacity(uint value)
    {
        if (value < _items.Count || value > MaxListSize) throw new EVectorError($"Vector capacity out of bounds ({value})");
        _capacity = (int)value;
        if (_items.Capacity < _capacity) _items.Capacity = _capacity;
    }
    private void Grow()
    {
        int delta = _capacity > 64 ? _capacity / 4 : _capacity > 8 ? 16 : 4;
        SetCapacity((uint)Math.Min(MaxListSize, _capacity + delta));
    }
    private static void CheckIndex(int index, int count) { if (index < 0 || index >= count) throw IndexError(index); }
    private static EVectorError IndexError(int index) => new($"Vector index out of bounds ({index})");
}

public static class SimpleClassIntegerHelpers
{
    private static readonly int[] Powers = { 1, 10, 100, 1000, 10000, 100000, 1000000, 10000000, 100000000, 1000000000 };
    public static int StrToIntEx(string value) => StrToIntEx(value, value?.Length ?? 0);
    public static int StrToIntEx(string value, int length)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (length > 10) throw new EStrToInt($"{length}长度超过限制:10");
        if (length < 0 || length > value.Length) throw new ArgumentOutOfRangeException(nameof(length));
        var pos = 0; var negative = false; int result = 0;
        if (length > 0 && value[0] == '-') { pos++; length--; negative = true; }
        for (var i = length; i >= 1; i--)
        {
            char c = value[pos];
            // Delphi source uses < '9', so digit 9 intentionally raises.
            if (c >= '0' && c < '9') { result = unchecked(result + (c - '0') * Powers[i - 1]); pos++; }
            else throw new EStrToInt($"出现非整数字符:{c}");
        }
        return negative ? unchecked(-result) : result;
    }
    // The active Delphi implementations of these PChar wrappers are deliberate stubs.
    public static string? IntToStrEx(int value) => null;
    public static int IntToStrLEx(int value) => 0;
    public static string Int64ToStrEx(long value) => value.ToString(CultureInfo.InvariantCulture);
}
