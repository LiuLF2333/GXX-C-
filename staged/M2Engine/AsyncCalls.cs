using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.ExceptionServices;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Managed port of the reusable parts of the Delphi AsyncCalls unit.
/// The original unit depends on Win32 event handles, VCL message dispatch,
/// COM apartment setup, and x86 stack-frame assembly. Those implementation
/// details are expressed here using Tasks, a managed worker queue, and an
/// optional SynchronizationContext captured from the UI thread.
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

internal enum AsyncCallState
{
    Queued,
    Running,
    Completed,
    Canceled
}

internal sealed class AsyncCallWork
{
    private readonly object _gate = new();
    private readonly Func<int> _callback;
    private readonly TaskCompletionSource<int> _completion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private AsyncCallState _state = AsyncCallState.Queued;
    private ExceptionDispatchInfo? _error;
    private bool _forceDifferentThread;

    internal AsyncCallWork(Func<int> callback) => _callback = callback;

    internal Task<int> Completion => _completion.Task;
    internal bool ForceDifferentThreadRequested { get { lock (_gate) return _forceDifferentThread; } }
    internal bool IsQueued { get { lock (_gate) return _state == AsyncCallState.Queued; } }
    internal bool IsFinished { get { lock (_gate) return _state is AsyncCallState.Completed or AsyncCallState.Canceled; } }
    internal bool IsCanceled { get { lock (_gate) return _state == AsyncCallState.Canceled; } }

    internal void ForceDifferentThread()
    {
        lock (_gate)
        {
            if (_state == AsyncCallState.Queued)
                _forceDifferentThread = true;
        }
    }

    internal bool Cancel()
    {
        lock (_gate)
        {
            if (_state != AsyncCallState.Queued)
                return false;
            _state = AsyncCallState.Canceled;
        }
        _completion.TrySetResult(0);
        return true;
    }

    internal bool TryStart()
    {
        lock (_gate)
        {
            if (_state != AsyncCallState.Queued)
                return false;
            _state = AsyncCallState.Running;
            return true;
        }
    }

    internal int Execute()
    {
        if (!TryStart())
            return Completion.IsCompletedSuccessfully ? Completion.Result : 0;

        var result = 0;
        try
        {
            result = _callback();
        }
        catch (Exception ex)
        {
            _error = ExceptionDispatchInfo.Capture(ex);
        }
        finally
        {
            lock (_gate)
                _state = AsyncCallState.Completed;
            _completion.TrySetResult(result);
        }
        return result;
    }

    internal int GetResult(bool wait)
    {
        if (!wait && !Completion.IsCompleted)
            throw new EAsyncCallError("The asynchronous call is not finished yet");
        var result = Completion.GetAwaiter().GetResult();
        _error?.Throw();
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

    private AsyncCallWork Work => _work ?? throw new EAsyncCallError(
        "IAsyncCall.Forget was called. The interface is no longer connected to the asynchronous call.");

    public int Sync()
    {
        var work = Work;
        if (!work.IsFinished && !work.ForceDifferentThreadRequested &&
            _scheduler?.TryRunInline(work) == true)
            return work.GetResult(wait: true);
        return work.GetResult(wait: true);
    }

    public bool Finished => Work.IsFinished;

    public int ReturnValue => Work.GetResult(wait: false);

    public bool Canceled => Work.IsCanceled;

    public void ForceDifferentThread() => Work.ForceDifferentThread();

    public void CancelInvocation()
    {
        var work = Work;
        if (work.Cancel())
            _scheduler?.Wake();
    }

    public void Forget() => Interlocked.Exchange(ref _work, null);

    Task IAsyncCallEx.Completion => Work.Completion;

    bool IAsyncCallEx.SyncInThisThreadIfPossible()
    {
        var work = Work;
        if (work.IsFinished)
            return true;
        return !work.ForceDifferentThreadRequested && _scheduler?.TryRunInline(work) == true;
    }
}

internal sealed class CompletedAsyncCall : IAsyncCall, IAsyncCallEx
{
    private readonly int _value;
    private readonly ExceptionDispatchInfo? _error;
    private bool _forgotten;

    internal CompletedAsyncCall(int value, Exception? error = null)
    {
        _value = value;
        _error = error is null ? null : ExceptionDispatchInfo.Capture(error);
    }

    private void Check() { if (_forgotten) throw new EAsyncCallError("IAsyncCall.Forget was called."); }
    public int Sync() { Check(); _error?.Throw(); return _value; }
    public bool Finished { get { Check(); return true; } }
    public int ReturnValue { get { Check(); _error?.Throw(); return _value; } }
    public bool Canceled { get { Check(); return false; } }
    public void ForceDifferentThread() => Check();
    public void CancelInvocation() => Check();
    public void Forget() => _forgotten = true;
    Task IAsyncCallEx.Completion => Task.CompletedTask;
    bool IAsyncCallEx.SyncInThisThreadIfPossible() { Check(); return true; }
}

/// <summary>
/// Lazily starts managed workers up to the configured limit, consumes FIFO work,
/// and lets Sync execute a queued callback inline unless ForceDifferentThread was set.
/// </summary>
internal sealed class AsyncCallScheduler
{
    private readonly object _gate = new();
    private readonly Queue<AsyncCallWork> _queue = new();
    private readonly SemaphoreSlim _wake = new(0);
    private readonly HashSet<Task> _workers = new();
    private int _maximum = Math.Clamp(Environment.ProcessorCount * 4 - 2, 1, 256);
    private bool _disposing;

    internal int Maximum
    {
        get { lock (_gate) return _maximum; }
        set
        {
            if (value < 0) return;
            lock (_gate) _maximum = Math.Min(value, 256);
            StartWorkersIfNeeded();
        }
    }

    internal IAsyncCall QueueCall(Func<int> callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var work = new AsyncCallWork(callback);
        lock (_gate)
        {
            if (_disposing) throw new EAsyncCallError("The asynchronous call scheduler is shutting down.");
            if (_maximum == 0)
            {
                // Execute synchronously, as Delphi does when its pool is disabled.
                var value = callback();
                return new CompletedAsyncCall(value);
            }
            _queue.Enqueue(work);
        }
        StartWorkersIfNeeded();
        _wake.Release();
        return new AsyncCallHandle(work, this);
    }

    private void StartWorkersIfNeeded()
    {
        lock (_gate)
        {
            while (!_disposing && _queue.Count > _workers.Count && _workers.Count < _maximum)
            {
                Task worker = Task.Run(WorkerLoop);
                _workers.Add(worker);
                _ = worker.ContinueWith(t => WorkerEnded(t), CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }
        }
    }

    private void WorkerEnded(Task worker)
    {
        lock (_gate) _workers.Remove(worker);
        StartWorkersIfNeeded();
    }

    private async Task WorkerLoop()
    {
        while (true)
        {
            AsyncCallWork? work;
            lock (_gate)
            {
                if (_disposing || _workers.Count > _maximum)
                    return;
                work = _queue.Count > 0 ? _queue.Dequeue() : null;
                if (work is null)
                    return;
            }
            work.Execute();
            // Give queued calls a chance to be claimed by another worker.
            lock (_gate)
                if (_queue.Count == 0)
                    return;
        }
    }

    internal bool TryRunInline(AsyncCallWork work)
    {
        lock (_gate)
        {
            if (!work.IsQueued || !_queue.Contains(work))
                return false;
            var remaining = _queue.Where(item => !ReferenceEquals(item, work)).ToArray();
            _queue.Clear();
            foreach (var item in remaining) _queue.Enqueue(item);
        }
        work.Execute();
        StartWorkersIfNeeded();
        return true;
    }

    internal void Wake()
    {
        try { _wake.Release(); } catch (SemaphoreFullException) { }
        StartWorkersIfNeeded();
    }

    internal void Dispose()
    {
        AsyncCallWork[] pending;
        lock (_gate)
        {
            if (_disposing) return;
            _disposing = true;
            pending = _queue.ToArray();
            _queue.Clear();
        }
        foreach (var work in pending) work.Cancel();
        _wake.Dispose();
    }
}

/// <summary>Static façade corresponding to Delphi SetMaxAsyncCallThreads/AsyncCall.</summary>
public static class AsyncCalls
{
    private const int MaximumAsyncWaitObjects = 61;

    private static readonly AsyncCallScheduler Scheduler = new();
    private static SynchronizationContext? _mainContext;
    private static int _mainThreadId;

    /// <summary>Call on the UI thread to enable VCLSync/VCLInvoke-style dispatch.</summary>
    public static void CaptureMainThread(SynchronizationContext? context = null)
    {
        _mainContext = context ?? SynchronizationContext.Current
            ?? throw new EAsyncCallError("No UI SynchronizationContext is available.");
        _mainThreadId = Environment.CurrentManagedThreadId;
    }

    public static void SetMaxAsyncCallThreads(int maxThreads) => Scheduler.Maximum = maxThreads;
    public static int GetMaxAsyncCallThreads() => Scheduler.Maximum;

    public static IAsyncCall AsyncCall<TArg>(Func<TArg, int> callback, TArg argument) =>
        Scheduler.QueueCall(() => callback(argument));

    public static IAsyncCall AsyncCall<TArg>(Action<TArg> callback, TArg argument) =>
        Scheduler.QueueCall(() => { callback(argument); return 0; });

    public static IAsyncCall AsyncCall(Func<int> callback) => Scheduler.QueueCall(callback);
    public static IAsyncCall AsyncCall(Action callback) =>
        Scheduler.QueueCall(() => { callback(); return 0; });

    public static IAsyncCall AsyncCall<T1, T2>(Func<T1, T2, int> callback, T1 arg1, T2 arg2) =>
        Scheduler.QueueCall(() => callback(arg1, arg2));

    public static IAsyncCall AsyncCall<T1, T2>(Action<T1, T2> callback, T1 arg1, T2 arg2) =>
        Scheduler.QueueCall(() => { callback(arg1, arg2); return 0; });

    public static IAsyncCall AsyncCall<T1, T2, T3>(Func<T1, T2, T3, int> callback, T1 arg1, T2 arg2, T3 arg3) =>
        Scheduler.QueueCall(() => callback(arg1, arg2, arg3));

    public static IAsyncCall AsyncCall<T1, T2, T3>(Action<T1, T2, T3> callback, T1 arg1, T2 arg2, T3 arg3) =>
        Scheduler.QueueCall(() => { callback(arg1, arg2, arg3); return 0; });

    public static IAsyncCall AsyncCall<T1, T2, T3, T4>(Func<T1, T2, T3, T4, int> callback, T1 arg1, T2 arg2, T3 arg3, T4 arg4) =>
        Scheduler.QueueCall(() => callback(arg1, arg2, arg3, arg4));

    public static IAsyncCall AsyncCall<T1, T2, T3, T4>(Action<T1, T2, T3, T4> callback, T1 arg1, T2 arg2, T3 arg3, T4 arg4) =>
        Scheduler.QueueCall(() => { callback(arg1, arg2, arg3, arg4); return 0; });

    public static IAsyncCall AsyncCallVar(Func<object?, int> callback, object? argument) =>
        Scheduler.QueueCall(() => callback(argument));

    public static IAsyncCall AsyncCall(IAsyncRunnable runnable) =>
        Scheduler.QueueCall(() => { runnable.AsyncRun(); return 0; });

    public static void AsyncExec<TArg>(Action<TArg> callback, TArg argument, Action? idleAction)
    {
        var call = AsyncCall(callback, argument);
        MsgExec(call, idleAction);
    }

    public static void MsgExec(IAsyncCall call, Action? idleAction)
    {
        if (Environment.CurrentManagedThreadId == _mainThreadId && idleAction is not null)
        {
            call.ForceDifferentThread();
            idleAction();
            while (call is IAsyncCallEx ex && !ex.Completion.Wait(10)) idleAction();
            call.Sync();
        }
        else call.Sync();
    }

    public static void VclSync(Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var context = _mainContext;
        if (context is null)
            throw new EAsyncCallError("CaptureMainThread must be called before UI-thread synchronization.");
        if (Environment.CurrentManagedThreadId == _mainThreadId)
        {
            callback();
            return;
        }
        ExceptionDispatchInfo? failure = null;
        using var completed = new ManualResetEventSlim();
        context.Post(_ =>
        {
            try { callback(); } catch (Exception ex) { failure = ExceptionDispatchInfo.Capture(ex); }
            finally { completed.Set(); }
        }, null);
        completed.Wait();
        failure?.Throw();
    }

    public static IAsyncCall VclInvoke(Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var context = _mainContext;
        if (context is null)
            throw new EAsyncCallError("CaptureMainThread must be called before UI-thread dispatch.");
        if (Environment.CurrentManagedThreadId == _mainThreadId)
            return Scheduler.QueueCall(() => { callback(); return 0; });

        var work = new AsyncCallWork(() => { callback(); return 0; });
        context.Post(_ => work.Execute(), null);
        return new AsyncCallHandle(work, scheduler: null);
    }

    /// <summary>
    /// Waits for calls and optional managed handles. Returns the first signaled
    /// index, WAIT_OBJECT_0 (0), WAIT_TIMEOUT (258), or WAIT_FAILED (0xFFFFFFFF).
    /// UI message pumping must be supplied by the caller through MsgExec/idleAction.
    /// </summary>
    public static uint AsyncMultiSync(IReadOnlyList<IAsyncCall> calls, bool waitAll = true, int millisecondsTimeout = Timeout.Infinite) =>
        AsyncMultiSyncEx(calls, Array.Empty<WaitHandle>(), waitAll, millisecondsTimeout);

    public static uint AsyncMultiSyncEx(IReadOnlyList<IAsyncCall> calls, IReadOnlyList<WaitHandle> handles,
        bool waitAll = true, int millisecondsTimeout = Timeout.Infinite)
    {
        ArgumentNullException.ThrowIfNull(calls);
        ArgumentNullException.ThrowIfNull(handles);
        int waitObjectCount = calls.Count + handles.Count;
        if (waitObjectCount == 0 || waitObjectCount > MaximumAsyncWaitObjects)
            return 0xFFFFFFFFu;
        if (millisecondsTimeout < Timeout.Infinite)
            throw new ArgumentOutOfRangeException(nameof(millisecondsTimeout));

        if (waitAll && millisecondsTimeout == Timeout.Infinite &&
            Environment.CurrentManagedThreadId != _mainThreadId)
        {
            foreach (IAsyncCall call in calls)
                _ = call.Sync();
            foreach (WaitHandle handle in handles)
                handle.WaitOne();
            return 0;
        }

        var watch = Stopwatch.StartNew();
        while (true)
        {
            if (waitAll)
            {
                if (calls.All(call => call.Finished) && handles.All(handle => handle.WaitOne(0)))
                    return 0;
            }
            else
            {
                for (int i = 0; i < calls.Count; i++)
                    if (calls[i].Finished)
                        return (uint)i;
                for (int i = 0; i < handles.Count; i++)
                    if (handles[i].WaitOne(0))
                        return (uint)(calls.Count + i);
            }

            if (millisecondsTimeout != Timeout.Infinite && watch.ElapsedMilliseconds >= millisecondsTimeout)
                return 258;
            Thread.Sleep(1);
        }
    }

    public static uint MsgAsyncMultiSync(IReadOnlyList<IAsyncCall> calls, bool waitAll, int millisecondsTimeout,
        Action? idleAction)
    {
        ArgumentNullException.ThrowIfNull(calls);
        var start = Stopwatch.GetTimestamp();
        if (calls.Count == 0 || calls.Count > MaximumAsyncWaitObjects)
            return 0xFFFFFFFFu;
        while (true)
        {
            uint result = AsyncMultiSync(calls, waitAll, 10);
            if (result != 258) return result;
            idleAction?.Invoke();
            if (millisecondsTimeout != Timeout.Infinite && Stopwatch.GetElapsedTime(start).TotalMilliseconds >= millisecondsTimeout)
                return 258;
        }
    }

    public static uint MsgAsyncMultiSyncEx(IReadOnlyList<IAsyncCall> calls, IReadOnlyList<WaitHandle> handles,
        bool waitAll, int millisecondsTimeout, Action? idleAction)
    {
        ArgumentNullException.ThrowIfNull(calls);
        ArgumentNullException.ThrowIfNull(handles);
        if (calls.Count + handles.Count == 0 || calls.Count + handles.Count > MaximumAsyncWaitObjects)
            return 0xFFFFFFFFu;
        var started = Stopwatch.GetTimestamp();
        while (true)
        {
            uint result = AsyncMultiSyncEx(calls, handles, waitAll: false, millisecondsTimeout: 0);
            if (!waitAll && result != 258)
                return result;
            if (waitAll && calls.All(call => call.Finished) && handles.All(handle => handle.WaitOne(0)))
                return 0;
            idleAction?.Invoke();
            if (millisecondsTimeout != Timeout.Infinite && Stopwatch.GetElapsedTime(started).TotalMilliseconds >= millisecondsTimeout)
                return 258;
            Thread.Sleep(1);
        }
    }
}

public interface IAsyncRunnable
{
    void AsyncRun();
}

/// <summary>Generic convenience façade corresponding to Delphi TAsyncCalls.</summary>
public static class TAsyncCalls
{
    public static IAsyncCall Invoke<T>(Func<T, int> callback, T argument) => AsyncCalls.AsyncCall(callback, argument);
    public static IAsyncCall Invoke<T>(Action<T> callback, T argument) => AsyncCalls.AsyncCall(callback, argument);
    public static IAsyncCall Invoke<T1, T2>(Func<T1, T2, int> callback, T1 a1, T2 a2) => AsyncCalls.AsyncCall(callback, a1, a2);
    public static IAsyncCall Invoke<T1, T2>(Action<T1, T2> callback, T1 a1, T2 a2) => AsyncCalls.AsyncCall(callback, a1, a2);
    public static IAsyncCall Invoke<T1, T2, T3>(Func<T1, T2, T3, int> callback, T1 a1, T2 a2, T3 a3) => AsyncCalls.AsyncCall(callback, a1, a2, a3);
    public static IAsyncCall Invoke<T1, T2, T3>(Action<T1, T2, T3> callback, T1 a1, T2 a2, T3 a3) => AsyncCalls.AsyncCall(callback, a1, a2, a3);
    public static IAsyncCall Invoke<T1, T2, T3, T4>(Func<T1, T2, T3, T4, int> callback, T1 a1, T2 a2, T3 a3, T4 a4) => AsyncCalls.AsyncCall(callback, a1, a2, a3, a4);
    public static IAsyncCall Invoke<T1, T2, T3, T4>(Action<T1, T2, T3, T4> callback, T1 a1, T2 a2, T3 a3, T4 a4) => AsyncCalls.AsyncCall(callback, a1, a2, a3, a4);
    public static IAsyncCall Invoke(Func<int> callback) => AsyncCalls.AsyncCall(callback);
    public static IAsyncCall Invoke(Action callback) => AsyncCalls.AsyncCall(callback);
    public static void VclSync(Action callback) => AsyncCalls.VclSync(callback);
    public static IAsyncCall VclInvoke(Action callback) => AsyncCalls.VclInvoke(callback);
    public static void MsgExec(IAsyncCall call, Action? idleAction = null) => AsyncCalls.MsgExec(call, idleAction);
}
