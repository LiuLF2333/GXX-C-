using System.Runtime.InteropServices;
using System.Threading;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Platform boundary for the timing and native per-thread CPU counters used by
/// the original Windows M2 worker. Injecting it keeps scheduling testable.
/// </summary>
public interface IM2ThreadRuntime
{
    uint GetTickCount32();
    void Sleep(int milliseconds);
    void BeginTimerPeriod(int milliseconds);
    uint CurrentNativeThreadId { get; }
    long GetThreadCpuTime100Nanoseconds(uint nativeThreadId);
}

public sealed class WindowsM2ThreadRuntime : IM2ThreadRuntime
{
    public static WindowsM2ThreadRuntime Instance { get; } = new();

    private WindowsM2ThreadRuntime() { }

    public uint GetTickCount32() =>
        OperatingSystem.IsWindows() ? TimeGetTime() : unchecked((uint)Environment.TickCount);
    public void Sleep(int milliseconds) => Thread.Sleep(milliseconds);
    public void BeginTimerPeriod(int milliseconds)
    {
        if (OperatingSystem.IsWindows())
            _ = TimeBeginPeriod((uint)milliseconds);
    }
    public uint CurrentNativeThreadId => OperatingSystem.IsWindows() ? GetCurrentThreadId() : 0;

    public long GetThreadCpuTime100Nanoseconds(uint nativeThreadId)
    {
        if (!OperatingSystem.IsWindows() || nativeThreadId == 0)
            return 0;

        const uint ThreadQueryLimitedInformation = 0x0800;
        nint handle = OpenThread(ThreadQueryLimitedInformation, false, nativeThreadId);
        if (handle == 0)
            return 0;

        try
        {
            if (!GetThreadTimes(handle, out _, out _, out FileTime kernel, out FileTime user))
                return 0;
            return GetSourceCompatibleThreadCpuTime(ToUInt64(kernel), ToUInt64(user));
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    private static ulong ToUInt64(FileTime value) => ((ulong)value.High << 32) | value.Low;

    // M2Threads.pas shifts each 32-bit dwHighDateTime value right by 32,
    // yielding zero, before OR-ing with dwLowDateTime. Preserve that source
    // arithmetic and widen each low word before summing, as the Pascal code does.
    internal static long GetSourceCompatibleThreadCpuTime(ulong kernelTime, ulong userTime) =>
        (long)unchecked((uint)kernelTime) + (long)unchecked((uint)userTime);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint Low;
        public uint High;
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenThread(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, uint threadId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetThreadTimes(nint thread, out FileTime creation, out FileTime exit, out FileTime kernel, out FileTime user);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint handle);

    [DllImport("winmm.dll", EntryPoint = "timeGetTime")]
    private static extern uint TimeGetTime();

    [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    private static extern uint TimeBeginPeriod(uint milliseconds);
}

/// <summary>
/// Port of TM2RunThread. Each iteration samples the 32-bit tick before the
/// callback and twice afterward, preserving the source's comparison and DWORD
/// wrap arithmetic before the 1 ms sleep.
/// </summary>
public sealed class TM2RunThread : IDisposable
{
    private readonly IM2ThreadRuntime _runtime;
    private readonly object _stateLock = new();
    private Thread? _thread;
    private Action? _runProc;
    private string _threadDesc = string.Empty;
    private int _runTick;
    private int _minRunTick = -1;
    private int _maxRunTick;
    private uint _nativeThreadId;
    private long _startByThread;
    private long _cpuPreviousByThread;
    private int _maxThreadCpuUsage;
    private int _terminated;
    private Exception? _unhandledException;
    private bool _disposed;

    public TM2RunThread(bool createSuspended, IM2ThreadRuntime? runtime = null)
    {
        _runtime = runtime ?? WindowsM2ThreadRuntime.Instance;
        _runtime.BeginTimerPeriod(1);
        if (!createSuspended)
            Start();
    }

    public string ThreadDesc
    {
        get { lock (_stateLock) return _threadDesc; }
    }
    public uint RunTick => unchecked((uint)Volatile.Read(ref _runTick));
    public uint MinRunTick => unchecked((uint)Volatile.Read(ref _minRunTick));
    public uint MaxRunTick => unchecked((uint)Volatile.Read(ref _maxRunTick));
    public int MaxThreadCPUUsage
    {
        get => Volatile.Read(ref _maxThreadCpuUsage);
        set => Volatile.Write(ref _maxThreadCpuUsage, value);
    }
    public bool IsTerminated => Volatile.Read(ref _terminated) != 0;
    public Exception? UnhandledException => Volatile.Read(ref _unhandledException);

    /// <summary>Matches TThread.Suspended := False / Resume for a new worker.</summary>
    public void Start(string? description = null, Action? runProc = null)
    {
        lock (_stateLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_thread is not null)
                throw new InvalidOperationException("The worker has already been started.");

            if (description is not null)
                _threadDesc = description;
            if (runProc is not null)
                _runProc = runProc;

            var thread = new Thread(Execute)
            {
                IsBackground = true,
                Name = string.IsNullOrEmpty(_threadDesc) ? null : _threadDesc
            };
            thread.Start();
            _thread = thread;
        }
    }

    /// <summary>Signal termination; the callback must return for the worker to stop.</summary>
    public void Terminate() => Interlocked.Exchange(ref _terminated, 1);

    public void WaitFor()
    {
        Thread? thread;
        lock (_stateLock)
            thread = _thread;
        if (thread is not null && thread != Thread.CurrentThread)
            thread.Join();
    }

    public int ThreadCPUUsage()
    {
        try
        {
            int result = 0;
            long timeSpan = 0;
            lock (_stateLock)
            {
                if (_startByThread > 0 && _cpuPreviousByThread > 0)
                {
                    // timeGetTime in the Delphi source returns a 32-bit tick
                    // value. Widen before subtracting from the Int64 baseline,
                    // preserving the negative elapsed time at DWORD rollover.
                    timeSpan = (long)_runtime.GetTickCount32() - _startByThread;
                    long cpuNow = _runtime.GetThreadCpuTime100Nanoseconds(Volatile.Read(ref _nativeThreadId));
                    long dtThread = cpuNow - _cpuPreviousByThread;
                    if (timeSpan >= 700 && dtThread > 0)
                        result = (int)Math.Round(((dtThread / (double)timeSpan) / 100d) / 2d);
                }

                if (timeSpan <= 0 || timeSpan >= 700)
                    _startByThread = _runtime.GetTickCount32();
                _cpuPreviousByThread = _runtime.GetThreadCpuTime100Nanoseconds(Volatile.Read(ref _nativeThreadId));
            }
            return result;
        }
        catch
        {
            return 0;
        }
    }

    private void Execute()
    {
        try
        {
            Volatile.Write(ref _nativeThreadId, _runtime.CurrentNativeThreadId);
            while (!IsTerminated)
            {
                uint start = _runtime.GetTickCount32();
                _runProc?.Invoke();

                uint afterCallback = _runtime.GetTickCount32();
                uint elapsed;
                if (afterCallback >= start)
                    elapsed = unchecked(_runtime.GetTickCount32() - start);
                else
                    elapsed = unchecked(uint.MaxValue - start + _runtime.GetTickCount32());

                lock (_stateLock)
                {
                    _runTick = unchecked((int)elapsed);
                    if (elapsed < unchecked((uint)_minRunTick))
                        _minRunTick = unchecked((int)elapsed);
                    if (elapsed > unchecked((uint)_maxRunTick))
                        _maxRunTick = unchecked((int)elapsed);
                }
                _runtime.Sleep(1);
            }
        }
        catch (Exception exception)
        {
            Volatile.Write(ref _unhandledException, exception);
            Terminate();
        }
    }

    public void Dispose()
    {
        lock (_stateLock)
            _disposed = true;
        Terminate();
        WaitFor();
    }

}

/// <summary>Owns M2 worker threads, matching TM2RunThreadMgr's indexed access and Clear semantics.</summary>
public sealed class TM2RunThreadMgr : IDisposable
{
    private readonly object _sync = new();
    private readonly List<TM2RunThread> _threads = new();
    private readonly IM2ThreadRuntime _runtime;
    private bool _disposed;

    public TM2RunThreadMgr(IM2ThreadRuntime? runtime = null) => _runtime = runtime ?? WindowsM2ThreadRuntime.Instance;

    public int Count
    {
        get { lock (_sync) return _threads.Count; }
    }

    public TM2RunThread? this[int index]
    {
        get { lock (_sync) return (uint)index < (uint)_threads.Count ? _threads[index] : null; }
    }

    public TM2RunThread AddThread(string threadDesc, Action? runProc)
    {
        var worker = new TM2RunThread(createSuspended: true, _runtime);
        lock (_sync)
        {
            if (_disposed)
            {
                worker.Dispose();
                throw new ObjectDisposedException(nameof(TM2RunThreadMgr));
            }
            _threads.Add(worker);
            try
            {
                // Publish the worker before it runs, matching Delphi's list-add
                // followed by Resume/Suspended := False sequence.
                worker.Start(threadDesc, runProc);
            }
            catch
            {
                _threads.Remove(worker);
                worker.Dispose();
                throw;
            }
        }
        return worker;
    }

    public void Clear()
    {
        TM2RunThread[] snapshot;
        lock (_sync)
            snapshot = _threads.ToArray();

        foreach (TM2RunThread worker in snapshot)
            worker.Terminate();
        foreach (TM2RunThread worker in snapshot)
            worker.Dispose();

        lock (_sync)
        {
            foreach (TM2RunThread worker in snapshot)
                _threads.Remove(worker);
        }
    }

    public void Dispose()
    {
        lock (_sync)
            _disposed = true;
        Clear();
    }
}

/// <summary>Port of Delphi's global multithread-mode switch.</summary>
public static class M2ThreadGlobals
{
    private static int _multiThreadRun;
    public static TM2RunThreadMgr RunThreadManager { get; } = new();
    public static TM2RunThreadMgr g_M2RunThreadMgr => RunThreadManager;

    static M2ThreadGlobals()
    {
        AppDomain.CurrentDomain.ProcessExit += (_, _) => RunThreadManager.Dispose();
    }

    public static bool MultiThreadRun
    {
        get => Volatile.Read(ref _multiThreadRun) != 0;
        set => Volatile.Write(ref _multiThreadRun, value ? 1 : 0);
    }

    public static bool g_MultiThreadRun
    {
        get => MultiThreadRun;
        set => MultiThreadRun = value;
    }
}
