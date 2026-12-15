using System.Runtime.CompilerServices;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

/// <summary>Operation kind stored in an overlapped IO buffer.</summary>
public enum IoDataType
{
    None = 0,
    Connect = 1,
    Receive = 2,
    Send = 3,
    Close = 4,
    ZeroByteRead = 5,
    ZeroReadCompleted = 6
}

/// <summary>
/// Managed buffer equivalent of the Delphi POVERLAPPEDEx. The byte array owns the payload;
/// Completion metadata is cleared when the buffer is rented and returned, while payload bytes
/// intentionally remain untouched, matching AllocMem/FillChar usage in the source.
/// </summary>
public sealed class TOverlappedEx
{
    internal TOverlappedEx(int capacity, int bucket, bool clientReceiveBuffer)
    {
        AllocSize = capacity;
        Bucket = bucket;
        IsClientReceiveBuffer = clientReceiveBuffer;
        DataBuffer = new byte[capacity];
        ResetForPool();
    }

    public int AllocSize { get; }
    public byte[] DataBuffer { get; }
    public int DataLength { get; set; }
    public IoDataType IoType { get; set; }
    public int Bucket { get; }
    public bool IsClientReceiveBuffer { get; }
    public bool IsAlive { get; internal set; } = true;

    /// <summary>Monotonically increments on every checkout to make reuse observable in diagnostics.</summary>
    public long RentGeneration { get; internal set; }

    internal void ResetForPool()
    {
        DataLength = AllocSize;
        IoType = IoDataType.None;
    }
}

/// <summary>Runtime tunables that correspond to IocpCommon's two global pool constants.</summary>
public sealed class IODataPoolOptions
{
    /// <summary>Maximum ordinary buffer size in KiB; the Delphi default is 5.</summary>
    public int MaxBufferSizeKilobytes { get; init; } = 5;

    /// <summary>Initial and retained idle count per ordinary 128-byte bucket; Delphi default 1024.</summary>
    public int PreallocatedPerBucket { get; init; } = 1024;

    /// <summary>The dedicated client receive buffer size; Delphi's UseIocpClient build uses 1 MiB.</summary>
    public int ClientReceiveBufferSize { get; init; } = 1 << 20;

    /// <summary>Initial and retained idle count of dedicated client receive buffers; Delphi uses 60.</summary>
    public int ClientReceiveBufferCount { get; init; } = 60;

    /// <summary>Approximate native OVERLAPPEDEx descriptor bytes used by the source memory counter.</summary>
    public int DescriptorAccountingBytes { get; init; } = IntPtr.Size == 8 ? 56 : 36;

    /// <summary>When the accounted allocation reaches this value, GiveBack trims one random free bucket.</summary>
    public long TrimThresholdBytes { get; init; } = 500L << 20;
}

/// <summary>
/// Managed allocator port of RunGate-NewIOCP2/common/IODataPool.pas.
/// Ordinary requests are rounded upward to 128-byte buckets. Each bucket is prefilled and
/// retains at most its configured idle count; the 1 MiB client-receive buffer has a separate pool.
/// </summary>
/// <remarks>
/// The Delphi version returned raw Win32 pointers. This port returns stable managed buffer objects
/// and deliberately rejects foreign, duplicate, and stale returns instead of corrupting pool counts.
/// Use <see cref="IODataPoolOptions"/> to use the source defaults or small deterministic pools in tests.
/// </remarks>
public sealed class TIODataPool : IDisposable
{
    public const int BucketQuantum = 128;
    private const int MaxServerBufferKilobytesDefault = 5;
    private static readonly Lazy<TIODataPool> Shared = new(() => new TIODataPool());
    private readonly object _gate = new();
    private readonly IODataPoolOptions _options;
    private readonly List<TOverlappedEx>[] _allByBucket;
    private readonly List<TOverlappedEx>[] _idleByBucket;
    private readonly List<TOverlappedEx> _allClientBuffers = new();
    private readonly List<TOverlappedEx> _idleClientBuffers = new();
    private readonly HashSet<TOverlappedEx> _active = new(ReferenceEqualityComparer.Instance);
    private long _allocatedBytes;
    private long _maxAllocatedBytes;
    private int _allocatedCount;
    private int _inUseCount;
    private int _maxInUseCount;
    private bool _disposed;

    public TIODataPool() : this(new IODataPoolOptions()) { }

    public TIODataPool(IODataPoolOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        if (options.MaxBufferSizeKilobytes < 0)
            throw new ArgumentOutOfRangeException(nameof(options.MaxBufferSizeKilobytes));
        if (options.PreallocatedPerBucket < 0)
            throw new ArgumentOutOfRangeException(nameof(options.PreallocatedPerBucket));
        if (options.ClientReceiveBufferSize < 0)
            throw new ArgumentOutOfRangeException(nameof(options.ClientReceiveBufferSize));
        if (options.ClientReceiveBufferCount < 0)
            throw new ArgumentOutOfRangeException(nameof(options.ClientReceiveBufferCount));
        if (options.DescriptorAccountingBytes < 0 || options.TrimThresholdBytes < 0)
            throw new ArgumentOutOfRangeException(nameof(options));

        int maxBytes = checked(options.MaxBufferSizeKilobytes * 1024);
        int bucketCount = (maxBytes / BucketQuantum) + 1;
        _allByBucket = new List<TOverlappedEx>[bucketCount];
        _idleByBucket = new List<TOverlappedEx>[bucketCount];
        for (int bucket = 0; bucket < bucketCount; bucket++)
        {
            _allByBucket[bucket] = new List<TOverlappedEx>(options.PreallocatedPerBucket);
            _idleByBucket[bucket] = new List<TOverlappedEx>(options.PreallocatedPerBucket);
            for (int i = 0; i < options.PreallocatedPerBucket; i++)
            {
                TOverlappedEx buffer = CreateBuffer(bucket * BucketQuantum, bucket, clientReceiveBuffer: false);
                _allByBucket[bucket].Add(buffer);
                _idleByBucket[bucket].Add(buffer);
            }
        }

        // Source quirk: after creating the dedicated 1 MiB pool, the Pascal constructor assigns
        // FAllocCount from the ordinary bucket table only. Its Count metric therefore excludes
        // these initial client buffers even though AllocMemSize includes them.
        _allocatedCount = bucketCount * options.PreallocatedPerBucket;

        for (int i = 0; i < options.ClientReceiveBufferCount; i++)
        {
            TOverlappedEx buffer = CreateBuffer(options.ClientReceiveBufferSize, -1, clientReceiveBuffer: true);
            _allClientBuffers.Add(buffer);
            _idleClientBuffers.Add(buffer);
        }
        _maxAllocatedBytes = _allocatedBytes;
    }

    public static TIODataPool Instance => Shared.Value;
    public int Count { get { lock (_gate) return _allocatedCount; } }
    public int UseCount { get { lock (_gate) return _inUseCount; } }
    public int NoUseCount { get { lock (_gate) return _allocatedCount - _inUseCount; } }
    public long AllocMemSize { get { lock (_gate) return _allocatedBytes; } }
    public long MaxAllocMemSize { get { lock (_gate) return _maxAllocatedBytes; } }
    public int MaxUseCount { get { lock (_gate) return _maxInUseCount; } }
    public int BucketCount => _allByBucket.Length;

    /// <summary>
    /// Rents a zeroed descriptor with a reusable payload buffer. Payload bytes themselves are not
    /// cleared on reuse, as in the Delphi source; callers should overwrite the portion they send.
    /// </summary>
    public TOverlappedEx GetNewIOData(int maxSize)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            if (maxSize < 0) throw new ArgumentOutOfRangeException(nameof(maxSize));

            TOverlappedEx buffer;
            if (_options.ClientReceiveBufferSize > 0 && maxSize == _options.ClientReceiveBufferSize)
            {
                if (_idleClientBuffers.Count > 0)
                {
                    buffer = _idleClientBuffers[0];
                    _idleClientBuffers.RemoveAt(0);
                }
                else
                {
                    buffer = CreateBuffer(_options.ClientReceiveBufferSize, -1, clientReceiveBuffer: true);
                    _allClientBuffers.Add(buffer);
                    _allocatedCount++;
                }
            }
            else
            {
                int bucket = maxSize == 0 ? 0 : (int)(((long)maxSize + BucketQuantum - 1) / BucketQuantum);
                if (bucket >= _allByBucket.Length)
                    throw new InvalidOperationException("GetNewIOData Size error");

                if (_idleByBucket[bucket].Count > 0)
                {
                    buffer = _idleByBucket[bucket][0];
                    _idleByBucket[bucket].RemoveAt(0);
                }
                else
                {
                    buffer = CreateBuffer(bucket * BucketQuantum, bucket, clientReceiveBuffer: false);
                    _allByBucket[bucket].Add(buffer);
                    _allocatedCount++;
                }
            }

            buffer.ResetForPool();
            buffer.RentGeneration++;
            _active.Add(buffer);
            _inUseCount++;
            if (_inUseCount > _maxInUseCount) _maxInUseCount = _inUseCount;
            return buffer;
        }
    }

    /// <summary>Returns a rented buffer, or false when it does not belong to this pool or is already idle.</summary>
    public bool GiveBackIOData(TOverlappedEx? ioData)
    {
        if (ioData is null) return false;
        lock (_gate)
        {
            if (_disposed || !ioData.IsAlive || !_active.Remove(ioData)) return false;
            if (ioData.IsClientReceiveBuffer)
            {
                _inUseCount--;
                if (_idleClientBuffers.Count >= _options.ClientReceiveBufferCount)
                    FreeBuffer(ioData, _allClientBuffers);
                else
                {
                    ioData.ResetForPool();
                    _idleClientBuffers.Add(ioData);
                }
                return true;
            }

            if (ioData.Bucket < 0 || ioData.Bucket >= _idleByBucket.Length)
            {
                // Defensive guard for a corrupted object; do not alter pool counters.
                _active.Add(ioData);
                return false;
            }

            if (_allocatedBytes >= _options.TrimThresholdBytes)
                TrimOneRandomIdleBucket();

            _inUseCount--;
            List<TOverlappedEx> idle = _idleByBucket[ioData.Bucket];
            if (idle.Count >= _options.PreallocatedPerBucket)
                FreeBuffer(ioData, _allByBucket[ioData.Bucket]);
            else
            {
                ioData.ResetForPool();
                idle.Add(ioData);
            }
            return true;
        }
    }

    /// <summary>Frees every descriptor and payload, including currently rented entries, as Delphi Clear does.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            if (_disposed && _allocatedCount == 0) return;
            foreach (TOverlappedEx buffer in _allByBucket.SelectMany(static list => list).Concat(_allClientBuffers))
                buffer.IsAlive = false;
            foreach (List<TOverlappedEx> list in _allByBucket) list.Clear();
            foreach (List<TOverlappedEx> list in _idleByBucket) list.Clear();
            _allClientBuffers.Clear();
            _idleClientBuffers.Clear();
            _active.Clear();
            _allocatedBytes = 0;
            _maxAllocatedBytes = 0;
            _allocatedCount = 0;
            _inUseCount = 0;
            _maxInUseCount = 0;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            Clear();
            _disposed = true;
        }
        GC.SuppressFinalize(this);
    }

    private TOverlappedEx CreateBuffer(int capacity, int bucket, bool clientReceiveBuffer)
    {
        var buffer = new TOverlappedEx(capacity, bucket, clientReceiveBuffer);
        _allocatedBytes = checked(_allocatedBytes + _options.DescriptorAccountingBytes + capacity);
        if (_allocatedBytes > _maxAllocatedBytes) _maxAllocatedBytes = _allocatedBytes;
        return buffer;
    }

    private void FreeBuffer(TOverlappedEx buffer, List<TOverlappedEx> owner)
    {
        owner.Remove(buffer);
        if (buffer.IsClientReceiveBuffer)
            _idleClientBuffers.Remove(buffer);
        else if ((uint)buffer.Bucket < (uint)_idleByBucket.Length)
            _idleByBucket[buffer.Bucket].Remove(buffer);
        buffer.IsAlive = false;
        _allocatedCount--;
        _allocatedBytes -= _options.DescriptorAccountingBytes + buffer.AllocSize;
    }

    private void TrimOneRandomIdleBucket()
    {
        // Delphi Random(High(FNoUseIODataLists)) returns 0..High-1, excluding the last bucket.
        // With a single bucket Delphi evaluates Random(0) to zero, so that sole bucket is
        // still eligible for trimming. Keep the range non-zero to preserve that edge case.
        int selectorRange = Math.Max(1, _idleByBucket.Length - 1);
        int bucket = Random.Shared.Next(selectorRange);
        List<TOverlappedEx> idle = _idleByBucket[bucket];
        List<TOverlappedEx> all = _allByBucket[bucket];
        foreach (TOverlappedEx buffer in idle.ToArray())
        {
            all.Remove(buffer);
            buffer.IsAlive = false;
            _allocatedCount--;
            _allocatedBytes -= _options.DescriptorAccountingBytes + buffer.AllocSize;
        }
        idle.Clear();
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(TIODataPool));
    }
}
