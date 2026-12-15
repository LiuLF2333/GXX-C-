using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>Managed equivalent of the active TBaseThread interface contract.</summary>
public interface IBaseThread
{
    void CloseThread();
    void BaseThreadRun(ref bool terminated);
}

public enum TBaseThreadPriority
{
    Idle,
    Lowest,
    Lower,
    Normal,
    Higher,
    Highest,
    TimeCritical
}

public sealed class EBaseThread : InvalidOperationException
{
    public EBaseThread(string message) : base(message) { }
    public EBaseThread(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>
/// Managed port of the active TBaseThread implementation from LoginGate/ThreadPool.pas.
///
/// This Delphi file's TThreadPool/TPoolThread and TAPCThreadPool declarations and
/// implementations are commented out, so this port focuses on TBaseThread and its
/// IBaseThread callback. A dedicated managed Thread replaces BeginThread. Initial
/// suspension is preserved; later Suspend is cooperative (managed code cannot safely
/// suspend an arbitrary thread at an instruction boundary). Derived Run loops can call
/// CheckSuspend at safe points. CloseThread must release the resources that unblock Run.
/// </summary>
public class TBaseThread : IDisposable
{
    public const int ThreadWaitTime = 4000;

    private readonly object _stateLock = new();
    private readonly ManualResetEventSlim _runGate = new(initialState: false);
    private readonly ManualResetEventSlim _finished = new(initialState: false);
    private readonly IBaseThread? _interfaceThread;
    private Thread? _thread;
    private bool _started;
    private bool _disposed;
    private int _terminated;
    private int _exited;
    private int _suspended = 1;
    private uint _nativeThreadId;
    private TBaseThreadPriority _priority = TBaseThreadPriority.Normal;
    private ExceptionDispatchInfo? _unhandledException;

    public TBaseThread(bool start = true)
    {
        _interfaceThread = null;
        ThreadType = GetType().Name;
        if (start) Start();
    }

    public TBaseThread(IBaseThread interfaceThread, bool start = true)
    {
        _interfaceThread = interfaceThread ?? throw new ArgumentNullException(nameof(interfaceThread));
        ThreadType = GetType().Name;
        if (start)
            Start();
    }

    public string ThreadType { get; protected set; }
    public bool Terminated => Volatile.Read(ref _terminated) != 0;
    public bool Exited => Volatile.Read(ref _exited) != 0;
    public bool Suspended => Volatile.Read(ref _suspended) != 0;
    public bool CleanupTimedOut { get; private set; }
    public Exception? UnhandledException => _unhandledException?.SourceException;

    /// <summary>The managed thread object, replacing the non-owning Win32 HANDLE.</summary>
    public Thread? Handle
    {
        get { lock (_stateLock) return _thread; }
    }

    public TBaseThreadPriority Priority
    {
        get
        {
            uint threadId = Volatile.Read(ref _nativeThreadId);
            if (!OperatingSystem.IsWindows() || threadId == 0)
                return _priority;

            int nativePriority = NativeThreadPriority.Get(threadId);
            return nativePriority switch
            {
                NativeThreadPriority.Idle => TBaseThreadPriority.Idle,
                NativeThreadPriority.Lowest => TBaseThreadPriority.Lowest,
                NativeThreadPriority.BelowNormal => TBaseThreadPriority.Lower,
                NativeThreadPriority.Normal => TBaseThreadPriority.Normal,
                NativeThreadPriority.AboveNormal => TBaseThreadPriority.Higher,
                NativeThreadPriority.Highest => TBaseThreadPriority.Highest,
                NativeThreadPriority.TimeCritical => TBaseThreadPriority.TimeCritical,
                _ => throw new EBaseThread($"Unexpected Win32 thread priority: {nativePriority}.")
            };
        }
        set
        {
            if (!Enum.IsDefined(value))
                throw new ArgumentOutOfRangeException(nameof(value));

            _priority = value;
            uint threadId = Volatile.Read(ref _nativeThreadId);
            if (OperatingSystem.IsWindows() && threadId != 0)
            {
                NativeThreadPriority.Set(threadId, NativeThreadPriority.From(value));
                return;
            }

            // The production port targets Windows, where the Win32 API above preserves
            // all seven Delphi levels. Keep the requested value for pre-start and
            // non-Windows compatibility; managed priorities are only an approximation.
            Thread? thread = Handle;
            if (thread is null || OperatingSystem.IsWindows()) return;
            try { thread.Priority = NativeThreadPriority.ToManaged(value); }
            catch (Exception ex) when (ex is ThreadStateException or PlatformNotSupportedException or UnauthorizedAccessException)
            {
                throw new EBaseThread("Setting thread priority failed on this runtime or platform.", ex);
            }
        }
    }

    /// <summary>
    /// Starts a not-yet-started thread, or releases a cooperatively suspended thread.
    /// Repeated calls are harmless.
    /// </summary>
    public void Start()
    {
        ThrowIfDisposed();
        lock (_stateLock)
        {
            if (!_started)
            {
                _thread = new Thread(ThreadEntry)
                {
                    IsBackground = true,
                    Name = ThreadType
                };
                try { _thread.Start(); }
                catch (Exception ex) when (ex is ThreadStateException or OutOfMemoryException)
                {
                    _thread = null;
                    throw new EBaseThread("Starting the worker thread failed.", ex);
                }
                _started = true;
            }
            _runGate.Set();
            Volatile.Write(ref _suspended, 0);
        }
    }

    /// <summary>Requests cooperative suspension at the next CheckSuspend call.</summary>
    public void Suspend()
    {
        ThrowIfDisposed();
        lock (_stateLock)
        {
            if (Exited)
                return;
            _runGate.Reset();
            Volatile.Write(ref _suspended, 1);
        }
    }

    /// <summary>Safe point for derived worker loops to honor managed suspension.</summary>
    protected void CheckSuspend()
    {
        while (Suspended && !Terminated)
            _runGate.Wait();
    }

    public void Terminate() => Interlocked.Exchange(ref _terminated, 1);

    /// <summary>Signals termination and invokes the derived/interface unblock hook.</summary>
    public virtual void Stop()
    {
        if (Exited) return;
        Terminate();
        try
        {
            if (_interfaceThread is not null) _interfaceThread.CloseThread();
            else CloseThread();
        }
        finally
        {
            // Ensure a suspended worker can observe Terminated and run cleanup.
            StartIfNecessaryForStop();
        }
    }

    protected virtual void Run()
    {
        if (_interfaceThread is null)
            return;
        bool terminated = Terminated;
        _interfaceThread.BaseThreadRun(ref terminated);
        if (terminated) Terminate();
    }

    protected virtual void CloseThread()
    {
    }

    private void ThreadEntry()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                Volatile.Write(ref _nativeThreadId, NativeThreadPriority.GetCurrentThreadId());
                NativeThreadPriority.SetCurrent(NativeThreadPriority.From(_priority));
            }
            _runGate.Wait();
            if (!Terminated)
                Run();
        }
        catch (Exception ex)
        {
            _unhandledException = ExceptionDispatchInfo.Capture(ex);
            Trace.WriteLine($"Worker exception [{ThreadType}]: {ex.Message}");
        }
        finally
        {
            Volatile.Write(ref _nativeThreadId, 0);
            Volatile.Write(ref _exited, 1);
            Volatile.Write(ref _suspended, 0);
            _finished.Set();
        }
    }

    private static class NativeThreadPriority
    {
        internal const int Idle = -15;
        internal const int Lowest = -2;
        internal const int BelowNormal = -1;
        internal const int Normal = 0;
        internal const int AboveNormal = 1;
        internal const int Highest = 2;
        internal const int TimeCritical = 15;
        private const int ThreadSetInformation = 0x0020;
        private const int ThreadQueryInformation = 0x0040;
        private const int ThreadPriorityErrorReturn = int.MaxValue;

        internal static int From(TBaseThreadPriority priority) => priority switch
        {
            TBaseThreadPriority.Idle => Idle,
            TBaseThreadPriority.Lowest => Lowest,
            TBaseThreadPriority.Lower => BelowNormal,
            TBaseThreadPriority.Normal => Normal,
            TBaseThreadPriority.Higher => AboveNormal,
            TBaseThreadPriority.Highest => Highest,
            TBaseThreadPriority.TimeCritical => TimeCritical,
            _ => throw new ArgumentOutOfRangeException(nameof(priority))
        };

        internal static ThreadPriority ToManaged(TBaseThreadPriority priority) => priority switch
        {
            TBaseThreadPriority.Idle or TBaseThreadPriority.Lowest => ThreadPriority.Lowest,
            TBaseThreadPriority.Lower => ThreadPriority.BelowNormal,
            TBaseThreadPriority.Normal => ThreadPriority.Normal,
            TBaseThreadPriority.Higher => ThreadPriority.AboveNormal,
            TBaseThreadPriority.Highest or TBaseThreadPriority.TimeCritical => ThreadPriority.Highest,
            _ => throw new ArgumentOutOfRangeException(nameof(priority))
        };

        internal static void SetCurrent(int priority)
        {
            if (!SetThreadPriority(GetCurrentThread(), priority))
                throw new EBaseThread($"Setting thread priority failed. Win32 error: {Marshal.GetLastWin32Error()}.");
        }

        internal static void Set(uint threadId, int priority)
        {
            using SafeThreadHandle handle = Open(threadId, ThreadSetInformation);
            if (!SetThreadPrioritySafe(handle, priority))
                throw new EBaseThread($"Setting thread priority failed. Win32 error: {Marshal.GetLastWin32Error()}.");
        }

        internal static int Get(uint threadId)
        {
            using SafeThreadHandle handle = Open(threadId, ThreadQueryInformation);
            int priority = GetThreadPriority(handle);
            if (priority == ThreadPriorityErrorReturn)
                throw new EBaseThread($"Getting thread priority failed. Win32 error: {Marshal.GetLastWin32Error()}.");
            return priority;
        }

        internal static uint GetCurrentThreadId() => GetCurrentThreadIdNative();

        private static SafeThreadHandle Open(uint threadId, int access)
        {
            SafeThreadHandle handle = OpenThread(access, false, threadId);
            if (handle.IsInvalid)
            {
                int error = Marshal.GetLastWin32Error();
                handle.Dispose();
                throw new EBaseThread($"Opening the worker thread failed. Win32 error: {error}.");
            }
            return handle;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetThreadPriority(IntPtr thread, int priority);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern int GetThreadPriority(SafeThreadHandle thread);

        [DllImport("kernel32.dll", EntryPoint = "SetThreadPriority", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetThreadPrioritySafe(SafeThreadHandle thread, int priority);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern SafeThreadHandle OpenThread(int desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, uint threadId);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentThread();

        [DllImport("kernel32.dll", EntryPoint = "GetCurrentThreadId")]
        private static extern uint GetCurrentThreadIdNative();

        private sealed class SafeThreadHandle : SafeHandle
        {
            public SafeThreadHandle() : base(IntPtr.Zero, ownsHandle: true) { }
            public override bool IsInvalid => handle == IntPtr.Zero || handle == new IntPtr(-1);
            protected override bool ReleaseHandle() => CloseHandle(handle);

            [DllImport("kernel32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool CloseHandle(IntPtr handle);
        }
    }

    private void StartIfNecessaryForStop()
    {
        lock (_stateLock)
        {
            if (!_started)
            {
                _thread = new Thread(ThreadEntry) { IsBackground = true, Name = ThreadType };
                _thread.Start();
                _started = true;
            }
            _runGate.Set();
            Volatile.Write(ref _suspended, 0);
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(GetType().Name);
    }

    public void Dispose()
    {
        lock (_stateLock)
        {
            if (_disposed) return;
            _disposed = true;
        }

        if (!Exited)
        {
            Terminate();
            try
            {
                if (_interfaceThread is not null) _interfaceThread.CloseThread();
                else CloseThread();
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"Worker close exception [{ThreadType}]: {ex.Message}");
            }
            StartIfNecessaryForStop();
            CleanupTimedOut = !_finished.Wait(ThreadWaitTime);
        }

        // Never forcibly abort a worker. If it outlives the legacy timeout, keep the
        // synchronization objects alive so its finally path cannot use disposed state.
        if (!CleanupTimedOut)
        {
            _runGate.Dispose();
            _finished.Dispose();
        }
        GC.SuppressFinalize(this);
    }
}

/// <summary>Wait helper corresponding to the active Win32 WaitFor wrapper.</summary>
public static class ThreadPoolWait
{
    /// <returns>true if the thread exited within waitTime; false on timeout.</returns>
    public static bool WaitFor(TBaseThread thread, int waitTime = TBaseThread.ThreadWaitTime)
    {
        ArgumentNullException.ThrowIfNull(thread);
        if (waitTime < Timeout.Infinite)
            throw new ArgumentOutOfRangeException(nameof(waitTime));
        Thread? managedThread = thread.Handle;
        if (managedThread is null)
            return thread.Exited;
        try { return managedThread.Join(waitTime); }
        catch (ThreadStateException) { return thread.Exited; }
    }
}
