namespace GameOfGeeM2.CSharp.SelGate;

public static class FixedMemoryPoolConstants
{
    public const int DEFAULT_MEMORY_COUNT = 1024;
    public const int MAX_REALLOC_COUNT = 128;
    public const int SPACE_MEM_BLOCK_COUNT = 16;
}

public sealed class EFixedMemoryPool : Exception
{
    public EFixedMemoryPool(string message) : base(message) { }
    public EFixedMemoryPool(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>
/// Managed equivalent of the Delphi TXMemItem header plus returned PAnsiChar.
/// The memory buffer is a stable byte array; callers own its contents until the
/// corresponding block is freed. No native pointer is exposed by this port.
/// </summary>
public sealed class PoolMemoryItem
{
    internal PoolMemoryItem(PoolMemoryNode node, byte[] buffer)
    {
        MemNode = node;
        MemBuffer = buffer;
    }

    public PoolMemoryNode MemNode { get; }
    public byte[] MemBuffer { get; }
}

/// <summary>
/// Stable block descriptor. Index matches the source's one-based DWORD ID.
/// PriorNode/NextNode walk the current in-use list, while MemoryIdNext walks all
/// physically allocated nodes in allocation-ID order.
/// </summary>
public sealed class PoolMemoryNode
{
    internal PoolMemoryNode(uint index, byte[] buffer)
    {
        Index = index;
        MemItem = new PoolMemoryItem(this, buffer);
    }

    public bool InUse { get; internal set; }
    public PoolMemoryNode? PriorNode { get; internal set; }
    public PoolMemoryNode? NextNode { get; internal set; }
    public PoolMemoryNode? MemoryIdNext { get; internal set; }
    public PoolMemoryItem MemItem { get; }
    public uint Index { get; }
}

/// <summary>Read-only segment description corresponding to the Delphi FReMemPosArray.</summary>
public readonly record struct MemoryPoolSegment(uint MinIndex, uint MaxIndex, int Count);

/// <summary>
/// Managed port of SelGate/FixedMemoryPool.pas. It retains one-based stable IDs,
/// the logical allocation threshold, the source's 16 sentinel/spare blocks,
/// segment growth by the original initial count, 128-segment ceiling, reuse after
/// FreeMemory, peak/live counters, iteration through live nodes, and destroy callbacks.
///
/// Delphi HeapAlloc returned stable PAnsiChar values and pointer arithmetic was
/// x86-specific. Here each returned block is a stable byte[]; exact native pointer
/// identity, unmanaged ABI layout, and direct pointer-to-ID arithmetic are replaced
/// by reference identity plus GetMemoryFromID. Public operations are internally
/// synchronized (stronger than Delphi, where clients had to pair LockMemPool calls).
/// </summary>
public sealed class TFixedMemoryPool : IDisposable
{
    private const int LegacyMemItemHeaderSize32 = 8; // two 32-bit Delphi pointers

    private readonly object _gate = new();
    private readonly List<PoolMemoryNode> _nodes = new();
    private readonly Queue<PoolMemoryNode> _freeQueue = new();
    private readonly List<MemoryPoolSegment> _segments = new(FixedMemoryPoolConstants.MAX_REALLOC_COUNT);
    private readonly int _initialBlockCount;
    private readonly int _bufferSize;
    private readonly int _memItemHeaderSize;
    private int _logicalBlockCount;
    private int _inUseBlock;
    private int _maxInUseBlock;
    private bool _disposed;
    private PoolMemoryNode? _localHeader;
    private PoolMemoryNode? _tailInUse;
    private PoolMemoryNode? _pollMemNode;

    public TFixedMemoryPool(int memoryBlockSize, int memoryBlockCount = FixedMemoryPoolConstants.DEFAULT_MEMORY_COUNT)
    {
        if (memoryBlockSize < 0)
            throw new EFixedMemoryPool("Memory block size cannot be negative.");
        if (memoryBlockCount <= 0)
            throw new EFixedMemoryPool("Memory block count must be positive.");
        _initialBlockCount = memoryBlockCount;
        _logicalBlockCount = memoryBlockCount;
        _bufferSize = memoryBlockSize;
        // The source project is a Win32 Delphi application. Preserve its externally
        // visible MemoryBlockSize value, while reporting the current native header
        // width separately when running under a 64-bit CLR.
        _memItemHeaderSize = IntPtr.Size == 4 ? LegacyMemItemHeaderSize32 : 16;
        MemoryBlockSize = checked(memoryBlockSize + _memItemHeaderSize);

        int initialPhysicalCount;
        try { initialPhysicalCount = checked(memoryBlockCount + FixedMemoryPoolConstants.SPACE_MEM_BLOCK_COUNT); }
        catch (OverflowException ex) { throw new EFixedMemoryPool("Requested pool size is too large.", ex); }

        try
        {
            AddSegment(initialPhysicalCount, firstId: 1);
        }
        catch (OutOfMemoryException ex)
        {
            throw new EFixedMemoryPool("Failed to allocate the initial memory pool.", ex);
        }
    }

    /// <summary>Returns the first physical node in stable ID order.</summary>
    public PoolMemoryNode? MemoryIDHeader { get { lock (_gate) return _nodes.Count == 0 ? null : _nodes[0]; } }
    public PoolMemoryNode? MemoryLocalHeader { get { lock (_gate) return _localHeader; } }
    /// <summary>Logical capacity used by GetMemory's source-compatible growth check.</summary>
    public int MemoryBlockCount { get { lock (_gate) return _logicalBlockCount; } }
    /// <summary>Requested payload plus Delphi TXMemItem header, matching FBlockSize.</summary>
    public int MemoryBlockSize { get; }
    public int RequestedBlockSize => _bufferSize;
    public int InUseBlock { get { lock (_gate) return _inUseBlock; } }
    public int MaxInUseBlock { get { lock (_gate) return _maxInUseBlock; } }
    public int FreeBlock { get { lock (_gate) return _logicalBlockCount - _inUseBlock; } }
    public int PhysicalBlockCount { get { lock (_gate) return _nodes.Count; } }
    public int ReAllocCount { get { lock (_gate) return _segments.Count; } }
    public IReadOnlyList<MemoryPoolSegment> Segments { get { lock (_gate) return _segments.ToArray(); } }

    /// <summary>Called once for each block still checked out during Clear/Dispose.</summary>
    public Action<TFixedMemoryPool, byte[]>? OnDestroyEvent { get; set; }

    /// <summary>Compatibility monitor. Public operations also lock internally.</summary>
    public void LockMemPool() => Monitor.Enter(_gate);
    public void UnLockMemPool() => Monitor.Exit(_gate);

    /// <summary>
    /// Gets the next block in allocation order. ID is one-based and remains stable
    /// when the block is returned and later reused. Returns null/ID=0 if the 128
    /// segment ceiling or memory pressure prevents growth.
    /// </summary>
    public byte[]? GetMemory(out uint id)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            id = 0;
            if (_inUseBlock >= _logicalBlockCount && !ReAllocMemoryLocked()) return null;
            if (_freeQueue.Count == 0 && !ReAllocMemoryLocked()) return null;
            if (_freeQueue.Count == 0) return null;

            PoolMemoryNode node = _freeQueue.Dequeue();
            if (node.InUse)
                throw new EFixedMemoryPool("Free queue contains a block marked in use.");

            node.InUse = true;
            node.PriorNode = _tailInUse;
            node.NextNode = null;
            if (_tailInUse is null) _localHeader = node;
            else _tailInUse.NextNode = node;
            _tailInUse = node;
            _pollMemNode = _localHeader;
            _inUseBlock++;
            if (_inUseBlock > _maxInUseBlock) _maxInUseBlock = _inUseBlock;
            id = node.Index;
            return node.MemItem.MemBuffer;
        }
    }

    /// <summary>Gets a stable block's byte array by its one-based ID, whether free or live.</summary>
    public byte[]? GetMemoryFromID(uint id)
    {
        lock (_gate)
        {
            if (id == 0) return null;
            // Segment metadata is kept to match the source's range lookup contract.
            foreach (MemoryPoolSegment segment in _segments)
            {
                if (id < segment.MinIndex || id > segment.MaxIndex) continue;
                ulong offset = (ulong)(id - segment.MinIndex);
                if (offset < (ulong)segment.Count) return _nodes[checked((int)(id - 1))].MemItem.MemBuffer;
                return null;
            }
            return null;
        }
    }

    /// <summary>Reference-identity version of Delphi's pointer-range IsUserMemory.</summary>
    public PoolMemoryItem? IsUserMemory(byte[]? memory)
    {
        if (memory is null) return null;
        lock (_gate)
        {
            foreach (PoolMemoryNode node in _nodes)
                if (ReferenceEquals(node.MemItem.MemBuffer, memory)) return node.MemItem;
            return null;
        }
    }

    public uint? GetMemoryId(byte[]? memory)
    {
        if (memory is null) return null;
        lock (_gate)
        {
            foreach (PoolMemoryNode node in _nodes)
                if (ReferenceEquals(node.MemItem.MemBuffer, memory)) return node.Index;
            return null;
        }
    }

    public bool FreeMemory(byte[]? memory)
    {
        if (memory is null) return false;
        lock (_gate)
        {
            if (_disposed || _inUseBlock == 0) return false;
            PoolMemoryNode? node = FindNodeByBuffer(memory);
            return node is not null && FreeNodeLocked(node);
        }
    }

    /// <summary>Convenience overload for callers that carry the source's MemIndex.</summary>
    public bool FreeMemory(uint id)
    {
        lock (_gate)
        {
            if (_disposed || _inUseBlock == 0 || id == 0 || id > (uint)_nodes.Count) return false;
            return FreeNodeLocked(_nodes[checked((int)id - 1)]);
        }
    }

    private bool FreeNodeLocked(PoolMemoryNode node)
    {
        if (!node.InUse) return false;
        if (node.PriorNode is null) _localHeader = node.NextNode;
        else node.PriorNode.NextNode = node.NextNode;
        if (node.NextNode is null) _tailInUse = node.PriorNode;
        else node.NextNode.PriorNode = node.PriorNode;
        node.PriorNode = node.NextNode = null;
        node.InUse = false;
        _inUseBlock--;
        _freeQueue.Enqueue(node);
        return true;
    }

    public void FirstMemory()
    {
        lock (_gate) _pollMemNode = _localHeader;
    }

    public void NextMemory()
    {
        lock (_gate) _pollMemNode = _pollMemNode?.NextNode;
    }

    public byte[] MemoryItem
    {
        get
        {
            lock (_gate)
            {
                if (_pollMemNode is null || !_pollMemNode.InUse)
                    throw new InvalidOperationException("The current memory iterator is at end.");
                return _pollMemNode.MemItem.MemBuffer;
            }
        }
    }

    public PoolMemoryNode? MemoryIDItem { get { lock (_gate) return _pollMemNode; } }
    public bool IsEnd { get { lock (_gate) return _pollMemNode is null || !_pollMemNode.InUse; } }

    /// <summary>
    /// Rebuilds the in-use/free lists without changing bytes or IDs. Active buffers
    /// are reported to OnDestroyEvent before their blocks become free.
    /// </summary>
    public void ClearMemPool()
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            Action<TFixedMemoryPool, byte[]>? callback = OnDestroyEvent;
            if (callback is not null)
                foreach (PoolMemoryNode node in _nodes)
                    if (node.InUse) callback(this, node.MemItem.MemBuffer);
            ResetListsLocked(preservePeak: false);
        }
    }

    /// <summary>Attempts one growth step; exposed for diagnostics and tests.</summary>
    public bool ReAllocMemory()
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            return ReAllocMemoryLocked();
        }
    }

    private bool ReAllocMemoryLocked()
    {
        if (_segments.Count >= FixedMemoryPoolConstants.MAX_REALLOC_COUNT) return false;
        if (_logicalBlockCount > int.MaxValue - _initialBlockCount) return false;
        uint firstId;
        try { firstId = checked(_nodes[^1].Index + 1); }
        catch (OverflowException) { return false; }

        try
        {
            AddSegment(_initialBlockCount, firstId);
            _logicalBlockCount += _initialBlockCount;
            return true;
        }
        catch (OutOfMemoryException) { return false; }
        catch (OverflowException) { return false; }
    }

    private void AddSegment(int count, uint firstId)
    {
        if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
        if (_segments.Count >= FixedMemoryPoolConstants.MAX_REALLOC_COUNT)
            throw new EFixedMemoryPool("Maximum memory segment count reached.");
        uint lastId = checked(firstId + (uint)count - 1);
        int oldCount = _nodes.Count;
        var additions = new PoolMemoryNode[count];
        for (int i = 0; i < count; i++)
            additions[i] = new PoolMemoryNode(checked(firstId + (uint)i), new byte[_bufferSize]);

        for (int i = 0; i < count; i++)
        {
            if (oldCount + i > 0) _nodes[oldCount + i - 1].MemoryIdNext = additions[i];
            _nodes.Add(additions[i]);
            _freeQueue.Enqueue(additions[i]);
        }
        _segments.Add(new MemoryPoolSegment(firstId, lastId, count));
    }

    private PoolMemoryNode? FindNodeByBuffer(byte[] memory)
    {
        foreach (PoolMemoryNode node in _nodes)
            if (ReferenceEquals(node.MemItem.MemBuffer, memory)) return node;
        return null;
    }

    private void ResetListsLocked(bool preservePeak)
    {
        _freeQueue.Clear();
        _localHeader = _tailInUse = _pollMemNode = null;
        foreach (PoolMemoryNode node in _nodes)
        {
            node.InUse = false;
            node.PriorNode = node.NextNode = null;
            _freeQueue.Enqueue(node);
        }
        _inUseBlock = 0;
        if (!preservePeak) _maxInUseBlock = 0;
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(TFixedMemoryPool));
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            Action<TFixedMemoryPool, byte[]>? callback = OnDestroyEvent;
            if (callback is not null)
                foreach (PoolMemoryNode node in _nodes)
                    if (node.InUse) callback(this, node.MemItem.MemBuffer);
            _disposed = true;
            ResetListsLocked(preservePeak: true);
            _nodes.Clear();
            _segments.Clear();
            _freeQueue.Clear();
        }
    }
}
