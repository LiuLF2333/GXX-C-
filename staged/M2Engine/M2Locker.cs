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
    private readonly Action<string>? _diagnostic;
    private readonly bool _clearLockIdOnReadUnlock;
    private readonly bool _diagnoseReadTimeout;
    private int _state;
    private int _lastLockId;
    private int _activeOperations;
    private int _disposed;
    private int _disposeCompleted;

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
    public bool IsReadLockHeld => (PackedState >> 1) != 0;
    public bool IsWriteLockHeld => (PackedState & 1) != 0;
    internal int PackedState => Volatile.Read(ref _state);
    internal int ActiveOperationCount => Volatile.Read(ref _activeOperations);

    public void LockR(int lockId) => Enter(read: true, lockId);
    public void LockW(int lockId) => Enter(read: false, lockId);

    public void UnLockR()
    {
        EnterOperation();
        try
        {
            // Delphi calls EndRead unconditionally, including after a timed-out
            // LockR. Preserve that packed-state behavior for differential callers.
            M2Locker.EndRead(ref _state);
            if (_clearLockIdOnReadUnlock)
                Volatile.Write(ref _lastLockId, 0);
        }
        finally
        {
            ExitOperation();
        }
    }

    public void UnLockW()
    {
        EnterOperation();
        try
        {
            M2Locker.EndWrite(ref _state);
            Volatile.Write(ref _lastLockId, 0);
        }
        finally
        {
            ExitOperation();
        }
    }

    private void Enter(bool read, int lockId)
    {
        bool entered;
        EnterOperation();
        try
        {
            entered = read
                ? M2Locker.BeginRead(ref _state, DiagnosticInterval)
                : M2Locker.BeginWrite(ref _state, DiagnosticInterval);
            if (entered)
                Volatile.Write(ref _lastLockId, lockId);
        }
        finally
        {
            ExitOperation();
        }

        if (entered)
            return;

        // The wrappers continue fail-open after a one-second timeout. These
        // three call-site types differ in whether read timeouts are diagnosed.
        if (!read || _diagnoseReadTimeout)
            _diagnostic?.Invoke($"发现死锁:{Name}; {LastLockId}, {lockId}");
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
    }

    private void EnterOperation()
    {
        ThrowIfDisposed();
        Interlocked.Increment(ref _activeOperations);
        if (Volatile.Read(ref _disposed) == 0)
            return;

        Interlocked.Decrement(ref _activeOperations);
        throw new ObjectDisposedException(GetType().FullName);
    }

    private void ExitOperation() => Interlocked.Decrement(ref _activeOperations);

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            var spin = new SpinWait();
            while (Volatile.Read(ref _disposeCompleted) == 0)
                spin.SpinOnce();
            return;
        }

        var wait = new SpinWait();
        while (Volatile.Read(ref _activeOperations) != 0)
            wait.SpinOnce();

        // Delphi's destructor resets the packed lock field. In the managed
        // wrapper Dispose is idempotent and drains in-flight lock operations
        // before clearing state; later Lock/UnLock calls throw.
        Volatile.Write(ref _state, 0);
        Volatile.Write(ref _disposeCompleted, 1);
    }
}

/// <summary>Thread-safe-lock-enabled TList counterpart.</summary>
public sealed class TSafeList : ArrayList, IDisposable
{
    private readonly TM2ReadWriteLock _sync;
    private int _disposed;
    private int _disposeCompleted;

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
    internal int PackedState => _sync.PackedState;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            var spin = new SpinWait();
            while (Volatile.Read(ref _disposeCompleted) == 0)
                spin.SpinOnce();
            return;
        }

        try
        {
            _sync.Dispose();
            base.Clear();
        }
        finally
        {
            Volatile.Write(ref _disposeCompleted, 1);
        }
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
    private int _disposed;
    private int _disposeCompleted;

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
    internal int PackedState => _sync.PackedState;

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
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            var spin = new SpinWait();
            while (Volatile.Read(ref _disposeCompleted) == 0)
                spin.SpinOnce();
            return;
        }

        try
        {
            _sync.Dispose();
            _items.Clear();
        }
        finally
        {
            Volatile.Write(ref _disposeCompleted, 1);
        }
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
        while (true)
        {
            if (Interlocked.CompareExchange(ref target, value, comparand) == comparand)
                return true;
            Thread.Yield();
            if (Stopwatch.GetElapsedTime(started) >= timeout)
                return false;
        }
    }
}
