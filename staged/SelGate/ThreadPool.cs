using System.Diagnostics;

namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>
/// Constants retained from the Windows thread-pool API used by the Delphi unit.
/// The user-defined TThreadPool/TWorkQueue/APCThreadPool implementation in
/// ThreadPool.pas is inside a Delphi comment block; only TBaseThread and WaitFor
/// are active there.
/// </summary>
public static class ThreadPoolConstants
{
    public const uint WT_EXECUTEDEFAULT = 0x00000000;
    public const uint WT_EXECUTEINIOTHREAD = 0x00000001;
    public const uint WT_EXECUTEINUITHREAD = 0x00000002;
    public const uint WT_EXECUTEINWAITTHREAD = 0x00000004;
    public const uint WT_EXECUTEONLYONCE = 0x00000008;
    public const uint WT_EXECUTELONGFUNCTION = 0x00000010;
    public const uint WT_EXECUTEINTIMERTHREAD = 0x00000020;
    public const uint WT_EXECUTEINPERSISTENTIOTHREAD = 0x00000040;
    public const uint WT_EXECUTEINPERSISTENTTHREAD = 0x00000080;
    public const uint WT_EXECUTEINLONGTHREAD = 0x00000010;
    public const uint WT_EXECUTEDELETEWAIT = 0x00000008;
    public const int MAX_THREAD_COUNT = 6;
    public const int MAX_THREAD_MAX = 256;
    public const int THREAD_EXIT_RESULT = 0;
    public const int THREAD_WAIT_TIME = 4000;
    public const int THREAD_TIME_OUT = 4000;
    public const int MAX_QUEUE_WORK_COUNT = 1024;
}

/// <summary>Delphi IBaseThread counterpart. Implement the long-running work loop here.</summary>
public interface IBaseThread
{
    void CloseThread();
    void BaseThreadRun(ref bool terminated);
}

public enum TBThreadPriority
{
    bpIdle,
    bpLowest,
    bpLower,
    bpNormal,
    bpHigher,
    bpHighest,
    bpTimeCritical
}

public sealed class EBaseThread : Exception
{
    public EBaseThread(string message) : base(message) { }
    public EBaseThread(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>
/// Optional UI-thread message pump used when the source's WaitFor is called from
/// the process main thread. Implementations can dispatch only the messages needed
/// by their WinForms/WPF host while waiting for the worker.
/// </summary>
public interface IThreadWaitMessagePump
{
    void WaitAndPump(Thread thread, int timeoutMilliseconds);
}

/// <summary>
/// Managed port of the active TBaseThread implementation in SelGate/ThreadPool.pas.
/// The queue-backed TThreadPool APIs in that source are commented out and are not
/// presented as active behavior by this port.
/// The legacy suspended thread is created only after the derived object is fully
/// initialized: call AfterConstruction() at the end of a derived constructor when
/// the Delphi Create(Start=True) behavior is wanted. Calling Start() is the direct
/// managed alternative. This avoids running a virtual method from a C# base ctor.
/// </summary>
public class TBaseThread : IDisposable
{
    private readonly object _lifecycleLock = new();
    private readonly IBaseThread? _interfaceThread;
    private readonly bool _startRequested;
    private Thread? _thread;
    private int _terminated;
    private int _exited;
    private int _started;
    private int _suspended = 1;
    private int _disposed;
    private TBThreadPriority _priority = TBThreadPriority.bpNormal;

    public TBaseThread(bool start = true)
        : this(interfaceThread: null, start)
    {
    }

    public TBaseThread(IBaseThread? interfaceThread, bool start = true)
    {
        _interfaceThread = interfaceThread;
        _startRequested = start;
        ThreadType = GetType().Name;
        // Preserve Delphi's CREATE_SUSPENDED construction sequence. The thread
        // object exists now, but AfterConstruction/Start launches it after the
        // derived constructor has initialized its fields.
        _thread = new Thread(ThreadEntry)
        {
            IsBackground = true,
            Name = ThreadType,
            Priority = ToSystemPriority(_priority)
        };
    }

    /// <summary>Human-readable source-compatible thread name used in diagnostics.</summary>
    public string ThreadType { get; set; }

    public bool Terminated => Volatile.Read(ref _terminated) != 0;
    public bool Exited => Volatile.Read(ref _exited) != 0;
    public bool Suspended => Volatile.Read(ref _suspended) != 0;
    public Thread? Handle => _thread;

    public TBThreadPriority Priority
    {
        get => _priority;
        set
        {
            lock (_lifecycleLock)
            {
                _priority = value;
                if (_thread is { IsAlive: false } thread)
                    thread.Priority = ToSystemPriority(value);
                else if (_thread is { IsAlive: true } running)
                {
                    try { running.Priority = ToSystemPriority(value); }
                    catch (Exception ex) when (ex is ThreadStateException or PlatformNotSupportedException)
                    {
                        throw new EBaseThread("Setting thread priority failed.", ex);
                    }
                }
            }
        }
    }

    /// <summary>Starts automatically when the source constructor's Start argument was true.</summary>
    public void AfterConstruction()
    {
        if (_startRequested) Start();
    }

    /// <summary>Starts the worker once. A stopped worker cannot be restarted.</summary>
    public void Start()
    {
        lock (_lifecycleLock)
        {
            ThrowIfDisposed();
            if (Interlocked.CompareExchange(ref _started, 1, 0) != 0)
            {
                if (Exited || _thread is null)
                    throw new EBaseThread("The thread has already exited and cannot be restarted.");
                return;
            }

            Thread thread = _thread ?? throw new EBaseThread("The thread handle is no longer available.");
            try
            {
                thread.Priority = ToSystemPriority(_priority);
                thread.Start();
                Volatile.Write(ref _suspended, 0);
            }
            catch (Exception ex)
            {
                Interlocked.Exchange(ref _started, 0);
                throw new EBaseThread("Starting thread failed.", ex);
            }
        }
    }

    /// <summary>
    /// Arbitrary suspension of a running OS thread is unsafe and has no supported
    /// managed equivalent. A not-yet-started thread can remain suspended simply by
    /// not calling Start/AfterConstruction; running work should use cooperative gates.
    /// </summary>
    public void Suspend()
    {
        if (Volatile.Read(ref _started) == 0)
        {
            Volatile.Write(ref _suspended, 1);
            return;
        }
        throw new PlatformNotSupportedException("Suspending an arbitrary running thread is unsupported; use cooperative cancellation/pause in the worker loop.");
    }

    public void Terminate() => Interlocked.Exchange(ref _terminated, 1);

    /// <summary>Signals the worker's source-specific shutdown path without force-killing it.</summary>
    public virtual void Stop()
    {
        Terminate();
        try
        {
            if (_interfaceThread is not null) _interfaceThread.CloseThread();
            else CloseThread();
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"Thread close callback failed [{ThreadType}]: {ex}");
        }
    }

    /// <summary>Waits for worker completion. Timeout never terminates the worker.</summary>
    public bool Join(int timeoutMilliseconds = ThreadPoolConstants.THREAD_TIME_OUT,
        IThreadWaitMessagePump? messagePump = null)
    {
        Thread? thread = _thread;
        if (thread is null || !thread.IsAlive) return true;
        if (timeoutMilliseconds < Timeout.Infinite)
            throw new ArgumentOutOfRangeException(nameof(timeoutMilliseconds));

        if (ReferenceEquals(Thread.CurrentThread, thread))
            throw new EBaseThread("A thread cannot wait for itself.");

        if (messagePump is not null)
            messagePump.WaitAndPump(thread, timeoutMilliseconds);
        else if (timeoutMilliseconds == Timeout.Infinite)
            thread.Join();
        else
            thread.Join(timeoutMilliseconds);

        return !thread.IsAlive;
    }

    protected virtual void Run()
    {
        if (_interfaceThread is null) return;
        bool terminated = Terminated;
        _interfaceThread.BaseThreadRun(ref terminated);
        if (terminated) Terminate();
    }

    protected virtual void CloseThread() { }

    protected virtual void CleanupThread() { }

    private void ThreadEntry()
    {
        try
        {
            Run();
        }
        catch (Exception ex)
        {
            // BeginThread exceptions were process-fatal in older Delphi builds;
            // the source now catches and reports them so one worker cannot crash the service.
            Trace.WriteLine($"Worker exception [{ThreadType}]: {ex}");
        }
        finally
        {
            try { CleanupThread(); }
            catch (Exception ex) { Trace.WriteLine($"Worker cleanup exception [{ThreadType}]: {ex}"); }
            Volatile.Write(ref _exited, 1);
        }
    }

    private static ThreadPriority ToSystemPriority(TBThreadPriority priority) => priority switch
    {
        TBThreadPriority.bpIdle => ThreadPriority.Lowest,
        TBThreadPriority.bpLowest => ThreadPriority.Lowest,
        TBThreadPriority.bpLower => ThreadPriority.BelowNormal,
        TBThreadPriority.bpNormal => ThreadPriority.Normal,
        TBThreadPriority.bpHigher => ThreadPriority.AboveNormal,
        TBThreadPriority.bpHighest => ThreadPriority.Highest,
        TBThreadPriority.bpTimeCritical => ThreadPriority.Highest,
        _ => ThreadPriority.Normal
    };

    private void ThrowIfDisposed()
    {
        if (Volatile.Read(ref _disposed) != 0)
            throw new ObjectDisposedException(nameof(TBaseThread));
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        Thread? thread = _thread;
        if (thread is null) return;

        if (!Exited)
        {
            Stop();
            if (Volatile.Read(ref _started) != 0 && !ReferenceEquals(Thread.CurrentThread, thread))
                Join(ThreadPoolConstants.THREAD_TIME_OUT);
        }
        _thread = null;
    }
}

public static class ThreadWait
{
    /// <summary>
    /// Managed counterpart to WaitFor(var hThread,...). It waits without killing
    /// a timed-out worker and clears the caller's tracking reference, matching the
    /// Delphi handle-close behavior at the API boundary.
    /// </summary>
    public static bool WaitFor(ref Thread? thread, int waitMilliseconds,
        IThreadWaitMessagePump? messagePump = null)
    {
        Thread? current = thread;
        if (current is null)
        {
            thread = null;
            return true;
        }
        if (ReferenceEquals(Thread.CurrentThread, current))
            throw new EBaseThread("A thread cannot wait for itself.");
        if (waitMilliseconds < Timeout.Infinite)
            throw new ArgumentOutOfRangeException(nameof(waitMilliseconds));

        if (current.IsAlive)
        {
            if (messagePump is not null) messagePump.WaitAndPump(current, waitMilliseconds);
            else if (waitMilliseconds == Timeout.Infinite) current.Join();
            else current.Join(waitMilliseconds);
        }
        bool finished = !current.IsAlive;
        thread = null;
        return finished;
    }
}

