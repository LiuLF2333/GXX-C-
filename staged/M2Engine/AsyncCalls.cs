using System.Diagnostics;
using System.Runtime.ExceptionServices;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Managed port of the reusable parts of the Delphi AsyncCalls unit.
/// Win32 message queues, COM apartment setup, and x86 stack-frame assembly are
/// replaced by explicit SynchronizationContext dispatch and worker tasks.
/// </summary>
public sealed class EAsyncCallError : InvalidOperationException
{
    public EAsyncCallError(string message) : base(message) { }
}

public interface IAsyncCall
{
    int Sync();
    bool Finished { get; }
    int ReturnValue { get; }
    bool Canceled { get; }
    void ForceDifferentThread();
    void CancelInvocation();
    void Forget();
}

/// <summary>Internal wait integration, analogous to Delphi's IAsyncCallEx.</summary>
public interface IAsyncCallEx
{
    Task Completion { get; }
    bool SyncInThisThreadIfPossible();
}

internal interface IAsyncCallClock
{
    long GetTimestamp();
    long GetElapsedMilliseconds(long startTimestamp);
    void WaitForNextTick();
}

internal interface IAsyncCallSignal : IDisposable
{
    void Signal();
    void Wait();
}

internal static class AsyncCallMessages
{
    internal const string NotFinished = "The asynchronous call is not finished yet";
    internal const string ForgetWasCalled =
        "IAsyncCall.Forget was called. The interface isn't connected to the asynchronous call anymore";
    internal const string NoVclSyncPossible =
        "Cannot synchronize with the main thread anymore. Don't call IAsyncCall.Forget for functions that access the VCL";
    internal const string SchedulerShuttingDown = "The asynchronous call scheduler is shutting down.";
}

internal sealed class StopwatchAsyncCallClock : IAsyncCallClock
{
    internal static readonly StopwatchAsyncCallClock Instance = new();

    private StopwatchAsyncCallClock() { }

    public long GetTimestamp() => Stopwatch.GetTimestamp();

    public long GetElapsedMilliseconds(long startTimestamp) =>
        (long)Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;

    public void WaitForNextTick() => Thread.Sleep(1);
}

internal sealed class SemaphoreAsyncCallSignal : IAsyncCallSignal
{
    private readonly SemaphoreSlim _semaphore = new(0);

    public void Signal() => _semaphore.Release();

    public void Wait() => _semaphore.Wait();

    public void Dispose() => _semaphore.Dispose();
}

internal enum AsyncCallState
{
    Queued,
    Running,
    Completed
}

internal sealed class AsyncCallWork
{
    private readonly object _gate = new();
    private readonly Func<int> _callback;
    private readonly TaskCompletionSource<int> _completion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private AsyncCallState _state = AsyncCallState.Queued;
    private ExceptionDispatchInfo? _error;
    private int _result;
    private bool _forceDifferentThread;
    private bool _cancelRequested;
    private bool _canceled;

    internal AsyncCallWork(Func<int> callback) => _callback = callback;

    internal Task<int> Completion => _completion.Task;

    internal bool IsFinished
    {
        get
        {
            lock (_gate)
                return _state == AsyncCallState.Completed ||
                    (_cancelRequested && _state == AsyncCallState.Queued);
        }
    }

    internal bool IsCanceled
    {
        get
        {
            lock (_gate)
                return _canceled;
        }
    }

    internal bool ForceDifferentThreadRequested
    {
        get
        {
            lock (_gate)
                return _forceDifferentThread;
        }
    }

    internal void ForceDifferentThread()
    {
        lock (_gate)
        {
            if (_state == AsyncCallState.Queued)
                _forceDifferentThread = true;
        }
    }

    internal void CancelInvocation()
    {
        lock (_gate)
        {
            // Delphi makes a queued cancellation logically finished immediately,
            // but exposes Canceled only after a worker consumes the request.
            if (_state == AsyncCallState.Queued)
                _cancelRequested = true;
        }
    }

    internal bool TryClaimWorker()
    {
        bool canceledNow = false;
        lock (_gate)
        {
            if (_state != AsyncCallState.Queued)
                return false;
            if (_cancelRequested)
            {
                _canceled = true;
                _state = AsyncCallState.Completed;
                _result = 0;
                canceledNow = true;
            }
            else
            {
                _state = AsyncCallState.Running;
            }
        }
        if (canceledNow)
            _completion.TrySetResult(0);
        return true;
    }

    internal bool TryClaimInline(bool allowForcedThread)
    {
        bool canceledNow = false;
        lock (_gate)
        {
            if (_state != AsyncCallState.Queued)
                return false;
            if (!allowForcedThread && _forceDifferentThread)
                return false;
            if (_cancelRequested)
            {
                _canceled = true;
                _state = AsyncCallState.Completed;
                _result = 0;
                canceledNow = true;
            }
            else
            {
                _state = AsyncCallState.Running;
            }
        }
        if (canceledNow)
            _completion.TrySetResult(0);
        return true;
    }

    internal void ExecuteClaimed()
    {
        lock (_gate)
        {
            if (_state != AsyncCallState.Running)
                return;
        }

        int result = 0;
        ExceptionDispatchInfo? error = null;
        try
        {
            result = _callback();
        }
        catch (Exception ex)
        {
            error = ExceptionDispatchInfo.Capture(ex);
        }
        finally
        {
            lock (_gate)
            {
                _result = result;
                _error = error;
                _state = AsyncCallState.Completed;
            }
            _completion.TrySetResult(result);
        }
    }

    internal void ExecuteClaimedInline()
    {
        lock (_gate)
        {
            if (_state != AsyncCallState.Running)
                return;
        }

        int result = 0;
        ExceptionDispatchInfo? error = null;
        try
        {
            result = _callback();
        }
        catch (Exception ex)
        {
            // InternExecuteSyncCall lets the callback exception escape to the
            // caller instead of storing it for a later Sync/ReturnValue.
            error = ExceptionDispatchInfo.Capture(ex);
        }
        finally
        {
            lock (_gate)
            {
                _result = result;
                _error = null;
                _state = AsyncCallState.Completed;
            }
            _completion.TrySetResult(result);
        }
        error?.Throw();
    }

    internal void ExecuteDispatched()
    {
        bool run = false;
        bool canceledNow = false;
        lock (_gate)
        {
            if (_state != AsyncCallState.Queued)
                return;
            if (_cancelRequested)
            {
                _canceled = true;
                _state = AsyncCallState.Completed;
                _result = 0;
                canceledNow = true;
            }
            else
            {
                _state = AsyncCallState.Running;
                run = true;
            }
        }
        if (canceledNow)
            _completion.TrySetResult(0);
        else if (run)
            ExecuteClaimed();
    }

    internal bool WaitForCompletionOrCancellationRequest()
    {
        lock (_gate)
        {
            if (_state == AsyncCallState.Completed ||
                (_cancelRequested && _state == AsyncCallState.Queued))
                return false;
        }
        Completion.GetAwaiter().GetResult();
        return true;
    }

    internal int GetResult()
    {
        ExceptionDispatchInfo? error;
        int result;
        lock (_gate)
        {
            if (_state != AsyncCallState.Completed)
            {
                if (_cancelRequested && _state == AsyncCallState.Queued)
                    return 0;
                throw new EAsyncCallError(AsyncCallMessages.NotFinished);
            }
            result = _result;
            error = _error;
            // TInternalAsyncCall clears FFatalException before rethrowing it.
            _error = null;
        }
        error?.Throw();
        return result;
    }
}

internal sealed class AsyncCallHandle : IAsyncCall, IAsyncCallEx
{
    private AsyncCallWork? _work;
    private readonly AsyncCallScheduler? _scheduler;

    internal AsyncCallHandle(AsyncCallWork work, AsyncCallScheduler? scheduler)
    {
        _work = work;
        _scheduler = scheduler;
    }

    private AsyncCallWork Work => _work ??
        throw new EAsyncCallError(AsyncCallMessages.ForgetWasCalled);

    public int Sync()
    {
        AsyncCallWork work = Work;
        while (!work.IsFinished)
        {
            if (_scheduler is not null &&
                (!work.ForceDifferentThreadRequested || _scheduler.IsDestroying) &&
                _scheduler.TryRunInline(work))
                break;
            if (!work.WaitForCompletionOrCancellationRequest())
                break;
        }
        return work.GetResult();
    }

    public bool Finished => Work.IsFinished;

    public int ReturnValue
    {
        get
        {
            AsyncCallWork work = Work;
            if (!work.IsFinished)
                throw new EAsyncCallError(AsyncCallMessages.NotFinished);
            return work.GetResult();
        }
    }

    public bool Canceled => Work.IsCanceled;

    public void ForceDifferentThread() => Work.ForceDifferentThread();

    public void CancelInvocation() => Work.CancelInvocation();

    public void Forget()
    {
        AsyncCallWork work = Work;
        work.ForceDifferentThread();
        Interlocked.Exchange(ref _work, null);
    }

    Task IAsyncCallEx.Completion => Work.Completion;

    bool IAsyncCallEx.SyncInThisThreadIfPossible()
    {
        AsyncCallWork work = Work;
        if (work.IsFinished)
            return true;
        if (_scheduler is null)
            return false;
        if (work.ForceDifferentThreadRequested && !_scheduler.IsDestroying)
            return false;
        return _scheduler.TryRunInline(work) || work.IsFinished;
    }
}

internal sealed class CompletedAsyncCall : IAsyncCall
{
    private readonly int _value;

    internal CompletedAsyncCall(int value) => _value = value;

    public int Sync() => _value;
    public bool Finished => true;
    public int ReturnValue => _value;
    public bool Canceled => false;
    public void ForceDifferentThread() { }
    public void CancelInvocation() { }
    public void Forget() { }
}

/// <summary>
/// Lazily allocates persistent workers up to the configured limit. Existing
/// workers survive a later reduction of the limit and drain queued calls, as
/// in Delphi's TThreadPool.
/// </summary>
internal sealed class AsyncCallScheduler : IDisposable
{
    private readonly object _gate = new();
    private readonly Queue<AsyncCallWork> _queue = new();
    private readonly HashSet<Task> _workers = new();
    private readonly IAsyncCallSignal _wake;
    [ThreadStatic]
    private static AsyncCallScheduler? _currentWorkerScheduler;
    private int _maximum = Math.Clamp(Environment.ProcessorCount * 4 - 2, 1, 256);
    private int _sleeping;
    private bool _destroying;
    private bool _shutdownStarted;
    private bool _signalDisposed;

    internal AsyncCallScheduler(IAsyncCallSignal? wakeSignal = null) =>
        _wake = wakeSignal ?? new SemaphoreAsyncCallSignal();

    internal int Maximum
    {
        get
        {
            lock (_gate)
                return _maximum;
        }
        set
        {
            if (value < 0)
                return;
            lock (_gate)
            {
                _maximum = Math.Min(value, 256);
            }
        }
    }

    internal bool IsDestroying
    {
        get
        {
            lock (_gate)
                return _destroying;
        }
    }

    internal int WorkerCount
    {
        get
        {
            lock (_gate)
                return _workers.Count;
        }
    }

    internal int QueuedCount
    {
        get
        {
            lock (_gate)
                return _queue.Count;
        }
    }

    internal IAsyncCall QueueCall(Func<int> callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        AsyncCallWork? work = null;
        lock (_gate)
        {
            bool workerReentry = ReferenceEquals(_currentWorkerScheduler, this);
            if (_destroying && !workerReentry)
                throw new EAsyncCallError(AsyncCallMessages.SchedulerShuttingDown);
            if (_destroying || _maximum != 0)
            {
                work = new AsyncCallWork(callback);
                _queue.Enqueue(work);
                if (!_destroying && _sleeping < _queue.Count && _workers.Count < _maximum)
                    AllocateWorkerLocked();
                // Signal before releasing _gate so Shutdown cannot join a worker
                // and dispose the signal in between.
                _wake.Signal();
            }
        }
        if (work is null)
        {
            // Delphi executes directly on the caller when MaxThreads is zero.
            return new CompletedAsyncCall(callback());
        }
        return new AsyncCallHandle(work, this);
    }

    private void AllocateWorkerLocked()
    {
        if (_destroying || _workers.Count >= _maximum)
            return;
        // Dedicated long-running tasks mirror TAsyncCallThread and avoid
        // parking limited ThreadPool workers behind a persistent wait.
        Task worker = Task.Factory.StartNew(
            WorkerLoop,
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);
        _workers.Add(worker);
    }

    private void WorkerLoop()
    {
        while (true)
        {
            AsyncCallWork? work = null;
            bool waitForWork = false;
            lock (_gate)
            {
                if (_queue.Count > 0)
                {
                    AsyncCallWork candidate = _queue.Dequeue();
                    if (candidate.TryClaimWorker())
                        work = candidate;
                }
                else if (_destroying)
                {
                    return;
                }
                else
                {
                    _sleeping++;
                    waitForWork = true;
                }
            }

            if (waitForWork)
            {
                _wake.Wait();
                lock (_gate)
                    _sleeping--;
                continue;
            }
            if (work is null)
                continue;

            AsyncCallScheduler? previous = _currentWorkerScheduler;
            _currentWorkerScheduler = this;
            try
            {
                work.ExecuteClaimed();
            }
            finally
            {
                _currentWorkerScheduler = previous;
            }
        }
    }

    internal bool TryRunInline(AsyncCallWork work)
    {
        bool claimed;
        lock (_gate)
        {
            if (!ContainsLocked(work))
                return false;
            claimed = work.TryClaimInline(allowForcedThread: _destroying);
            if (!claimed)
                return false;
            RemoveLocked(work);
        }
        work.ExecuteClaimedInline();
        return true;
    }

    private bool ContainsLocked(AsyncCallWork work)
    {
        foreach (AsyncCallWork item in _queue)
            if (ReferenceEquals(item, work))
                return true;
        return false;
    }

    private void RemoveLocked(AsyncCallWork work)
    {
        bool removed = false;
        int count = _queue.Count;
        for (int i = 0; i < count; i++)
        {
            AsyncCallWork item = _queue.Dequeue();
            if (!removed && ReferenceEquals(item, work))
                removed = true;
            else
                _queue.Enqueue(item);
        }
    }

    internal void CheckDestroying()
    {
        lock (_gate)
            if (_destroying)
                throw new EAsyncCallError(AsyncCallMessages.NoVclSyncPossible);
    }

    /// <summary>
    /// Mirrors TThreadPool.Destroy: stop accepting work, let existing workers
    /// drain the FIFO queue, and join every worker before releasing the signal.
    /// </summary>
    internal void Shutdown()
    {
        if (ReferenceEquals(_currentWorkerScheduler, this))
            throw new EAsyncCallError("Cannot shut down the asynchronous call scheduler from a worker callback.");

        Task[] workers;
        bool firstShutdown = false;
        lock (_gate)
        {
            workers = new Task[_workers.Count];
            _workers.CopyTo(workers);
            if (!_shutdownStarted)
            {
                _shutdownStarted = true;
                _destroying = true;
                firstShutdown = true;
                for (int i = 0; i < workers.Length; i++)
                    _wake.Signal();
            }
        }

        try
        {
            if (workers.Length > 0)
                Task.WaitAll(workers);
        }
        finally
        {
            bool disposeSignal = false;
            lock (_gate)
            {
                if (firstShutdown && !_signalDisposed)
                {
                    _signalDisposed = true;
                    disposeSignal = true;
                }
            }
            if (disposeSignal)
                _wake.Dispose();
        }
    }

    public void Dispose() => Shutdown();
}

/// <summary>Static facade corresponding to Delphi SetMaxAsyncCallThreads/AsyncCall.</summary>
public static class AsyncCalls
{
    public const int MaximumAsyncWaitObjects = 61;
    public const uint WaitObject0 = 0;
    public const uint WaitAbandoned0 = 0x80;
    public const uint WaitTimeout = 258;
    public const uint WaitFailed = 0xFFFFFFFF;

    private static readonly AsyncCallScheduler Scheduler = new();
    private static readonly object MainThreadGate = new();
    private static readonly object ClockGate = new();
    private static SynchronizationContext? _mainContext;
    private static int _mainThreadId;
    private static IAsyncCallClock _waitClock = StopwatchAsyncCallClock.Instance;

    internal static IAsyncCallClock WaitClock
    {
        get
        {
            lock (ClockGate)
                return _waitClock;
        }
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            lock (ClockGate)
                _waitClock = value;
        }
    }

    private static int MainThreadId
    {
        get
        {
            lock (MainThreadGate)
                return _mainThreadId;
        }
    }

    /// <summary>Call on the UI thread to enable VCLSync/VCLInvoke-style dispatch.</summary>
    public static void CaptureMainThread(SynchronizationContext? context = null)
    {
        SynchronizationContext selected = context ?? SynchronizationContext.Current ??
            throw new EAsyncCallError("No UI SynchronizationContext is available.");
        lock (MainThreadGate)
        {
            _mainContext = selected;
            _mainThreadId = Environment.CurrentManagedThreadId;
        }
    }

    public static void SetMaxAsyncCallThreads(int maxThreads) => Scheduler.Maximum = maxThreads;
    public static int GetMaxAsyncCallThreads() => Scheduler.Maximum;

    public static IAsyncCall AsyncCall<TArg>(Func<TArg, int> callback, TArg argument)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return Scheduler.QueueCall(() => callback(argument));
    }

    public static IAsyncCall AsyncCall<TArg>(Action<TArg> callback, TArg argument)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return Scheduler.QueueCall(() => { callback(argument); return 0; });
    }

    public static IAsyncCall AsyncCall(Func<int> callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return Scheduler.QueueCall(callback);
    }

    public static IAsyncCall AsyncCall(Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return Scheduler.QueueCall(() => { callback(); return 0; });
    }

    public static IAsyncCall AsyncCall<T1, T2>(Func<T1, T2, int> callback, T1 arg1, T2 arg2)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return Scheduler.QueueCall(() => callback(arg1, arg2));
    }

    public static IAsyncCall AsyncCall<T1, T2>(Action<T1, T2> callback, T1 arg1, T2 arg2)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return Scheduler.QueueCall(() => { callback(arg1, arg2); return 0; });
    }

    public static IAsyncCall AsyncCall<T1, T2, T3>(
        Func<T1, T2, T3, int> callback, T1 arg1, T2 arg2, T3 arg3)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return Scheduler.QueueCall(() => callback(arg1, arg2, arg3));
    }

    public static IAsyncCall AsyncCall<T1, T2, T3>(
        Action<T1, T2, T3> callback, T1 arg1, T2 arg2, T3 arg3)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return Scheduler.QueueCall(() => { callback(arg1, arg2, arg3); return 0; });
    }

    public static IAsyncCall AsyncCall<T1, T2, T3, T4>(
        Func<T1, T2, T3, T4, int> callback, T1 arg1, T2 arg2, T3 arg3, T4 arg4)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return Scheduler.QueueCall(() => callback(arg1, arg2, arg3, arg4));
    }

    public static IAsyncCall AsyncCall<T1, T2, T3, T4>(
        Action<T1, T2, T3, T4> callback, T1 arg1, T2 arg2, T3 arg3, T4 arg4)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return Scheduler.QueueCall(() => { callback(arg1, arg2, arg3, arg4); return 0; });
    }

    public static IAsyncCall AsyncCallVar(Func<object?, int> callback, object? argument)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return Scheduler.QueueCall(() => callback(argument));
    }

    public static IAsyncCall AsyncCall(IAsyncRunnable runnable)
    {
        ArgumentNullException.ThrowIfNull(runnable);
        return Scheduler.QueueCall(() => { runnable.AsyncRun(); return 0; });
    }

    public static void AsyncExec<TArg>(Action<TArg> callback, TArg argument, Action? idleAction)
    {
        ArgumentNullException.ThrowIfNull(callback);
        IAsyncCall call = AsyncCall(callback, argument);
        if (idleAction is null)
        {
            // Delphi's local IAsyncCall is released here; TAsyncCall.Destroy.Sync
            // waits and propagates a captured exception.
            _ = call.Sync();
            return;
        }
        call.ForceDifferentThread();
        try
        {
            PumpUntilCompletionEvent(call, idleAction);
        }
        finally
        {
            // The local interface is released even when IdleMsgMethod raises,
            // so wait and propagate from it exactly as TAsyncCall.Destroy.Sync.
            _ = call.Sync();
        }
    }

    public static void MsgExec(IAsyncCall call, Action? idleAction)
    {
        ArgumentNullException.ThrowIfNull(call);
        if (Environment.CurrentManagedThreadId != MainThreadId)
        {
            _ = call.Sync();
            return;
        }
        if (idleAction is null)
            return;
        call.ForceDifferentThread();
        PumpUntilCompletionEvent(call, idleAction);
        // TAsyncCalls.MsgExec waits for the event but does not call Sync, so a
        // callback exception remains available to the caller's Sync/ReturnValue.
    }

    public static void VclSync(Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        (SynchronizationContext context, int mainThreadId) = GetMainThread();
        if (Environment.CurrentManagedThreadId == mainThreadId)
        {
            callback();
            return;
        }
        Scheduler.CheckDestroying();
        using var completed = new ManualResetEventSlim();
        ExceptionDispatchInfo? failure = null;
        context.Post(_ =>
        {
            try
            {
                callback();
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
            }
            finally
            {
                completed.Set();
            }
        }, null);
        completed.Wait();
        failure?.Throw();
    }

    public static IAsyncCall VclInvoke(Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        (SynchronizationContext context, int mainThreadId) = GetMainThread();
        if (Environment.CurrentManagedThreadId == mainThreadId)
        {
            callback();
            return new CompletedAsyncCall(0);
        }
        Scheduler.CheckDestroying();
        var work = new AsyncCallWork(() => { callback(); return 0; });
        // SendVclSync repeats CheckDestroying before posting WM_VCLSYNC.
        Scheduler.CheckDestroying();
        context.Post(_ => work.ExecuteDispatched(), null);
        return new AsyncCallHandle(work, scheduler: null);
    }

    /// <summary>
    /// Waits for calls and optional handles. Returns the mapped index of the first
    /// signaled wait object for wait-any or Delphi's main-thread wait-all path,
    /// the first included mapping for the non-main wait-all path, WAIT_TIMEOUT,
    /// WAIT_ABANDONED_0 + mapped index, or WAIT_FAILED.
    /// </summary>
    public static uint AsyncMultiSync(IReadOnlyList<IAsyncCall> calls, bool waitAll = true,
        int millisecondsTimeout = Timeout.Infinite) =>
        AsyncMultiSyncEx(calls, Array.Empty<WaitHandle>(), waitAll, millisecondsTimeout);

    public static uint AsyncMultiSyncEx(IReadOnlyList<IAsyncCall> calls, IReadOnlyList<WaitHandle> handles,
        bool waitAll = true, int millisecondsTimeout = Timeout.Infinite)
    {
        ArgumentNullException.ThrowIfNull(calls);
        ArgumentNullException.ThrowIfNull(handles);
        if (millisecondsTimeout < Timeout.Infinite)
            throw new ArgumentOutOfRangeException(nameof(millisecondsTimeout));
        return WaitForCallsAndHandles(calls, handles, waitAll, millisecondsTimeout,
            allowNonMessageInfiniteFastPath: true);
    }

    private static uint WaitForCallsAndHandles(IReadOnlyList<IAsyncCall> calls,
        IReadOnlyList<WaitHandle> handles, bool waitAll, int millisecondsTimeout,
        bool allowNonMessageInfiniteFastPath)
    {
        int waitObjectCount = calls.Count + handles.Count;
        if (waitObjectCount == 0 || waitObjectCount > MaximumAsyncWaitObjects)
            return WaitFailed;

        if (allowNonMessageInfiniteFastPath && waitAll && millisecondsTimeout == Timeout.Infinite &&
            Environment.CurrentManagedThreadId != MainThreadId)
        {
            foreach (IAsyncCall call in calls)
                if (call is not null)
                    _ = call.Sync();
            if (handles.Count > 0)
            {
                WaitHandle[] waitHandles = CopyHandles(handles);
                try
                {
                    WaitHandle.WaitAll(waitHandles);
                }
                catch (AbandonedMutexException)
                {
                    // InternalWaitAllInfinite ignores the Win32 wait result.
                }
                catch (NotSupportedException)
                {
                    WaitAllHandlesSequentially(handles, firstMappedIndex: 0);
                }
                catch (Exception ex) when (ex is ArgumentException or ObjectDisposedException)
                {
                    // Delphi's InternalWaitAllInfinite also ignores WAIT_FAILED.
                }
            }
            return WaitObject0;
        }

        if (waitAll && Environment.CurrentManagedThreadId == MainThreadId)
            return WaitAllOnMainThread(calls, handles, millisecondsTimeout, idleAction: null);

        if (waitAll)
        {
            // InternalWait builds the event list before appending caller handles.
            // Accessing Completion preserves CheckForget ordering for IAsyncCallEx.
            for (int i = 0; i < calls.Count; i++)
                if (calls[i] is IAsyncCallEx callEx)
                    _ = callEx.Completion;
            if (!AreWaitHandlesValid(handles))
                return WaitFailed;
        }
        else
        {
            int immediateIndex = FindImmediateWaitAnyIndex(calls);
            if (immediateIndex >= 0)
                return WaitObject0 + (uint)immediateIndex;
            if (!AreWaitHandlesValid(handles))
                return WaitFailed;
        }

        return WaitWithoutMessages(calls, handles, waitAll, millisecondsTimeout);
    }

    public static uint MsgAsyncMultiSync(IReadOnlyList<IAsyncCall> calls, bool waitAll,
        int millisecondsTimeout, Action? idleAction) =>
        MsgAsyncMultiSyncEx(calls, Array.Empty<WaitHandle>(), waitAll, millisecondsTimeout, idleAction);

    public static uint MsgAsyncMultiSyncEx(IReadOnlyList<IAsyncCall> calls, IReadOnlyList<WaitHandle> handles,
        bool waitAll, int millisecondsTimeout, Action? idleAction)
    {
        ArgumentNullException.ThrowIfNull(calls);
        ArgumentNullException.ThrowIfNull(handles);
        if (millisecondsTimeout < Timeout.Infinite)
            throw new ArgumentOutOfRangeException(nameof(millisecondsTimeout));

        int waitObjectCount = calls.Count + handles.Count;
        if (waitObjectCount == 0 || waitObjectCount > MaximumAsyncWaitObjects)
            return WaitFailed;

        // WaitForMultipleObjectsMainThread changes bWaitAll to False and
        // accumulates signaled objects one at a time, even for MsgWait=False.
        if (waitAll && Environment.CurrentManagedThreadId == MainThreadId)
            return WaitAllOnMainThread(calls, handles, millisecondsTimeout, idleAction);

        if (idleAction is null)
            return WaitForCallsAndHandles(calls, handles, waitAll, millisecondsTimeout,
                allowNonMessageInfiniteFastPath: false);

        uint result = WaitForCallsAndHandles(calls, handles, waitAll, 0,
            allowNonMessageInfiniteFastPath: false);
        if (result != WaitTimeout || millisecondsTimeout == 0)
            return result;

        // The host callback is the managed replacement for a Win32 message
        // wakeup. One callback invocation represents one message opportunity.
        idleAction();
        result = WaitForCallsAndHandles(calls, handles, waitAll, 0,
            allowNonMessageInfiniteFastPath: false);
        // Delphi's message index is the count of objects included in the wait
        // array; skipped null/non-IAsyncCallEx entries are not included.
        return result != WaitTimeout ? result : (uint)CountIncludedWaitObjects(calls, handles);
    }

    private static uint WaitAllOnMainThread(IReadOnlyList<IAsyncCall> calls,
        IReadOnlyList<WaitHandle> handles, int millisecondsTimeout, Action? idleAction)
    {
        var completions = new List<Task?>();
        var targets = new List<WaitHandle?>();
        var mappings = new List<int>();

        for (int i = 0; i < calls.Count; i++)
        {
            if (calls[i] is IAsyncCallEx callEx)
            {
                completions.Add(callEx.Completion);
                targets.Add(null);
                mappings.Add(i);
            }
        }
        if (!AreWaitHandlesValid(handles))
            return WaitFailed;
        for (int i = 0; i < handles.Count; i++)
        {
            completions.Add(null);
            targets.Add(handles[i]);
            mappings.Add(calls.Count + i);
        }

        int includedCount = mappings.Count;
        if (includedCount == 0)
            return WaitObject0;

        var active = new List<int>(includedCount);
        for (int i = 0; i < includedCount; i++)
            active.Add(i);
        int firstFinished = -1;

        uint Scan(out bool finished)
        {
            finished = false;
            while (active.Count > 0)
            {
                int signaledPosition = -1;
                for (int position = 0; position < active.Count; position++)
                {
                    int index = active[position];
                    if (completions[index] is Task completion)
                    {
                        if (!completion.IsCompleted)
                            continue;
                        signaledPosition = position;
                        break;
                    }

                    try
                    {
                        if (!targets[index]!.WaitOne(0))
                            continue;
                        signaledPosition = position;
                        break;
                    }
                    catch (AbandonedMutexException)
                    {
                        // Delphi keeps the original Mapping array while compacting
                        // its wait handles, then looks up the compacted index.
                        return WaitAbandoned0 + (uint)mappings[position];
                    }
                    catch (Exception ex) when (ex is ArgumentException or ObjectDisposedException)
                    {
                        return WaitFailed;
                    }
                }

                if (signaledPosition < 0)
                    return WaitTimeout;
                if (firstFinished < 0)
                    firstFinished = signaledPosition;
                active.RemoveAt(signaledPosition);
            }

            finished = true;
            return WaitObject0 + (uint)mappings[firstFinished];
        }

        IAsyncCallClock? clock = null;
        long started = 0;
        if (idleAction is null)
        {
            clock = WaitClock;
            started = clock.GetTimestamp();
        }

        while (true)
        {
            uint scanResult = Scan(out bool finished);
            if (finished || scanResult != WaitTimeout)
                return scanResult;

            if (idleAction is not null)
            {
                if (millisecondsTimeout == 0)
                    return WaitTimeout;
                idleAction();
                scanResult = Scan(out finished);
                return finished || scanResult != WaitTimeout
                    ? scanResult
                    : (uint)includedCount;
            }

            if (millisecondsTimeout != Timeout.Infinite &&
                clock!.GetElapsedMilliseconds(started) >= millisecondsTimeout)
                return WaitTimeout;
            clock!.WaitForNextTick();
        }
    }

    private static int CountIncludedWaitObjects(IReadOnlyList<IAsyncCall> calls,
        IReadOnlyList<WaitHandle> handles)
    {
        int count = handles.Count;
        for (int i = 0; i < calls.Count; i++)
            if (calls[i] is IAsyncCallEx)
                count++;
        return count;
    }

    private static uint WaitWithoutMessages(IReadOnlyList<IAsyncCall> calls,
        IReadOnlyList<WaitHandle> handles, bool waitAll, int millisecondsTimeout)
    {
        IAsyncCallClock clock = WaitClock;
        long started = clock.GetTimestamp();
        int firstWaitAllMapping = waitAll ? FindFirstWaitAllMapping(calls, handles) : -1;
        while (true)
        {
            if (waitAll)
            {
                bool callsReady = true;
                for (int i = 0; i < calls.Count; i++)
                {
                    if (!IsCallSignaled(calls[i]))
                    {
                        callsReady = false;
                        break;
                    }
                }
                if (callsReady)
                {
                    if (handles.Count == 0)
                        return WaitObject0 + (uint)Math.Max(firstWaitAllMapping, 0);
                    uint handleResult = WaitAllHandles(handles, firstWaitAllMapping,
                        millisecondsTimeout == Timeout.Infinite);
                    if (handleResult != WaitTimeout)
                        return handleResult;
                }
            }
            else
            {
                for (int i = 0; i < calls.Count; i++)
                    if (IsCallSignaled(calls[i]))
                        return WaitObject0 + (uint)i;
                for (int i = 0; i < handles.Count; i++)
                {
                    uint handleResult = WaitAnyHandle(handles[i], calls.Count + i);
                    if (handleResult != WaitTimeout)
                        return handleResult;
                }
            }

            if (millisecondsTimeout != Timeout.Infinite &&
                clock.GetElapsedMilliseconds(started) >= millisecondsTimeout)
                return WaitTimeout;
            clock.WaitForNextTick();
        }
    }

    private static bool IsCallSignaled(IAsyncCall? call)
    {
        if (call is null || call is not IAsyncCallEx callEx)
            return true;
        return callEx.Completion is { IsCompleted: true };
    }

    private static int FindImmediateWaitAnyIndex(IReadOnlyList<IAsyncCall> calls)
    {
        for (int i = 0; i < calls.Count; i++)
        {
            if (calls[i] is IAsyncCallEx callEx)
                _ = callEx.Completion;
            else
                return i;
        }
        return -1;
    }

    private static int FindFirstWaitAllMapping(IReadOnlyList<IAsyncCall> calls,
        IReadOnlyList<WaitHandle> handles)
    {
        for (int i = 0; i < calls.Count; i++)
            if (calls[i] is IAsyncCallEx)
                return i;
        return handles.Count > 0 ? calls.Count : -1;
    }

    private static void PumpUntilCompletionEvent(IAsyncCall call, Action idleAction)
    {
        idleAction();
        IAsyncCallClock clock = WaitClock;
        while (!IsCallSignaled(call))
        {
            clock.WaitForNextTick();
            if (IsCallSignaled(call))
                break;
            idleAction();
        }
    }

    private static uint WaitAllHandles(IReadOnlyList<WaitHandle> handles, int firstMappedIndex,
        bool waitInfinite)
    {
        if (firstMappedIndex < 0)
            firstMappedIndex = 0;
        WaitHandle[] waitHandles = CopyHandles(handles);
        try
        {
            bool allSignaled = WaitHandle.WaitAll(waitHandles, 0);
            if (!allSignaled)
            {
                // The managed zero-time WaitAll can report timeout once for a
                // freshly abandoned mutex. Recheck without consuming signals.
                allSignaled = WaitHandle.WaitAll(waitHandles, 0);
            }
            return allSignaled
                ? WaitObject0 + (uint)firstMappedIndex
                : WaitTimeout;
        }
        catch (AbandonedMutexException)
        {
            // WaitForMultipleObjects(WaitAll=True) reports WAIT_ABANDONED_0
            // without a handle index; Delphi maps offset zero via Mapping[0].
            return WaitAbandoned0 + (uint)firstMappedIndex;
        }
        catch (NotSupportedException)
        {
            // WaitHandle.WaitAll is rejected on STA threads. An infinite wait
            // can consume handles one by one without losing a timeout signal.
            return waitInfinite
                ? WaitAllHandlesSequentially(handles, firstMappedIndex)
                : WaitFailed;
        }
        catch (Exception ex) when (ex is ArgumentException or ObjectDisposedException)
        {
            return WaitFailed;
        }
    }

    private static uint WaitAllHandlesSequentially(IReadOnlyList<WaitHandle> handles, int firstMappedIndex)
    {
        if (!AreWaitHandlesValid(handles))
            return WaitFailed;
        bool abandoned = false;
        for (int i = 0; i < handles.Count; i++)
        {
            try
            {
                handles[i].WaitOne();
            }
            catch (AbandonedMutexException)
            {
                abandoned = true;
            }
            catch (Exception ex) when (ex is ArgumentException or ObjectDisposedException)
            {
                return WaitFailed;
            }
        }
        return abandoned
            ? WaitAbandoned0 + (uint)firstMappedIndex
            : WaitObject0 + (uint)firstMappedIndex;
    }

    private static uint WaitAnyHandle(WaitHandle? handle, int mappedIndex)
    {
        if (handle is null)
            return WaitFailed;
        try
        {
            return handle.WaitOne(0) ? WaitObject0 + (uint)mappedIndex : WaitTimeout;
        }
        catch (AbandonedMutexException)
        {
            return WaitAbandoned0 + (uint)mappedIndex;
        }
        catch (Exception ex) when (ex is ArgumentException or ObjectDisposedException)
        {
            return WaitFailed;
        }
    }

    private static bool AreWaitHandlesValid(IReadOnlyList<WaitHandle> handles)
    {
        var seen = new HashSet<IntPtr>();
        for (int i = 0; i < handles.Count; i++)
        {
            WaitHandle? handle = handles[i];
            if (handle is null)
                return false;
            try
            {
                var safe = handle.SafeWaitHandle;
                if (safe is null || safe.IsClosed || safe.IsInvalid)
                    return false;
                IntPtr value = safe.DangerousGetHandle();
                if (value == IntPtr.Zero || value == new IntPtr(-1) || !seen.Add(value))
                    return false;
            }
            catch (ObjectDisposedException)
            {
                return false;
            }
        }
        return true;
    }

    private static WaitHandle[] CopyHandles(IReadOnlyList<WaitHandle> handles)
    {
        var result = new WaitHandle[handles.Count];
        for (int i = 0; i < handles.Count; i++)
            result[i] = handles[i];
        return result;
    }

    private static (SynchronizationContext Context, int MainThreadId) GetMainThread()
    {
        lock (MainThreadGate)
        {
            if (_mainContext is null)
                throw new EAsyncCallError("CaptureMainThread must be called before UI-thread dispatch.");
            return (_mainContext, _mainThreadId);
        }
    }

    internal static void ShutdownForValidation() => Scheduler.Shutdown();
}

public interface IAsyncRunnable
{
    void AsyncRun();
}

/// <summary>Generic convenience facade corresponding to Delphi TAsyncCalls.</summary>
public static class TAsyncCalls
{
    public static IAsyncCall Invoke<T>(Func<T, int> callback, T argument) =>
        AsyncCalls.AsyncCall(callback, argument);
    public static IAsyncCall Invoke<T>(Action<T> callback, T argument) =>
        AsyncCalls.AsyncCall(callback, argument);
    public static IAsyncCall Invoke<T1, T2>(Func<T1, T2, int> callback, T1 a1, T2 a2) =>
        AsyncCalls.AsyncCall(callback, a1, a2);
    public static IAsyncCall Invoke<T1, T2>(Action<T1, T2> callback, T1 a1, T2 a2) =>
        AsyncCalls.AsyncCall(callback, a1, a2);
    public static IAsyncCall Invoke<T1, T2, T3>(Func<T1, T2, T3, int> callback,
        T1 a1, T2 a2, T3 a3) => AsyncCalls.AsyncCall(callback, a1, a2, a3);
    public static IAsyncCall Invoke<T1, T2, T3>(Action<T1, T2, T3> callback,
        T1 a1, T2 a2, T3 a3) => AsyncCalls.AsyncCall(callback, a1, a2, a3);
    public static IAsyncCall Invoke<T1, T2, T3, T4>(Func<T1, T2, T3, T4, int> callback,
        T1 a1, T2 a2, T3 a3, T4 a4) => AsyncCalls.AsyncCall(callback, a1, a2, a3, a4);
    public static IAsyncCall Invoke<T1, T2, T3, T4>(Action<T1, T2, T3, T4> callback,
        T1 a1, T2 a2, T3 a3, T4 a4) => AsyncCalls.AsyncCall(callback, a1, a2, a3, a4);
    public static IAsyncCall Invoke(Func<int> callback) => AsyncCalls.AsyncCall(callback);
    public static IAsyncCall Invoke(Action callback) => AsyncCalls.AsyncCall(callback);
    public static void VclSync(Action callback) => AsyncCalls.VclSync(callback);
    public static IAsyncCall VclInvoke(Action callback) => AsyncCalls.VclInvoke(callback);
    public static void MsgExec(IAsyncCall call, Action? idleAction = null) =>
        AsyncCalls.MsgExec(call, idleAction);
}
