// First-party C# port of the subset of AsyncCalls.pas used by the .NET migration.
// The Pascal unit is MPL 1.1; see the source file for the original license notice.
//
// .NET cannot reproduce Delphi's x86 stack-switching local-function calls or
// its hidden Win32 message window. Local functions are ordinary captured C#
// delegates here; UI work is marshalled through an explicitly captured
// SynchronizationContext. Calls are not automatically synchronized from a
// finalizer, unlike Delphi interface release.

using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

public sealed class AsyncCallError : InvalidOperationException
{
    public AsyncCallError(string message) : base(message) { }
}

public interface IAsyncCall
{
    int Sync();
    bool Finished();
    int ReturnValue();
    bool Canceled();
    void ForceDifferentThread();
    void CancelInvocation();
    void Forget();
}

/// <summary>Extended wait API, corresponding to AsyncCalls.pas's internal interface.</summary>
public interface IAsyncCallEx : IAsyncCall
{
    WaitHandle GetEvent();
    bool SyncInThisThreadIfPossible();
}

public interface IAsyncRunnable
{
    void AsyncRun();
}

public delegate int AsyncRefFunc<T>(ref T argument);

/// <summary>
/// Shared bounded scheduler and asynchronous-call facade. Arguments are held
/// by the delegate closure, so reference-type arguments retain normal .NET
/// reference semantics and value-type arguments are copied when submitted.
/// </summary>
public static class AsyncCalls
{
    private const int MaximumThreads = 256;
    private static readonly object Gate = new();
    private static readonly Queue<AsyncCallHandle> Pending = new();
    private static int _activeWorkers;
    private static int _maxThreads = Math.Clamp(Environment.ProcessorCount * 4 - 2, 1, MaximumThreads);
    private static SynchronizationContext? _mainThreadContext;
    private static int _mainThreadId;

    public static void SetMaxAsyncCallThreads(int maxThreads)
    {
        if (maxThreads < 0)
            return;
        lock (Gate)
        {
            _maxThreads = Math.Min(maxThreads, MaximumThreads);
            StartWorkersLocked();
        }
    }

    public static int GetMaxAsyncCallThreads()
    {
        lock (Gate)
            return _maxThreads;
    }

    /// <summary>
    /// Capture the UI thread's synchronization context after its message loop
    /// has been initialized (for example, in a WinForms Shown handler).
    /// </summary>
    public static void CaptureMainThreadContext(SynchronizationContext? context = null)
    {
        context ??= SynchronizationContext.Current;
        if (context is null)
            throw new AsyncCallError("No SynchronizationContext is installed on this thread.");
        lock (Gate)
        {
            _mainThreadContext = context;
            _mainThreadId = Environment.CurrentManagedThreadId;
        }
    }

    public static IAsyncCall AsyncCall<T>(Func<T, int> procedure, T argument)
    {
        ArgumentNullException.ThrowIfNull(procedure);
        return Schedule(() => procedure(argument));
    }

    public static IAsyncCall AsyncCall<T>(Action<T> procedure, T argument)
    {
        ArgumentNullException.ThrowIfNull(procedure);
        return Schedule(() => { procedure(argument); return 0; });
    }

    public static IAsyncCall AsyncCall(Func<int> function)
    {
        ArgumentNullException.ThrowIfNull(function);
        return Schedule(function);
    }

    public static IAsyncCall AsyncCall(Action procedure)
    {
        ArgumentNullException.ThrowIfNull(procedure);
        return Schedule(() => { procedure(); return 0; });
    }

    public static IAsyncCall AsyncCall(IAsyncRunnable runnable)
    {
        ArgumentNullException.ThrowIfNull(runnable);
        return Schedule(() => { runnable.AsyncRun(); return 0; });
    }

    public static IAsyncCall AsyncExec(Action<object?> method, object? argument, Action? idleMessageMethod = null)
    {
        ArgumentNullException.ThrowIfNull(method);
        var call = Schedule(() => { method(argument); return 0; });
        MsgExec(call, idleMessageMethod);
        return call;
    }

    /// <summary>
    /// C# closures provide the local-function capture supported by the x86
    /// Delphi implementation without stack switching.
    /// </summary>
    public static IAsyncCall LocalAsyncCall(Func<int> localFunction) => AsyncCall(localFunction);
    public static IAsyncCall LocalAsyncCallEx(Func<nint, int> localFunction, nint parameter) =>
        AsyncCall(localFunction, parameter);

    public static void LocalAsyncExec(Func<int> localFunction, Action? idleMessageMethod = null) =>
        MsgExec(AsyncCall(localFunction), idleMessageMethod);

    /// <summary>
    /// Pointer-like Delphi ref-record calls are represented by a mutable box;
    /// the caller can read the modified value after Sync().
    /// </summary>
    public static IAsyncCall AsyncCallEx<T>(AsyncRefFunc<T> procedure, AsyncValue<T> argument)
    {
        ArgumentNullException.ThrowIfNull(procedure);
        ArgumentNullException.ThrowIfNull(argument);
        return Schedule(() => procedure(ref argument.Value));
    }

    public static IAsyncCall AsyncCallVar<T>(Func<T, int> function, T argument) => AsyncCall(function, argument);
    public static IAsyncCall AsyncCallVar<T>(Action<T> procedure, T argument) => AsyncCall(procedure, argument);

    public static IAsyncCall LocalAsyncVclCall(Func<nint, nint> procedure, nint parameter = 0)
    {
        ArgumentNullException.ThrowIfNull(procedure);
        return Schedule(() => (int)LocalVclCall(procedure, parameter));
    }

    public static nint LocalVclCall(Func<nint, nint> procedure, nint parameter = 0)
    {
        ArgumentNullException.ThrowIfNull(procedure);
        SynchronizationContext? context;
        int mainThreadId;
        lock (Gate)
        {
            context = _mainThreadContext;
            mainThreadId = _mainThreadId;
        }
        if (context is null)
            throw new AsyncCallError("CaptureMainThreadContext must be called before UI synchronization.");
        if (Environment.CurrentManagedThreadId == mainThreadId)
            return procedure(parameter);

        nint result = 0;
        ExceptionDispatchInfo? error = null;
        context.Send(_ =>
        {
            try { result = procedure(parameter); }
            catch (Exception ex) { error = ExceptionDispatchInfo.Capture(ex); }
        }, null);
        error?.Throw();
        return result;
    }

    public static void VclSync(Action procedure)
    {
        ArgumentNullException.ThrowIfNull(procedure);
        SynchronizationContext? context;
        int mainThreadId;
        lock (Gate)
        {
            context = _mainThreadContext;
            mainThreadId = _mainThreadId;
        }
        if (context is null)
            throw new AsyncCallError("CaptureMainThreadContext must be called before UI synchronization.");
        if (Environment.CurrentManagedThreadId == mainThreadId)
            procedure();
        else
            context.Send(_ => procedure(), null);
    }

    public static IAsyncCall VclInvoke(Action procedure)
    {
        ArgumentNullException.ThrowIfNull(procedure);

        int mainThreadId;
        lock (Gate)
            mainThreadId = _mainThreadId;

        // Delphi executes VCLInvoke immediately when it is already on the
        // main thread and returns a completed call for the result.
        if (mainThreadId != 0 && Environment.CurrentManagedThreadId == mainThreadId)
        {
            procedure();
            return AsyncCallHandle.CreateCompleted(0);
        }

        return Schedule(() => { VclSync(procedure); return 0; });
    }

    /// <summary>
    /// Waits while invoking the optional idle callback. The callback is the
    /// host application's explicit message-pump adapter; this class does not
    /// call Application.DoEvents implicitly.
    /// </summary>
    public static void MsgExec(IAsyncCall asyncCall, Action? idleMessageMethod)
    {
        ArgumentNullException.ThrowIfNull(asyncCall);
        int mainThreadId;
        lock (Gate)
            mainThreadId = _mainThreadId;
        if (idleMessageMethod is null || Environment.CurrentManagedThreadId != mainThreadId)
        {
            asyncCall.Sync();
            return;
        }
        if (asyncCall is IAsyncCallEx callEx)
            callEx.ForceDifferentThread();
        while (!asyncCall.Finished())
        {
            idleMessageMethod();
            Thread.Sleep(1);
        }
        asyncCall.Sync();
    }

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

        int waitObjectCount = calls.Count + handles.Count;
        if (waitObjectCount == 0 || waitObjectCount > 61)
            return 0xFFFFFFFFu;

        if (waitAll && millisecondsTimeout == Timeout.Infinite && Environment.CurrentManagedThreadId != _mainThreadId)
        {
            foreach (IAsyncCall call in calls)
                call.Sync();
            if (handles.Count > 0)
                WaitHandle.WaitAll(handles.ToArray());
            return 0;
        }

        var waitHandles = new WaitHandle[calls.Count + handles.Count];
        for (var i = 0; i < calls.Count; i++)
        {
            if (calls[i] is not IAsyncCallEx callEx)
                throw new ArgumentException("Each call must implement IAsyncCallEx.", nameof(calls));
            waitHandles[i] = callEx.GetEvent();
        }
        for (var i = 0; i < handles.Count; i++)
            waitHandles[calls.Count + i] = handles[i] ?? throw new ArgumentException("A wait handle is null.", nameof(handles));
        var started = Environment.TickCount64;
        if (!waitAll)
        {
            var index = WaitHandle.WaitAny(waitHandles, millisecondsTimeout);
            return index == WaitHandle.WaitTimeout ? (uint)WaitHandle.WaitTimeout : (uint)index;
        }

        for (var i = 0; i < waitHandles.Length; i++)
        {
            var remaining = millisecondsTimeout == Timeout.Infinite
                ? Timeout.Infinite
                : Math.Max(0, millisecondsTimeout - (int)Math.Min(int.MaxValue, Environment.TickCount64 - started));
            if (!waitHandles[i].WaitOne(remaining))
                return (uint)WaitHandle.WaitTimeout;
        }
        return 0;
    }

    public static uint MsgAsyncMultiSync(IReadOnlyList<IAsyncCall> calls, bool waitAll,
        int millisecondsTimeout, uint wakeMask, Action? idleMessageMethod = null)
    {
        _ = wakeMask; // Win32 queue masks are represented by the host callback.
        return MsgAsyncMultiSyncEx(calls, Array.Empty<WaitHandle>(), waitAll, millisecondsTimeout, idleMessageMethod);
    }

    public static uint MsgAsyncMultiSyncEx(IReadOnlyList<IAsyncCall> calls, IReadOnlyList<WaitHandle> handles,
        bool waitAll, int millisecondsTimeout, Action? idleMessageMethod = null)
    {
        if (idleMessageMethod is null)
            return AsyncMultiSyncEx(calls, handles, waitAll, millisecondsTimeout);

        int waitObjectCount = calls.Count + handles.Count;
        if (waitObjectCount == 0 || waitObjectCount > 61)
            return 0xFFFFFFFFu;

        var started = Environment.TickCount64;
        while (true)
        {
            var result = AsyncMultiSyncEx(calls, handles, waitAll: false, millisecondsTimeout: 0);
            if (!waitAll && result != (uint)WaitHandle.WaitTimeout)
                return result;
            if (waitAll && calls.All(call => call.Finished()) && handles.All(handle => handle.WaitOne(0)))
                return 0;
            if (millisecondsTimeout != Timeout.Infinite && Environment.TickCount64 - started >= millisecondsTimeout)
                return (uint)WaitHandle.WaitTimeout;
            idleMessageMethod();
            Thread.Sleep(1);
        }
    }

    /// <summary>Stack-switching Delphi helpers have no safe managed equivalent.</summary>
    [Obsolete("Delphi's x86 stack-switching main-thread helpers are not supported in managed code.")]
    public static void EnterMainThread() => throw new PlatformNotSupportedException(
        "Use VclSync or LocalVclCall with a captured SynchronizationContext.");

    [Obsolete("Delphi's x86 stack-switching main-thread helpers are not supported in managed code.")]
    public static void LeaveMainThread() => throw new PlatformNotSupportedException(
        "Use VclSync or LocalVclCall with a captured SynchronizationContext.");

    private static AsyncCallHandle Schedule(Func<int> callback)
    {
        var call = new AsyncCallHandle(callback);
        var runSynchronously = false;
        lock (Gate)
        {
            if (_maxThreads == 0)
                runSynchronously = true;
            else
            {
                Pending.Enqueue(call);
                StartWorkersLocked();
            }
        }
        if (runSynchronously)
        {
            call.ExecuteInline();
            call.Sync(); // preserve synchronous-mode exception propagation
        }
        return call;
    }

    private static bool TryRunInline(AsyncCallHandle call)
    {
        if (call.MustRunOnWorker || !call.TryStart())
            return false;
        lock (Gate)
        {
            if (Pending.Count > 0)
            {
                var retained = new Queue<AsyncCallHandle>(Pending.Count);
                while (Pending.TryDequeue(out var queued))
                    if (!ReferenceEquals(queued, call)) retained.Enqueue(queued);
                while (retained.TryDequeue(out var queued)) Pending.Enqueue(queued);
            }
        }
        call.ExecuteStarted();
        return true;
    }

    private static void RemoveCanceled(AsyncCallHandle call)
    {
        lock (Gate)
        {
            if (Pending.Count == 0)
                return;
            var retained = new Queue<AsyncCallHandle>(Pending.Count);
            while (Pending.TryDequeue(out var queued))
                if (!ReferenceEquals(queued, call)) retained.Enqueue(queued);
            while (retained.TryDequeue(out var queued)) Pending.Enqueue(queued);
            StartWorkersLocked();
        }
    }

    private static void StartWorkersLocked()
    {
        while (_activeWorkers < _maxThreads && Pending.TryDequeue(out var call))
        {
            if (call.IsFinished)
                continue;
            _activeWorkers++;
            _ = Task.Run(() =>
            {
                try
                {
                    if (call.TryStart())
                        call.ExecuteStarted();
                }
                finally
                {
                    lock (Gate)
                    {
                        _activeWorkers--;
                        StartWorkersLocked();
                    }
                }
            });
        }
    }

    internal static void CancelPending(AsyncCallHandle call) => RemoveCanceled(call);

    internal static bool RunInlineIfPossible(AsyncCallHandle call) => TryRunInline(call);
}

/// <summary>Mutable storage used where Delphi accepted a var-record argument.</summary>
public sealed class AsyncValue<T>
{
    public AsyncValue(T value) => Value = value;
    public T Value;
}

internal sealed class AsyncCallHandle : IAsyncCallEx
{
    private const int Queued = 0;
    private const int Running = 1;
    private const int Completed = 2;
    private const int CanceledBeforeStart = 3;

    private readonly Func<int> _callback;
    private readonly TaskCompletionSource<int> _completion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ManualResetEvent _finished = new(false);
    private ExceptionDispatchInfo? _fatalException;
    private int _state;
    private int _forceDifferentThread;
    private int _forgotten;

    public AsyncCallHandle(Func<int> callback) => _callback = callback;

    public static AsyncCallHandle CreateCompleted(int result)
    {
        var call = new AsyncCallHandle(() => result);
        Volatile.Write(ref call._state, Completed);
        call._completion.TrySetResult(result);
        call._finished.Set();
        return call;
    }

    public bool MustRunOnWorker => Volatile.Read(ref _forceDifferentThread) != 0;
    public bool IsFinished => Volatile.Read(ref _state) >= Completed;

    public bool TryStart() => Interlocked.CompareExchange(ref _state, Running, Queued) == Queued;

    public void ExecuteInline()
    {
        if (TryStart())
            ExecuteStarted();
    }

    public void ExecuteStarted()
    {
        try
        {
            var result = _callback();
            Volatile.Write(ref _state, Completed);
            _completion.TrySetResult(result);
        }
        catch (Exception ex)
        {
            Volatile.Write(ref _fatalException, ExceptionDispatchInfo.Capture(ex));
            Volatile.Write(ref _state, Completed);
            _completion.TrySetResult(0);
        }
        finally
        {
            _finished.Set();
        }
    }

    public int Sync()
    {
        CheckNotForgotten();
        if (!MustRunOnWorker)
            AsyncCalls.RunInlineIfPossible(this);
        return GetResultAndThrowOnce();
    }

    public bool Finished()
    {
        CheckNotForgotten();
        return IsFinished;
    }

    public int ReturnValue()
    {
        CheckNotForgotten();
        if (!IsFinished)
            throw new AsyncCallError("The asynchronous call is not finished yet.");
        return GetResultAndThrowOnce();
    }

    public bool Canceled()
    {
        CheckNotForgotten();
        return Volatile.Read(ref _state) == CanceledBeforeStart;
    }

    public void ForceDifferentThread()
    {
        CheckNotForgotten();
        Volatile.Write(ref _forceDifferentThread, 1);
    }

    public void CancelInvocation()
    {
        CheckNotForgotten();
        if (Interlocked.CompareExchange(ref _state, CanceledBeforeStart, Queued) == Queued)
        {
            _completion.TrySetResult(0);
            _finished.Set();
            AsyncCalls.CancelPending(this);
        }
    }

    public void Forget()
    {
        CheckNotForgotten();
        Volatile.Write(ref _forceDifferentThread, 1);
        Volatile.Write(ref _forgotten, 1);
    }

    public WaitHandle GetEvent()
    {
        CheckNotForgotten();
        return _finished;
    }

    public bool SyncInThisThreadIfPossible()
    {
        CheckNotForgotten();
        if (IsFinished)
            return true;
        return !MustRunOnWorker && AsyncCalls.RunInlineIfPossible(this);
    }

    private void CheckNotForgotten()
    {
        if (Volatile.Read(ref _forgotten) != 0)
            throw new AsyncCallError("Forget was called; this handle is no longer connected to its call.");
    }

    private int GetResultAndThrowOnce()
    {
        int result = _completion.Task.GetAwaiter().GetResult();
        Interlocked.Exchange(ref _fatalException, null)?.Throw();
        return result;
    }
}

/// <summary>Small compatibility facade mirroring Delphi's TAsyncCalls helpers.</summary>
public static class TAsyncCalls
{
    public static IAsyncCall Invoke<T>(Func<T, int> procedure, T argument) => AsyncCalls.AsyncCall(procedure, argument);
    public static IAsyncCall Invoke<T>(Action<T> procedure, T argument) => AsyncCalls.AsyncCall(procedure, argument);
    public static IAsyncCall Invoke(Func<int> function) => AsyncCalls.AsyncCall(function);
    public static IAsyncCall Invoke(Action procedure) => AsyncCalls.AsyncCall(procedure);
    public static void VCLSync(Action procedure) => AsyncCalls.VclSync(procedure);
    public static IAsyncCall VCLInvoke(Action procedure) => AsyncCalls.VclInvoke(procedure);
    public static void MsgExec(IAsyncCall asyncCall, Action? idleMessageMethod) => AsyncCalls.MsgExec(asyncCall, idleMessageMethod);
}
