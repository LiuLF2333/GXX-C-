using System.Collections;
using System.Diagnostics;
using System.Threading;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Managed equivalents of the synchronization types from M2Locker.pas.
/// Lock IDs are diagnostic labels, matching the Delphi call-site contract.
/// </summary>
public abstract class TM2ReadWriteLock : IDisposable
{
    private static readonly TimeSpan DiagnosticInterval = TimeSpan.FromSeconds(1);
    private readonly ReaderWriterLockSlim _lock = new(LockRecursionPolicy.SupportsRecursion);
    private readonly Action<string>? _diagnostic;
    private readonly bool _clearLockIdOnReadUnlock;
    private readonly bool _diagnoseReadTimeout;
    private int _lastLockId;
    private int _disposed;

    protected TM2ReadWriteLock(string name, Action<string>? diagnostic = null,
        bool clearLockIdOnReadUnlock = true, bool diagnoseReadTimeout = true)
    {
        Name = name ?? string.Empty;
        _diagnostic = diagnostic;
        _clearLockIdOnReadUnlock = clearLockIdOnReadUnlock;
        _diagnoseReadTimeout = diagnoseReadTimeout;
    }

    public string Name { get; }
    public int LastLockId => Volatile.Read(ref _lastLockId);
    public bool IsReadLockHeld => _lock.IsReadLockHeld;
    public bool IsWriteLockHeld => _lock.IsWriteLockHeld;

    public void LockR(int lockId) => Enter(read: true, lockId);
    public void LockW(int lockId) => Enter(read: false, lockId);

    public void UnLockR()
    {
        ThrowIfDisposed();
        // Delphi's BeginRead can time out and the wrapper still returns to its
        // caller.  Keep the corresponding unlock path fail-open as well: a
        // failed LockR must not turn the caller's unconditional UnLockR into
        // SynchronizationLockException.
        if (!_lock.IsReadLockHeld)
            return;
        _lock.ExitReadLock();
        if (_clearLockIdOnReadUnlock && !_lock.IsReadLockHeld && !_lock.IsWriteLockHeld)
            Volatile.Write(ref _lastLockId, 0);
    }

    public void UnLockW()
    {
        ThrowIfDisposed();
        if (!_lock.IsWriteLockHeld)
            return;
        _lock.ExitWriteLock();
        if (!_lock.IsReadLockHeld && !_lock.IsWriteLockHeld)
            Volatile.Write(ref _lastLockId, 0);
    }

    private void Enter(bool read, int lockId)
    {
        ThrowIfDisposed();
        bool entered = read
            ? _lock.TryEnterReadLock(DiagnosticInterval)
            : _lock.TryEnterWriteLock(DiagnosticInterval);
        if (entered)
        {
            Volatile.Write(ref _lastLockId, lockId);
            return;
        }

        // BeginRead/BeginWrite in M2Locker.pas make one one-second attempt and
        // return false on timeout; their wrappers then continue fail-open.
        if (!read || _diagnoseReadTimeout)
            _diagnostic?.Invoke($"发现死锁:{Name}; {LastLockId}, {lockId}");
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
            _lock.Dispose();
    }
}

/// <summary>Thread-safe-lock-enabled TList counterpart.</summary>
public sealed class TSafeList : ArrayList, IDisposable
{
    private readonly TM2ReadWriteLock _sync;

    public TSafeList(string name, Action<string>? diagnostic = null)
    {
        _sync = new NamedM2Lock(name, diagnostic);
    }

    public string Name => _sync.Name;
    public int LastLockId => _sync.LastLockId;
    public void LockR(int lockId) => _sync.LockR(lockId);
    public void UnLockR() => _sync.UnLockR();
    public void LockW(int lockId) => _sync.LockW(lockId);
    public void UnLockW() => _sync.UnLockW();
    public void Dispose()
    {
        _sync.Dispose();
        base.Clear();
    }

    private sealed class NamedM2Lock(string name, Action<string>? diagnostic)
        : TM2ReadWriteLock(name, diagnostic, clearLockIdOnReadUnlock: false, diagnoseReadTimeout: false);
}

/// <summary>
/// TStringList-like collection with the Delphi default case-insensitive
/// IndexOf behavior and the same explicit lock API as TSafeStringList.
/// </summary>
public sealed class TSafeStringList : IDisposable, IEnumerable<string>
{
    private readonly List<string> _items = new();
    private readonly TM2ReadWriteLock _sync;
    private bool _disposed;

    public TSafeStringList(string name, Action<string>? diagnostic = null)
    {
        _sync = new NamedM2Lock(name, diagnostic);
    }

    public string Name => _sync.Name;
    public int LastLockId => _sync.LastLockId;
    public int Count => _items.Count;
    public string this[int index] { get => _items[index]; set => _items[index] = value; }
    public void LockR(int lockId) => _sync.LockR(lockId);
    public void UnLockR() => _sync.UnLockR();
    public void LockW(int lockId) => _sync.LockW(lockId);
    public void UnLockW() => _sync.UnLockW();

    /// <summary>Adds a line and returns its index, as TStringList.Add does.</summary>
    public int Add(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _items.Add(value);
        return _items.Count - 1;
    }

    public void AddRange(IEnumerable<string> values) => _items.AddRange(values);
    public void Insert(int index, string value) => _items.Insert(index, value);
    public void Delete(int index) => _items.RemoveAt(index);
    public bool Remove(string value) => _items.Remove(value);
    public void Clear() => _items.Clear();
    public int IndexOf(string value) => _items.FindIndex(x => string.Equals(x, value, StringComparison.OrdinalIgnoreCase));
    public bool Contains(string value) => IndexOf(value) >= 0;
    public string Text => _items.Count == 0 ? string.Empty : string.Join("\r\n", _items) + "\r\n";
    public string[] ToArray() => _items.ToArray();
    public IEnumerator<string> GetEnumerator() => _items.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _sync.Dispose();
        _items.Clear();
    }

    private sealed class NamedM2Lock(string name, Action<string>? diagnostic) : TM2ReadWriteLock(name, diagnostic);
}

/// <summary>Named reader/writer critical section used throughout M2Engine.</summary>
public sealed class TM2CriticalSection : TM2ReadWriteLock
{
    public TM2CriticalSection(string name, Action<string>? diagnostic = null) : base(name, diagnostic) { }
}

/// <summary>
/// Atomic helpers matching the public conditional functions in M2Locker.pas.
/// The packed state reserves bit 0 for a writer and increments readers by 2.
/// </summary>
public static class M2Locker
{
    private const int WriterBit = 1;
    private const int ReaderIncrement = 2;
    private const int PackedMask = unchecked((int)0xFFFFFFFC);

    public static bool SpinLock(ref int target, string lockName, TimeSpan? timeout = null)
        => SpinCompareExchange(ref target, WriterBit, 0, timeout ?? TimeSpan.FromSeconds(3));

    public static bool SpinUnLock(ref int target, string lockName, TimeSpan? timeout = null)
        => SpinCompareExchange(ref target, 0, WriterBit, timeout ?? TimeSpan.FromSeconds(3));

    public static bool BeginRead(ref int target, TimeSpan? timeout = null)
    {
        var wait = timeout ?? TimeSpan.FromSeconds(1);
        var started = Stopwatch.GetTimestamp();
        while (true)
        {
            var current = Volatile.Read(ref target) & PackedMask;
            if (Stopwatch.GetElapsedTime(started) >= wait) return false;
            if (Interlocked.CompareExchange(ref target, unchecked(current + ReaderIncrement), current) == current)
                return true;
            Thread.Yield();
        }
    }

    public static void EndRead(ref int target) => Interlocked.Add(ref target, -ReaderIncrement);

    public static bool BeginWrite(ref int target, TimeSpan? timeout = null)
    {
        var wait = timeout ?? TimeSpan.FromSeconds(1);
        var started = Stopwatch.GetTimestamp();
        while (true)
        {
            var current = Volatile.Read(ref target) & PackedMask;
            if (Stopwatch.GetElapsedTime(started) >= wait)
            {
                started = Stopwatch.GetTimestamp();
                while (true)
                {
                    if (Stopwatch.GetElapsedTime(started) >= wait) return false;
                    if (Volatile.Read(ref target) == WriterBit) return false;
                    Thread.Yield();
                }
            }
            if (Interlocked.CompareExchange(ref target, unchecked(current + WriterBit), current) == current)
                break;
            Thread.Yield();
        }
        return true;
    }

    public static void EndWrite(ref int target) => Volatile.Write(ref target, 0);

    private static bool SpinCompareExchange(ref int target, int value, int comparand, TimeSpan timeout)
    {
        var started = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(started) < timeout)
        {
            if (Interlocked.CompareExchange(ref target, value, comparand) == comparand)
                return true;
            Thread.Yield();
        }
        return false;
    }
}
