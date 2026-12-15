using System.Collections;
using System.IO;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

/// <summary>Block classes used by the legacy RunGate buffer implementation.</summary>
public enum TDxMemBlockType
{
    MB_Small,
    MB_Normal,
    MB_Big,
    MB_SpBig,
    MB_Large,
    MB_SPLarge
}

/// <summary>
/// Managed equivalent of TMemoryBlock. Memory is always a fixed-size block;
/// DataLen says how many bytes in that block belong to a linked input buffer.
/// </summary>
public sealed class TMemoryBlock
{
    internal TMemoryBlock(int blockSize, TDxMemBlockType blockType)
    {
        Memory = new byte[blockSize];
        BlockType = blockType;
    }

    public byte[] Memory { get; }
    public TMemoryBlock? Next { get; internal set; }
    public TMemoryBlock? Prev { get; internal set; }
    public TMemoryBlock? NextEx { get; internal set; }
    public TMemoryBlock? PrevEx { get; internal set; }
    public TDxMemBlockType BlockType { get; internal set; }
    public ushort DataLen { get; set; }
}

/// <summary>
/// Thread-safe fixed-block pool. The old unit exposed pointers into these
/// blocks; managed callers receive byte arrays and block objects instead.
/// </summary>
public sealed class TDxMemoryPool : IDisposable
{
    // TMemoryBlock has five pointer fields, a one-byte enum and an aligned
    // Word DataLen; this matches Delphi's record alignment on Win32/x64.
    private static readonly int MetadataSize = IntPtr.Size == 8 ? 48 : 24;
    private readonly object _sync = new();
    private readonly LinkedList<TMemoryBlock> _free = new();
    private readonly HashSet<TMemoryBlock> _inUse = new(ReferenceEqualityComparer.Instance);
    private readonly int _maxFreeBlocks;
    private bool _disposed;

    public TDxMemoryPool(int blockSize, int initCount, TDxMemBlockType blockType, int maxFreeBlocks = 50)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(blockSize);
        ArgumentOutOfRangeException.ThrowIfNegative(initCount);
        ArgumentOutOfRangeException.ThrowIfNegative(maxFreeBlocks);
        BlockSize = checked(((blockSize + 63) / 64) * 64);
        BlockType = blockType;
        _maxFreeBlocks = maxFreeBlocks;
        for (var i = 0; i < initCount; i++)
            _free.AddLast(new TMemoryBlock(BlockSize, BlockType));
        Interlocked.Add(ref s_totalMemoryBytes, (long)initCount * (BlockSize + MetadataSize));
    }

    private static long s_totalMemoryBytes;
    public static long TotalMemoryBytes => Interlocked.Read(ref s_totalMemoryBytes);
    public int BlockSize { get; }
    public TDxMemBlockType BlockType { get; }
    public int UseCount { get { lock (_sync) return _inUse.Count; } }
    public int FreeCount { get { lock (_sync) return _free.Count; } }

    public void Lock() => Monitor.Enter(_sync);
    public void Unlock() => Monitor.Exit(_sync);

    public byte[] GetMemory(bool zero)
    {
        var block = GetMemoryBlock();
        if (zero)
            Array.Clear(block.Memory);
        return block.Memory;
    }

    public void FreeMemory(byte[]? memory)
    {
        if (memory is null) return;
        lock (_sync)
        {
            var block = _inUse.FirstOrDefault(candidate => ReferenceEquals(candidate.Memory, memory));
            if (block is not null)
                ReturnBlock(block, allowExactCapacity: false);
        }
    }

    public TMemoryBlock GetMemoryBlock()
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            TMemoryBlock block;
            if (_free.First is { } first)
            {
                block = first.Value;
                _free.RemoveFirst();
            }
            else
            {
                block = new TMemoryBlock(BlockSize, BlockType);
                Interlocked.Add(ref s_totalMemoryBytes, BlockSize + MetadataSize);
            }

            block.Next = block.Prev = block.NextEx = block.PrevEx = null;
            block.DataLen = 0;
            block.BlockType = BlockType;
            _inUse.Add(block);
            return block;
        }
    }

    public void FreeMemoryBlock(TMemoryBlock? block)
    {
        if (block is null) return;
        lock (_sync)
            ReturnBlock(block, allowExactCapacity: true);
    }

    private void ReturnBlock(TMemoryBlock block, bool allowExactCapacity)
    {
        if (!_inUse.Remove(block)) return;
        block.Next = block.Prev = block.NextEx = block.PrevEx = null;
        block.DataLen = 0;
        // Delphi has two intentionally different cache predicates:
        // FreeMemory uses FFreeCount + 1 < FMaxFreeBlocks, while
        // FreeMemoryBlock uses FFreeCount + 1 <= FMaxFreeBlocks.
        if (!_disposed && (allowExactCapacity
                ? _free.Count + 1 <= _maxFreeBlocks
                : _free.Count + 1 < _maxFreeBlocks))
            _free.AddLast(block);
        else
            Interlocked.Add(ref s_totalMemoryBytes, -(BlockSize + MetadataSize));
    }

    public void Clear()
    {
        lock (_sync)
        {
            var count = _free.Count + _inUse.Count;
            _free.Clear();
            _inUse.Clear();
            Interlocked.Add(ref s_totalMemoryBytes, -(long)count * (BlockSize + MetadataSize));
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            var count = _free.Count + _inUse.Count;
            _free.Clear();
            _inUse.Clear();
            _disposed = true;
            Interlocked.Add(ref s_totalMemoryBytes, -(long)count * (BlockSize + MetadataSize));
        }
    }
}

internal static class TDxMemoryPools
{
    private static readonly Lazy<TDxMemoryPool>[] s_pools =
    [
        new(() => new TDxMemoryPool(128, 30, TDxMemBlockType.MB_Small, 30)),
        new(() => new TDxMemoryPool(640, 30, TDxMemBlockType.MB_Normal, 30)),
        new(() => new TDxMemoryPool(1024, 30, TDxMemBlockType.MB_Big, 30)),
        new(() => new TDxMemoryPool(2048, 30, TDxMemBlockType.MB_SpBig, 30)),
        new(() => new TDxMemoryPool(4096, 30, TDxMemBlockType.MB_Large, 30)),
        new(() => new TDxMemoryPool(4096 * 4, 30, TDxMemBlockType.MB_SPLarge, 30))
    ];

    public static TDxMemoryPool Get(TDxMemBlockType type) => s_pools[(int)type].Value;
    public static int GetBlockSize(TDxMemBlockType type) => Get(type).BlockSize;
    public static TDxMemBlockType ForLength(int length)
    {
        foreach (var type in Enum.GetValues<TDxMemBlockType>())
            if (length <= GetBlockSize(type)) return type;
        return TDxMemBlockType.MB_SPLarge;
    }
}

public static class TDxBufferMetrics
{
    public static long GetTotalMemBytes() => TDxMemoryPool.TotalMemoryBytes;
}

/// <summary>
/// Segmented pooled stream used by RunGate. Reads and writes preserve byte
/// order and the Delphi stream's block alignment, while all public APIs are
/// managed and do not expose unstable native pointers.
/// </summary>
public sealed class TDxMemoryStream : Stream
{
    private List<TMemoryBlock> _blocks = new();
    private long _length;
    private long _position;
    private long? _markPosition;
    private TDxMemBlockType _memBlockType;

    public TDxMemoryStream(TDxMemBlockType memType = TDxMemBlockType.MB_Small) => _memBlockType = memType;

    public TDxMemBlockType MemBlockType
    {
        get => _memBlockType;
        set
        {
            if (_memBlockType == value) return;
            Clear();
            _memBlockType = value;
        }
    }

    public int BlockSize => TDxMemoryPools.GetBlockSize(_memBlockType);
    public IReadOnlyList<TMemoryBlock> Blocks => _blocks;
    public TMemoryBlock? Head => _blocks.Count == 0 ? null : _blocks[0];
    public TMemoryBlock? Last => _blocks.Count == 0 ? null : _blocks[^1];

    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => true;
    public override long Length => _length;
    public override long Position
    {
        get => _position;
        set => Seek(value, SeekOrigin.Begin);
    }

    public override void Flush() { }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset + count, buffer.Length);
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> destination)
    {
        if (destination.Length == 0 || _position >= _length) return 0;
        var count = (int)Math.Min(destination.Length, _length - _position);
        CopyFromBlocks(_position, destination[..count]);
        _position += count;
        return count;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        long target = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => checked(_position + offset),
            // The Delphi stream treats the end offset as a distance backward;
            // it negates positive values too. Retain this legacy convention.
            SeekOrigin.End => checked(_length - Math.Abs(offset)),
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };
        _position = Math.Clamp(target, 0, _length);
        return _position;
    }

    public override void SetLength(long value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        if (value > int.MaxValue)
            throw new IOException("The legacy stream uses signed 32-bit lengths.");
        var blockSize = BlockSize;
        var desiredCount = value == 0 ? 0 : checked((int)((value + blockSize - 1) / blockSize));
        while (_blocks.Count < desiredCount)
            _blocks.Add(TDxMemoryPools.Get(_memBlockType).GetMemoryBlock());
        while (_blocks.Count > desiredCount)
        {
            TDxMemoryPools.Get(_blocks[^1].BlockType).FreeMemoryBlock(_blocks[^1]);
            _blocks.RemoveAt(_blocks.Count - 1);
        }
        _length = value;
        if (_position > value) _position = value;
        RefreshBlockLinks();
        UpdateDataLengths();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset + count, buffer.Length);
        Write(buffer.AsSpan(offset, count));
    }

    public override void Write(ReadOnlySpan<byte> source)
    {
        if (source.Length == 0) return;
        var end = checked(_position + source.Length);
        if (end > int.MaxValue) throw new IOException("The legacy stream uses signed 32-bit lengths.");
        if (end > _length) SetLength(end);
        CopyToBlocks(_position, source);
        _position = end;
    }

    public void Clear() => SetLength(0);
    public void SaveCurBlock() => _markPosition = _position;
    public void RestoreCurBlock() { if (_markPosition is long mark) _position = Math.Clamp(mark, 0, _length); }

    public void SaveToStream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var oldPosition = _position;
        try
        {
            _position = 0;
            var buffer = new byte[Math.Min(BlockSize, 16 * 1024)];
            while (true)
            {
                var read = Read(buffer, 0, buffer.Length);
                if (read == 0) break;
                stream.Write(buffer, 0, read);
            }
        }
        finally { _position = oldPosition; }
    }

    public void SaveToFile(string fileName)
    {
        // Delphi leaves the target untouched when the stream has no blocks.
        if (_blocks.Count == 0) return;
        using var stream = File.Create(fileName);
        SaveToStream(stream);
    }

    public void LoadFromStream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead) throw new ArgumentException("Stream is not readable.", nameof(stream));
        if (stream.CanSeek) stream.Position = 0;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        Clear();
        _position = 0;
        Write(copy.GetBuffer().AsSpan(0, checked((int)copy.Length)));
        _position = 0;
    }

    public void LoadFromFile(string fileName)
    {
        using var stream = File.OpenRead(fileName);
        LoadFromStream(stream);
    }

    public void WriteStream(Stream stream, int length)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        var buffer = new byte[Math.Min(Math.Max(length, 1), 16 * 1024)];
        var remaining = length;
        while (remaining > 0)
        {
            var take = Math.Min(remaining, buffer.Length);
            stream.ReadExactly(buffer.AsSpan(0, take));
            Write(buffer.AsSpan(0, take));
            remaining -= take;
        }
    }

    public void ReadStream(Stream stream, int length)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        var remaining = (int)Math.Min(length, _length - _position);
        var buffer = new byte[Math.Min(Math.Max(remaining, 1), 16 * 1024)];
        while (remaining > 0)
        {
            var take = Math.Min(remaining, buffer.Length);
            var read = Read(buffer, 0, take);
            if (read == 0) break;
            stream.Write(buffer, 0, read);
            remaining -= read;
        }
    }

    /// <summary>Transfers the current blocks to the input link without copying.</summary>
    public void LinkToBufferList(TBufferLink bufferList)
    {
        ArgumentNullException.ThrowIfNull(bufferList);
        UpdateDataLengths();
        foreach (var block in _blocks)
        {
            block.Next = block.Prev = null;
            bufferList.AppendOwnedBlock(block);
        }
        _blocks.Clear();
        _length = _position = 0;
        _markPosition = null;
    }

    /// <summary>Copies available input bytes into this stream, up to dataLen.</summary>
    public void LoadFromBufferList(TBufferLink bufferList, int dataLen)
    {
        ArgumentNullException.ThrowIfNull(bufferList);
        ArgumentOutOfRangeException.ThrowIfNegative(dataLen);
        SetLength(dataLen);
        _position = 0;
        var all = new byte[dataLen];
        var read = bufferList.ReadBuffer(all);
        Write(all.AsSpan(0, read));
        _position = 0;
    }

    public void SwapStreamLink(TDxMemoryStream other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (ReferenceEquals(this, other)) return;
        (_memBlockType, other._memBlockType) = (other._memBlockType, _memBlockType);
        (_length, other._length) = (other._length, _length);
        (_blocks, other._blocks) = (other._blocks, _blocks);
        _position = other._position = 0;
        _markPosition = other._markPosition = null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Clear();
        base.Dispose(disposing);
    }

    private void EnsureBlockLinks() => RefreshBlockLinks();

    private void RefreshBlockLinks()
    {
        for (var i = 0; i < _blocks.Count; i++)
        {
            var block = _blocks[i];
            block.PrevEx = i == 0 ? null : _blocks[i - 1];
            block.NextEx = i + 1 == _blocks.Count ? null : _blocks[i + 1];
        }
    }

    private void UpdateDataLengths()
    {
        var remaining = _length;
        foreach (var block in _blocks)
        {
            block.DataLen = checked((ushort)Math.Min(remaining, block.Memory.Length));
            remaining -= block.DataLen;
        }
    }

    private void CopyFromBlocks(long position, Span<byte> target)
    {
        var blockSize = BlockSize;
        var copied = 0;
        while (copied < target.Length)
        {
            var blockIndex = checked((int)(position / blockSize));
            var blockOffset = (int)(position % blockSize);
            var count = Math.Min(target.Length - copied, blockSize - blockOffset);
            _blocks[blockIndex].Memory.AsSpan(blockOffset, count).CopyTo(target[copied..]);
            copied += count;
            position += count;
        }
    }

    private void CopyToBlocks(long position, ReadOnlySpan<byte> source)
    {
        var blockSize = BlockSize;
        var copied = 0;
        while (copied < source.Length)
        {
            var blockIndex = checked((int)(position / blockSize));
            var blockOffset = (int)(position % blockSize);
            var count = Math.Min(source.Length - copied, blockSize - blockOffset);
            source.Slice(copied, count).CopyTo(_blocks[blockIndex].Memory.AsSpan(blockOffset, count));
            copied += count;
            position += count;
        }
    }
}

/// <summary>
/// Segmented receive buffer. A read that spans packet arrivals retains the
/// source unit's byte-oriented behavior; callers can mark and restore cursors
/// while inspecting an incomplete message frame.
/// </summary>
public sealed class TBufferLink : IDisposable
{
    private TMemoryBlock? _head;
    private TMemoryBlock? _last;
    private TMemoryBlock? _read;
    private int _readPosition;
    private TMemoryBlock? _mark;
    private int _markPosition;
    private bool _markValid;
    private bool _disposed;

    public TMemoryBlock? Head => _head;
    public TMemoryBlock? Last => _last;
    public int ValidCount
    {
        get
        {
            var count = 0;
            var block = _read ?? _head;
            var pos = _read is null ? 0 : _readPosition;
            while (block is not null)
            {
                count = checked(count + Math.Max(0, block.DataLen - pos));
                pos = 0;
                block = block.NextEx;
            }
            return count;
        }
    }

    public void AddBuffer(ReadOnlySpan<byte> bytes)
    {
        ThrowIfDisposed();
        if (bytes.IsEmpty) return;
        var consumed = 0;
        if (_last is not null && _last.DataLen < _last.Memory.Length)
        {
            var tailCount = Math.Min(bytes.Length, _last.Memory.Length - _last.DataLen);
            bytes[..tailCount].CopyTo(_last.Memory.AsSpan(_last.DataLen));
            _last.DataLen = checked((ushort)(_last.DataLen + tailCount));
            consumed = tailCount;
        }

        while (consumed < bytes.Length)
        {
            var remaining = bytes.Length - consumed;
            // Delphi uses 16KB blocks up to their limit and 2KB blocks for
            // each subsequent segment of a larger input.
            var exceedsLargestPool = remaining > TDxMemoryPools.GetBlockSize(TDxMemBlockType.MB_SPLarge);
            var type = exceedsLargestPool
                ? TDxMemBlockType.MB_SPLarge
                : TDxMemoryPools.ForLength(remaining);
            var pool = TDxMemoryPools.Get(type);
            var block = pool.GetMemoryBlock();
            // The Delphi fallback allocates a 16KB block but advances by one
            // normal 2KB block. Retain that observable segmentation quirk.
            var count = exceedsLargestPool
                ? Math.Min(remaining, TDxMemoryPools.GetBlockSize(TDxMemBlockType.MB_SpBig))
                : Math.Min(remaining, block.Memory.Length);
            bytes.Slice(consumed, count).CopyTo(block.Memory);
            block.DataLen = checked((ushort)count);
            AppendOwnedBlock(block);
            consumed += count;
        }
    }

    public void AddBuffer(byte[] buffer, int offset, int length)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset + length, buffer.Length);
        AddBuffer(buffer.AsSpan(offset, length));
    }

    /// <summary>Legacy pointer overload replacement; copies from offset zero.</summary>
    public void AddBuffer(byte[] buffer) => AddBuffer(buffer.AsSpan());

    /// <summary>
    /// Legacy AddMemBlockLink ignored its pointer argument and allocated a
    /// fresh small block; the managed version accepts bytes explicitly.
    /// </summary>
    public void AddMemBlockLink(ReadOnlySpan<byte> data)
    {
        var block = TDxMemoryPools.Get(TDxMemBlockType.MB_Small).GetMemoryBlock();
        var count = Math.Min(data.Length, block.Memory.Length);
        data[..count].CopyTo(block.Memory);
        block.DataLen = checked((ushort)count);
        AppendOwnedBlock(block);
    }

    public void AddMemBlockLink(TMemoryBlock block) => AppendOwnedBlock(block);

    public int ReadBuffer(Span<byte> destination)
    {
        ThrowIfDisposed();
        var readCount = 0;
        var block = _read ?? _head;
        var position = _read is null ? 0 : _readPosition;
        while (block is not null && readCount < destination.Length)
        {
            var available = Math.Max(0, block.DataLen - position);
            if (available == 0)
            {
                block = block.NextEx;
                position = 0;
                if (block is not null) { _read = block; _readPosition = 0; }
                continue;
            }
            var take = Math.Min(available, destination.Length - readCount);
            block.Memory.AsSpan(position, take).CopyTo(destination[readCount..]);
            readCount += take;
            position += take;
            _read = block;
            _readPosition = position;
            if (position == block.DataLen && readCount < destination.Length)
            {
                block = block.NextEx;
                position = 0;
                if (block is not null) { _read = block; _readPosition = 0; }
            }
        }
        return readCount;
    }

    public int ReadBuffer(byte[] destination, int offset, int length)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset + length, destination.Length);
        return ReadBuffer(destination.AsSpan(offset, length));
    }

    public int ReadBufferWhileFindChar(Span<byte> destination, byte value)
        => ReadBufferWhileFindCharCore(destination, value, copy: true);

    private int ReadBufferWhileFindCharCore(Span<byte> destination, byte value, bool copy)
    {
        ThrowIfDisposed();
        var block = _read ?? _head;
        var position = _read is null ? 0 : _readPosition;
        var copied = 0;
        while (block is not null)
        {
            var end = block.DataLen;
            if (position >= end)
            {
                block = block.NextEx;
                position = 0;
                if (block is not null) { _read = block; _readPosition = 0; }
                continue;
            }

            var relative = block.Memory.AsSpan(position, end - position).IndexOf(value);
            var take = relative < 0 ? end - position : relative + 1;
            if (copy && copied + take > destination.Length)
                throw new ArgumentException("Destination is shorter than the delimited frame.", nameof(destination));
            if (copy) block.Memory.AsSpan(position, take).CopyTo(destination[copied..]);
            copied += take;
            position += take;
            _read = block;
            _readPosition = position;
            if (relative >= 0) return copied;

            block = block.NextEx;
            position = 0;
            if (block is not null) { _read = block; _readPosition = 0; }
        }
        // The Delphi method returns zero if the delimiter is absent, even
        // though its cursor advances over the available bytes.
        return 0;
    }

    public int ReadBufferWhileFindChar(byte[]? destination, byte value)
    {
        if (destination is null)
            return ReadBufferWhileFindCharCore(Span<byte>.Empty, value, copy: false);
        return ReadBufferWhileFindChar(destination.AsSpan(), value);
    }

    public void MarkReaderIndex() { _mark = _read; _markPosition = _readPosition; _markValid = true; }
    public void RestoreReaderIndex()
    {
        if (!_markValid) return;
        _read = _mark;
        _readPosition = _markPosition;
    }

    public void ClearBuffer()
    {
        var block = _last;
        while (block is not null)
        {
            var previous = block.PrevEx;
            TDxMemoryPools.Get(block.BlockType).FreeMemoryBlock(block);
            block = previous;
        }
        _head = _last = _read = _mark = null;
        _readPosition = _markPosition = 0;
        _markValid = false;
    }

    public void ClearHaveReadBuffer()
    {
        if (_read is null) return;
        var block = _read.PrevEx;
        HashSet<TMemoryBlock>? released = null;
        while (block is not null)
        {
            var previous = block.PrevEx;
            (released ??= new HashSet<TMemoryBlock>(ReferenceEqualityComparer.Instance)).Add(block);
            TDxMemoryPools.Get(block.BlockType).FreeMemoryBlock(block);
            block = previous;
        }
        _read.PrevEx = null;
        _head = _read;
        if (_markValid && (_mark is null || released?.Contains(_mark) == true))
        {
            _mark = null;
            _markPosition = 0;
            _markValid = false;
        }
    }

    internal void AppendOwnedBlock(TMemoryBlock block)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(block);
        block.NextEx = null;
        block.PrevEx = _last;
        if (_last is null) _head = block;
        else _last.NextEx = block;
        _last = block;
    }

    public void Dispose()
    {
        if (_disposed) return;
        ClearBuffer();
        _disposed = true;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}

/// <summary>Small thread-safe object reuse pool.</summary>
public sealed class TDxObjectPool : IDisposable
{
    private readonly object _sync = new();
    private readonly Stack<object> _unused = new();
    private readonly HashSet<object> _used = new(ReferenceEqualityComparer.Instance);
    private readonly Func<object> _factory;
    private readonly int _maxObjects;

    public TDxObjectPool(int maxCount) : this(maxCount, () => throw new InvalidOperationException("An object factory or type is required.")) { }
    public TDxObjectPool(int maxCount, Type objectClass)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxCount);
        ArgumentNullException.ThrowIfNull(objectClass);
        _maxObjects = maxCount;
        _factory = () => Activator.CreateInstance(objectClass) ?? throw new InvalidOperationException($"Cannot create {objectClass}.");
    }
    public TDxObjectPool(int maxCount, Func<object> factory)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxCount);
        _maxObjects = maxCount;
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    public object GetObject()
    {
        lock (_sync)
        {
            var item = _unused.Count == 0 ? _factory() : _unused.Pop();
            _used.Add(item);
            return item;
        }
    }

    public void FreeObject(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        lock (_sync)
        {
            if (!_used.Remove(item)) return;
            if (_unused.Count < _maxObjects) _unused.Push(item);
            else if (item is IDisposable disposable) disposable.Dispose();
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            foreach (var item in _used.Concat(_unused))
                if (item is IDisposable disposable) disposable.Dispose();
            _used.Clear();
            _unused.Clear();
        }
    }
}

/// <summary>
/// Fixed-capacity FIFO ring stream. The old stream's exposed Size is its
/// capacity, while DataSize and CanWriteSize describe queued bytes and free
/// space respectively.
/// </summary>
public sealed class TDxRingStream : Stream
{
    private byte[] _buffer;
    // The Delphi implementation keeps monotonically increasing cursors and
    // wraps only the underlying block pointer. Do the same, then map positions
    // to the physical byte array with modulo arithmetic.
    private int _readPosition;
    private int _writePosition;
    private int? _readerMark;
    private int? _writerMark;

    public TDxRingStream(uint ringBufferSize, TDxMemBlockType memType = TDxMemBlockType.MB_Small)
    {
        if (ringBufferSize > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(ringBufferSize));
        _buffer = new byte[(int)ringBufferSize];
        MemBlockType = memType;
    }

    public TDxMemBlockType MemBlockType { get; }
    public int CanWriteSize => _writePosition > _readPosition
        ? _buffer.Length - _writePosition + _readPosition
        : _writePosition < _readPosition
            ? _readPosition - _writePosition
            : _readPosition == 0 ? _buffer.Length : 0;
    public int DataSize => _writePosition > _readPosition
        ? _writePosition - _readPosition
        : _writePosition < _readPosition
            ? _writePosition + _buffer.Length - _readPosition
            : _writePosition == 0 ? 0 : _buffer.Length;
    public int ReadPosition { get => _readPosition; set => SetReadPosition(value); }
    public int WritePosition { get => _writePosition; set => SetWritePosition(value); }
    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => true;
    public override long Length => _buffer.Length;
    public override long Position { get => _readPosition; set => SetReadPosition(checked((int)value)); }
    public override void Flush() { }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset + count, buffer.Length);
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> destination)
    {
        var take = Math.Min(destination.Length, DataSize);
        CopyOut(destination[..take]);
        return take;
    }

    public int ReadBuffer(Span<byte> destination) => Read(destination);
    public void ReadExactlyBuffer(Span<byte> destination)
    {
        if (Read(destination) != destination.Length) throw new EndOfStreamException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset + count, buffer.Length);
        Write(buffer.AsSpan(offset, count));
    }

    public override void Write(ReadOnlySpan<byte> source)
    {
        var take = Math.Min(source.Length, CanWriteSize);
        CopyIn(source[..take]);
    }

    public int WriteBuffer(ReadOnlySpan<byte> source)
    {
        var before = _writePosition;
        Write(source);
        return _writePosition - before;
    }

    public void MarkReaderIndex() => _readerMark = _readPosition;
    public void RestoreReaderIndex()
    {
        if (_readerMark is int mark) _readPosition = mark;
    }

    public void MarkWriterIndex() => _writerMark = _writePosition;
    public void RestoreWriterIndex()
    {
        if (_writerMark is int mark) _writePosition = mark;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        switch (origin)
        {
            case SeekOrigin.Begin:
                SetReadPosition(offset > int.MaxValue ? int.MaxValue : offset < int.MinValue ? int.MinValue : (int)offset);
                break;
            case SeekOrigin.Current:
                _readPosition = checked(_readPosition + checked((int)offset));
                break;
            case SeekOrigin.End:
                // Delphi treats the offset as a distance backward from the
                // logical end; positive offsets are negated as well.
                var distance = Math.Abs(checked((int)offset));
                _readPosition = distance < _buffer.Length ? _buffer.Length - distance : 0;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(origin));
        }
        return _readPosition;
    }

    public void SetReadPosition(int value)
    {
        if (_buffer.Length == 0) { _readPosition = 0; return; }
        _readPosition = Math.Clamp(value, 0, _buffer.Length);
    }

    public void SetWritePosition(int value)
    {
        if (_buffer.Length == 0) { _writePosition = 0; return; }
        _writePosition = Math.Clamp(value, 0, _buffer.Length);
    }

    public override void SetLength(long value)
    {
        if (value < 0 || value > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(value));

        var newLength = (int)value;
        if (newLength == _buffer.Length) return;

        // Delphi SetSize grows or shrinks the block ring while retaining the
        // existing prefix. Its read/write positions are clamped when they
        // fall beyond the new end; a zero-sized ring resets both positions.
        Array.Resize(ref _buffer, newLength);
        if (newLength == 0)
        {
            _readPosition = 0;
            _writePosition = 0;
            _readerMark = null;
            _writerMark = null;
            return;
        }

        _readPosition = Math.Min(_readPosition, newLength);
        _writePosition = Math.Min(_writePosition, newLength);
        if (_readerMark is int readerMark && readerMark > newLength)
            _readerMark = newLength;
        if (_writerMark is int writerMark && writerMark > newLength)
            _writerMark = newLength;
    }
    protected override void Dispose(bool disposing) { base.Dispose(disposing); }

    private void CopyOut(Span<byte> destination)
    {
        var physicalRead = Physical(_readPosition);
        var first = Math.Min(destination.Length, _buffer.Length - physicalRead);
        _buffer.AsSpan(physicalRead, first).CopyTo(destination);
        if (first < destination.Length) _buffer.AsSpan(0, destination.Length - first).CopyTo(destination[first..]);
        _readPosition = checked(_readPosition + destination.Length);
    }

    private void CopyIn(ReadOnlySpan<byte> source)
    {
        var physicalWrite = Physical(_writePosition);
        var first = Math.Min(source.Length, _buffer.Length - physicalWrite);
        source[..first].CopyTo(_buffer.AsSpan(physicalWrite, first));
        if (first < source.Length) source[first..].CopyTo(_buffer.AsSpan(0, source.Length - first));
        _writePosition = checked(_writePosition + source.Length);
    }

    private int Physical(int position) => _buffer.Length == 0 ? 0 : position % _buffer.Length;
}
