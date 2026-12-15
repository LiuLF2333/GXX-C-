using System.Threading;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>
/// Managed equivalent of LoginGate/SyncObj.pas. The Delphi unit wraps a Win32
/// TRTLCriticalSection and exposes only Lock/Unlock. Monitor is the closest
/// managed equivalent: it is recursive for the owning thread and blocks other
/// threads until the critical section is released. No event or mutex API was
/// present in the source unit, so none is invented here.
/// </summary>
public class TSyncObj : IDisposable
{
    private readonly object _criticalSection = new();
    private int _disposed;

    public void Lock()
    {
        ThrowIfDisposed();
        Monitor.Enter(_criticalSection);
    }

    public void Unlock()
    {
        ThrowIfDisposed();
        try
        {
            Monitor.Exit(_criticalSection);
        }
        catch (SynchronizationLockException ex)
        {
            // Win32 LeaveCriticalSection on a non-owner is undefined; exposing
            // the managed equivalent as a clear exception is safer and visible.
            throw new InvalidOperationException("The current thread does not own this synchronization object.", ex);
        }
    }

    /// <summary>Alias retained for callers using .NET naming conventions.</summary>
    public void Dispose()
    {
        Interlocked.Exchange(ref _disposed, 1);
        GC.SuppressFinalize(this);
    }

    protected void ThrowIfDisposed()
    {
        if (Volatile.Read(ref _disposed) != 0)
            throw new ObjectDisposedException(GetType().Name);
    }
}
