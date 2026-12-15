using System;
using System.Threading;

namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>
/// Managed equivalent of SelGate/SyncObj.pas. The Delphi type is a thin
/// TRTLCriticalSection wrapper. Monitor provides the same recursive,
/// thread-affine exclusive lock semantics; it is not a process-wide named
/// mutex or an event.
/// </summary>
public sealed class TSyncObj : IDisposable
{
    private readonly object _criticalSection = new();
    private readonly object _lifecycleGate = new();
    private bool _disposed;
    private int _pendingLockCalls;
    private int _heldLockCalls;

    /// <summary>Enters the recursive critical section and blocks other threads.</summary>
    public void Lock()
    {
        lock (_lifecycleGate)
        {
            ThrowIfDisposed();
            _pendingLockCalls++;
        }

        try
        {
            Monitor.Enter(_criticalSection);
        }
        catch
        {
            lock (_lifecycleGate) _pendingLockCalls--;
            throw;
        }

        lock (_lifecycleGate)
        {
            _pendingLockCalls--;
            _heldLockCalls++;
        }
    }

    /// <summary>Leaves one recursion level of the critical section.</summary>
    public void Unlock()
    {
        try
        {
            Monitor.Exit(_criticalSection);
        }
        catch (SynchronizationLockException ex)
        {
            // LeaveCriticalSection from a non-owning thread is undefined in
            // Win32. Surface the corresponding managed ownership error clearly.
            throw new InvalidOperationException(
                "The current thread does not own this synchronization object.", ex);
        }

        lock (_lifecycleGate)
        {
            if (_heldLockCalls <= 0)
                throw new InvalidOperationException("Synchronization ownership accounting is invalid.");
            _heldLockCalls--;
        }
    }

    /// <summary>
    /// Releases the wrapper. A Win32 critical section cannot be safely deleted
    /// while another call is waiting or any thread owns it, so managed callers
    /// get an explicit error for that undefined source scenario.
    /// </summary>
    public void Dispose()
    {
        lock (_lifecycleGate)
        {
            if (_disposed) return;
            if (_pendingLockCalls != 0 || _heldLockCalls != 0)
                throw new InvalidOperationException(
                    "A synchronization object cannot be disposed while locked or while a thread is waiting to lock it.");
            _disposed = true;
        }
        GC.SuppressFinalize(this);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(TSyncObj));
    }
}
