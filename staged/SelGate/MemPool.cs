namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>Delphi TMemPool reserves this many extra descriptors to delay reuse after a free.</summary>
public static class MemPoolConstants
{
    public const int SPACE_MEM_BLOCK_COUNT = 32;
}

public sealed class EMemPool : Exception
{
    public EMemPool(string message) : base(message) { }
    public EMemPool(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>
/// Managed node corresponding to the Delphi packed TMemNode record. <see cref="MemBuffer"/>
/// is stable for the lifetime of the pool. PriorNode/NextNode form the current live list;
/// MemoryIDNext follows all physical descriptors in their original order.
/// </summary>
public sealed class MemPoolNode
{
    internal MemPoolNode(uint id, byte[] buffer)
    {
        Id = id;
        MemBuffer = buffer;
    }

    public bool InUse { get; internal set; }
    public MemPoolNode? PriorNode { get; internal set; }
    public MemPoolNode? NextNode { get; internal set; }
    public MemPoolNode? MemoryIDNext { get; internal set; }
    public byte[] MemBuffer { get; }

    /// <summary>
    /// Opaque stable ID used in place of the original Win32 pointer-valued UINT. It is
    /// only valid with the pool that issued it and remains stable when the block is reused.
    /// </summary>
    public uint Id { get; }
}

/// <summary>
/// Managed port of SelGate/MemPool.pas. It retains the fixed physical descriptor count
/// (logical capacity plus 32), delayed reuse through a rotating free list, live-list
/// iteration, destroy callbacks, explicit lock API, and the Delphi logical-capacity check.
///
/// Delphi exposed node addresses as UINT IDs and returned PAnsiChar values into one
/// contiguous HeapAlloc region. The port uses stable opaque uint IDs and stable byte arrays
/// instead, so no native pointer or ABI-compatible TMemNode layout is exposed. Operations
/// are synchronized internally as well as through LockMemPool/UnLockMemPool.
/// </summary>
public sealed class TMemPool : IDisposable
{
    private readonly object _gate = new();
    private readonly List<MemPoolNode> _nodes;
    private readonly int _logicalBlockCount;
    private readonly int _blockSize;
    private MemPoolNode? _freeHead;
    private MemPoolNode? _freeTail;
    private MemPoolNode? _localHeader;
    private MemPoolNode? _tailLiveNode;
    private MemPoolNode? _pollMemNode;
    private int _inUseBlock;
    private bool _disposed;

    public TMemPool(int memoryBlockCount, int memoryBlockSize)
    {
        if (memoryBlockCount < 0)
            throw new EMemPool("Memory block count cannot be negative.");
        if (memoryBlockSize < 0)
            throw new EMemPool("Memory block size cannot be negative.");

        int realCount;
        try { realCount = checked(memoryBlockCount + MemPoolConstants.SPACE_MEM_BLOCK_COUNT); }
        catch (OverflowException ex) { throw new EMemPool("Requested pool size is too large.", ex); }

        _logicalBlockCount = memoryBlockCount;
        _blockSize = memoryBlockSize;
        try
        {
            _nodes = new List<MemPoolNode>(realCount);
            for (var i = 0; i < realCount; i++)
                _nodes.Add(new MemPoolNode(checked((uint)i + 1), new byte[memoryBlockSize]));
        }
        catch (Exception ex) when (ex is OutOfMemoryException or OverflowException)
        {
            throw new EMemPool("Failed to allocate the memory pool.", ex);
        }

        BuildMemoryList();
    }

    public MemPoolNode? MemoryIDHeader { get { lock (_gate) return _nodes.Count == 0 ? null : _nodes[0]; } }
    public MemPoolNode? MemoryLocalHeader { get { lock (_gate) return _localHeader; } }
    public int RealBlockCount => _nodes.Count;
    public int MemoryBlockCount => _logicalBlockCount;
    public int MemoryBlockSize => _blockSize;
    public int InUseBlock { get { lock (_gate) return _inUseBlock; } }
    public int FreeBlock { get { lock (_gate) return _logicalBlockCount - _inUseBlock; } }

    /// <summary>Runs once for each still-allocated block during ClearMemPool/Dispose.</summary>
    public Action<uint, byte[]>? OnDestroyEvent { get; set; }

    /// <summary>Compatibility monitor; Monitor is reentrant like Delphi's critical section.</summary>
    public void LockMemPool() => Monitor.Enter(_gate);
    public void UnLockMemPool() => Monitor.Exit(_gate);

    /// <summary>Sets the iterator to the first currently allocated block.</summary>
    public void FirstMemory()
    {
        lock (_gate) _pollMemNode = _localHeader;
    }

    public void NextMemory()
    {
        lock (_gate)
            if (_pollMemNode is not null)
                _pollMemNode = _pollMemNode.NextNode;
    }

    public byte[] MemoryItem()
    {
        lock (_gate)
            return _pollMemNode?.MemBuffer ?? throw new InvalidOperationException("The memory iterator is not positioned on a node.");
    }

    public MemPoolNode? MemoryIDItem()
    {
        lock (_gate) return _pollMemNode;
    }

    public bool IsEnd()
    {
        lock (_gate) return _pollMemNode is null || !_pollMemNode.InUse;
    }

    /// <summary>
    /// Allocates the next block, returning null and ID zero when logical capacity is full.
    /// The block contents are not cleared when a previously freed block is reused.
    /// </summary>
    public byte[]? GetMemory(out uint memId)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            memId = 0;
            if (_inUseBlock >= _logicalBlockCount) return null;
            if (_freeHead is null) return null;

            var node = _freeHead;
            _freeHead = node.MemoryIDNext;
            if (_freeHead is null) _freeTail = null;
            node.MemoryIDNext = null;

            node.InUse = true;
            node.PriorNode = _tailLiveNode;
            node.NextNode = null;
            if (_tailLiveNode is null) _localHeader = node;
            else _tailLiveNode.NextNode = node;
            _tailLiveNode = node;
            _inUseBlock++;
            memId = node.Id;
            return node.MemBuffer;
        }
    }

    /// <summary>Returns false for an out-of-pool, stale, or already freed ID.</summary>
    public bool FreeMemory(uint memId)
    {
        lock (_gate)
        {
            if (_disposed || !IsRightKey(memId)) return false;
            var node = _nodes[checked((int)(memId - 1))];
            if (!node.InUse) return false;

            if (node.PriorNode is not null) node.PriorNode.NextNode = node.NextNode;
            else _localHeader = node.NextNode;
            if (node.NextNode is not null) node.NextNode.PriorNode = node.PriorNode;
            else _tailLiveNode = node.PriorNode;
            if (_localHeader is null) _tailLiveNode = null;

            node.PriorNode = null;
            node.NextNode = null;
            node.InUse = false;
            AppendFreeNode(node);
            _inUseBlock--;
            return true;
        }
    }

    public bool IsRightKey(int keyId) => keyId > 0 && IsRightKey((uint)keyId);

    public bool IsRightKey(uint keyId) => keyId > 0 && keyId <= (uint)_nodes.Count;

    /// <summary>
    /// Calls destroy handlers for live blocks, resets descriptor links and the free-list
    /// order, and leaves each block's bytes untouched, matching BuilderMemoryList.
    /// </summary>
    public void ClearMemPool()
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            NotifyLiveBlocks();
            BuildMemoryList();
        }
    }

    private void BuildMemoryList()
    {
        _localHeader = null;
        _tailLiveNode = null;
        _pollMemNode = null;
        _inUseBlock = 0;
        _freeHead = _nodes.Count == 0 ? null : _nodes[0];
        _freeTail = _nodes.Count == 0 ? null : _nodes[^1];
        for (var i = 0; i < _nodes.Count; i++)
        {
            var node = _nodes[i];
            node.InUse = false;
            node.PriorNode = null;
            node.NextNode = null;
            node.MemoryIDNext = i + 1 < _nodes.Count ? _nodes[i + 1] : null;
        }
    }

    private void AppendFreeNode(MemPoolNode node)
    {
        node.MemoryIDNext = null;
        if (_freeTail is null) _freeHead = node;
        else _freeTail.MemoryIDNext = node;
        _freeTail = node;
    }

    private void NotifyLiveBlocks()
    {
        var callback = OnDestroyEvent;
        if (callback is null) return;
        var node = _localHeader;
        while (node is not null)
        {
            callback(node.Id, node.MemBuffer);
            node = node.NextNode;
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(TMemPool));
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            NotifyLiveBlocks();
            _disposed = true;
            _localHeader = null;
            _tailLiveNode = null;
            _freeHead = null;
            _freeTail = null;
            _pollMemNode = null;
            GC.SuppressFinalize(this);
        }
    }
}
