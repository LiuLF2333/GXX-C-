// Port of AsyncCalls.pas (MPL 1.1), originally by Andreas Hausladen.
// Copyright (C) 2006-2016 Andreas Hausladen. All Rights Reserved.
// This managed implementation keeps the call-handle contract and bounded
// worker scheduling. Win32 message pumping, raw TVarRec/cdecl calls, and
// Delphi local-function stack switching are runtime-specific and are exposed
// as explicit .NET dispatcher/delegate boundaries instead of unsafe emulation.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GameOfGeeM2.CSharp.ClientHge;

public sealed class AsyncCallException : InvalidOperationException
{
    public AsyncCallException(string message) : base(message) { }
}

/// <summary>The public handle for a queued or completed asynchronous call.</summary>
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

/// <summary>A small equivalent of Delphi's IAsyncRunnable contract.</summary>
public interface IAsyncRunnable
{
    void AsyncRun();
}

/// <summary>
/// Optional host bridge for calls that must run on a UI thread. Applications
/// using WinForms/WPF should bind this to Control.BeginInvoke/Invoke or the
/// corresponding dispatcher. Core background calls do not require it.
/// </summary>
public interface IAsyncMainThreadDispatcher
{
    bool CheckAccess();
    void Invoke(Action action);
    void BeginInvoke(Action action);
    bool PumpOnce();
}

public static class AsyncCalls
{
    public const int MaximumAsyncWaitObjects = 61;
    public const uint WaitObject0 = 0;
    public const uint WaitTimeout = 258;
    public const uint WaitFailed = 0xFFFFFFFF;

    private static readonly AsyncCallPool Pool = new();

    /// <summary>Bind a UI dispatcher before using VclSync/VclInvoke or message-aware waits.</summary>
    public static IAsyncMainThreadDispatcher? MainThreadDispatcher { get; set; }

    public static void SetMaxAsyncCallThreads(int maxThreads) => Pool.SetMaxThreads(maxThreads);
    public static int GetMaxAsyncCallThreads() => Pool.MaxThreads;

    public static IAsyncCall AsyncCall<T>(Func<T, int> function, T argument)
    {
        ArgumentNullException.ThrowIfNull(function);
        return Pool.Create(() => function(argument));
    }

    public static IAsyncCall AsyncCall<T>(Action<T> procedure, T argument)
    {
        ArgumentNullException.ThrowIfNull(procedure);
        return Pool.Create(() => { procedure(argument); return 0; });
    }

    public static IAsyncCall AsyncCall(Func<int> function)
    {
        ArgumentNullException.ThrowIfNull(function);
        return Pool.Create(function);
    }

    public static IAsyncCall AsyncCall(Action procedure)
    {
        ArgumentNullException.ThrowIfNull(procedure);
        return Pool.Create(() => { procedure(); return 0; });
    }

    public static IAsyncCall AsyncCall<T1, T2>(Func<T1, T2, int> function, T1 arg1, T2 arg2)
    {
        ArgumentNullException.ThrowIfNull(function);
        return Pool.Create(() => function(arg1, arg2));
    }

    public static IAsyncCall AsyncCall<T1, T2>(Action<T1, T2> procedure, T1 arg1, T2 arg2)
    {
        ArgumentNullException.ThrowIfNull(procedure);
        return Pool.Create(() => { procedure(arg1, arg2); return 0; });
    }

    public static IAsyncCall AsyncCall<T1, T2, T3>(Func<T1, T2, T3, int> function, T1 arg1, T2 arg2, T3 arg3)
    {
        ArgumentNullException.ThrowIfNull(function);
        return Pool.Create(() => function(arg1, arg2, arg3));
    }

    public static IAsyncCall AsyncCall<T1, T2, T3>(Action<T1, T2, T3> procedure, T1 arg1, T2 arg2, T3 arg3)
    {
        ArgumentNullException.ThrowIfNull(procedure);
        return Pool.Create(() => { procedure(arg1, arg2, arg3); return 0; });
    }

    public static IAsyncCall AsyncCall<T1, T2, T3, T4>(Func<T1, T2, T3, T4, int> function, T1 arg1, T2 arg2, T3 arg3, T4 arg4)
    {
        ArgumentNullException.ThrowIfNull(function);
        return Pool.Create(() => function(arg1, arg2, arg3, arg4));
    }

    public static IAsyncCall AsyncCall<T1, T2, T3, T4>(Action<T1, T2, T3, T4> procedure, T1 arg1, T2 arg2, T3 arg3, T4 arg4)
    {
        ArgumentNullException.ThrowIfNull(procedure);
        return Pool.Create(() => { procedure(arg1, arg2, arg3, arg4); return 0; });
    }

    public static IAsyncCall AsyncCall(IAsyncRunnable runnable)
    {
        ArgumentNullException.ThrowIfNull(runnable);
        return AsyncCall(runnable.AsyncRun);
    }

    /// <summary>
    /// Starts a synchronous procedure on a worker while the caller invokes
    /// idleMessageMethod until it completes, matching AsyncExec's UI-friendly
    /// wait pattern. Message pumping is provided by the caller.
    /// </summary>
    public static void AsyncExec(Action<object?> method, object? argument, Action? idleMessageMethod)
    {
        ArgumentNullException.ThrowIfNull(method);
        IAsyncCall call = AsyncCall(method, argument);
        if (idleMessageMethod is null)
            return;
        call.ForceDifferentThread();
        idleMessageMethod();
        while (!call.Finished)
        {
            idleMessageMethod();
            Thread.Yield();
        }
        _ = call.Sync();
    }

    /// <summary>Runs a captured local function asynchronously (modern C# closure equivalent).</summary>
    public static IAsyncCall LocalAsyncCall(Func<int> localFunction) => AsyncCall(localFunction);

    public static void LocalAsyncExec(Func<int> localFunction, Action? idleMessageMethod)
    {
        ArgumentNullException.ThrowIfNull(localFunction);
        IAsyncCall call = AsyncCall(localFunction);
        if (idleMessageMethod is null)
        {
            _ = call.Sync();
            return;
        }
        call.ForceDifferentThread();
        idleMessageMethod();
        while (!call.Finished)
        {
            idleMessageMethod();
            Thread.Yield();
        }
        _ = call.Sync();
    }

    /// <summary>Runs a ref-record style callback; the captured struct is updated by the caller's delegate.</summary>
    public static IAsyncCall AsyncCallEx<T>(RefFunc<T> function, RefCell<T> argument) where T : struct
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(argument);
        return Pool.Create(() => function(ref argument.Value));
    }

    public delegate int RefFunc<T>(ref T value) where T : struct;

    public sealed class RefCell<T>(T value) where T : struct
    {
        public T Value = value;
    }

    public static void LocalVclCall(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        IAsyncMainThreadDispatcher dispatcher = MainThreadDispatcher ??
            throw new AsyncCallException("No main-thread dispatcher has been configured.");
        dispatcher.Invoke(action);
    }

    public static IAsyncCall LocalAsyncVclCall(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        IAsyncMainThreadDispatcher dispatcher = MainThreadDispatcher ??
            throw new AsyncCallException("No main-thread dispatcher has been configured.");
        return AsyncCall(() => dispatcher.Invoke(action));
    }

    public static void VclSync(Action action) => LocalVclCall(action);

    public static IAsyncCall VclInvoke(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        IAsyncMainThreadDispatcher dispatcher = MainThreadDispatcher ??
            throw new AsyncCallException("No main-thread dispatcher has been configured.");
        if (dispatcher.CheckAccess())
            return Pool.Completed(ExecuteInline(action));
        var completion = new AsyncCallOperation(() => { action(); return 0; }, Pool);
        dispatcher.BeginInvoke(() => completion.RunDispatched());
        return completion;
    }

    public static uint AsyncMultiSync(IReadOnlyList<IAsyncCall> calls, bool waitAll = true, uint milliseconds = uint.MaxValue) =>
        MultiSync(calls, Array.Empty<WaitHandle>(), waitAll, milliseconds, pumpMessages: false);

    public static uint AsyncMultiSyncEx(IReadOnlyList<IAsyncCall> calls, IReadOnlyList<WaitHandle> handles,
        bool waitAll = true, uint milliseconds = uint.MaxValue) =>
        MultiSync(calls, handles, waitAll, milliseconds, pumpMessages: false);

    public static uint MsgAsyncMultiSync(IReadOnlyList<IAsyncCall> calls, bool waitAll, uint milliseconds, uint wakeMask) =>
        MultiSync(calls, Array.Empty<WaitHandle>(), waitAll, milliseconds, pumpMessages: true);

    public static uint MsgAsyncMultiSyncEx(IReadOnlyList<IAsyncCall> calls, IReadOnlyList<WaitHandle> handles,
        bool waitAll, uint milliseconds, uint wakeMask) =>
        MultiSync(calls, handles, waitAll, milliseconds, pumpMessages: true);

    private static uint MultiSync(IReadOnlyList<IAsyncCall> calls, IReadOnlyList<WaitHandle> handles,
        bool waitAll, uint milliseconds, bool pumpMessages)
    {
        ArgumentNullException.ThrowIfNull(calls);
        ArgumentNullException.ThrowIfNull(handles);
        int count = calls.Count + handles.Count;
        if (count == 0 || count > MaximumAsyncWaitObjects)
            return WaitFailed;
        WaitHandle[]? waitAllHandles = waitAll && handles.Count != 0 ? handles.ToArray() : null;

        if (waitAll && milliseconds == uint.MaxValue && !pumpMessages &&
            MainThreadDispatcher?.CheckAccess() != true)
        {
            foreach (IAsyncCall call in calls)
                _ = call.Sync();
            if (waitAllHandles is not null)
                WaitHandle.WaitAll(waitAllHandles);
            return WaitObject0;
        }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            if (waitAll)
            {
                bool callsFinished = calls.All(call => call.Finished);
                // Keep auto-reset handles signaled until the async calls are ready too,
                // matching Delphi's single WaitForMultipleObjects wait-all operation.
                bool handlesFinished = callsFinished &&
                    (waitAllHandles is null || WaitHandle.WaitAll(waitAllHandles, 0));
                if (callsFinished && handlesFinished)
                    return WaitObject0;
            }
            else
            {
                for (int i = 0; i < calls.Count; i++)
                    if (calls[i].Finished)
                        return WaitObject0 + (uint)i;
                for (int i = 0; i < handles.Count; i++)
                    if (handles[i].WaitOne(0))
                        return WaitObject0 + (uint)(calls.Count + i);
            }

            if (milliseconds != uint.MaxValue && watch.ElapsedMilliseconds >= milliseconds)
                return WaitTimeout;
            if (pumpMessages && MainThreadDispatcher?.PumpOnce() == true)
                return WaitObject0 + (uint)count;
            Thread.Sleep(1);
        }
    }

    private static int ExecuteInline(Action action)
    {
        action();
        return 0;
    }

}

internal sealed class AsyncCallPool
{
    private readonly object _gate = new();
    private readonly Queue<AsyncCallOperation> _queue = new();
    private int _maxThreads = Math.Clamp(Environment.ProcessorCount * 4 - 2, 1, 256);
    private int _active;
    // Delphi creates workers lazily as calls arrive and retains already-created
    // workers when MaxThreads is later lowered. Track the high-water mark of
    // actual dispatched workers rather than the configured maximum.
    private int _workerCapacity;

    public int MaxThreads { get { lock (_gate) return _maxThreads; } }

    public IAsyncCall Create(Func<int> function)
    {
        ArgumentNullException.ThrowIfNull(function);
        AsyncCallOperation call = new(function, this);
        bool inline;
        lock (_gate)
        {
            inline = _maxThreads == 0;
            if (!inline)
            {
                _queue.Enqueue(call);
                DispatchLocked();
            }
        }
        if (inline)
        {
            call.RunInline();
            return new CompletedAsyncCall(call.GetResult()); // Propagate inline exceptions before returning a handle.
        }
        return call;
    }

    public IAsyncCall Completed(int value)
    {
        var call = new AsyncCallOperation(() => value, this);
        call.RunInline();
        return call;
    }

    public void SetMaxThreads(int value)
    {
        if (value < 0)
            return;
        value = Math.Min(value, 256);
        lock (_gate)
        {
            _maxThreads = value;
            // Delphi workers remain allocated when the configured limit is reduced.
            if (value > _workerCapacity)
                _workerCapacity = value;
            if (value > 0)
                DispatchLocked();
        }
    }

    public void OnFinished()
    {
        lock (_gate)
        {
            if (_active > 0)
                _active--;
            DispatchLocked();
        }
    }

    private void DispatchLocked()
    {
        int capacity = Math.Max(_workerCapacity, _maxThreads);
        while (_active < capacity && _queue.Count != 0)
        {
            AsyncCallOperation call = _queue.Dequeue();
            _active++;
            _workerCapacity = Math.Max(_workerCapacity, _active);
            ThreadPool.QueueUserWorkItem(static state => ((AsyncCallOperation)state!).RunFromPool(), call);
        }
    }
}

internal sealed class CompletedAsyncCall(int value) : IAsyncCall
{
    public int Sync() => value;
    public bool Finished => true;
    public int ReturnValue => value;
    public bool Canceled => false;
    public void ForceDifferentThread() { }
    public void CancelInvocation() { }
    public void Forget() { }
}

internal sealed class AsyncCallOperation : IAsyncCall
{
    private readonly object _gate = new();
    private readonly Func<int> _function;
    private readonly AsyncCallPool _pool;
    private readonly TaskCompletionSource<bool> _completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _result;
    private Exception? _exception;
    private bool _started;
    private bool _finished;
    private bool _canceled;
    private bool _cancelRequested;
    private bool _forceDifferentThread;
    private bool _forgotten;

    public AsyncCallOperation(Func<int> function, AsyncCallPool pool)
    {
        _function = function;
        _pool = pool;
    }

    public int Sync()
    {
        CheckForgotten();
        bool runHere;
        lock (_gate)
            runHere = !_finished && !_started && !_forceDifferentThread;
        if (runHere)
            RunInline();
        if (!Finished)
            _completed.Task.GetAwaiter().GetResult();
        return GetResult();
    }

    // Delphi reports a queued cancellation as finished before a worker has
    // dequeued it, while Canceled remains false until that worker consumes the
    // cancellation request (TInternalAsyncCall.Finished/Canceled).
    public bool Finished { get { lock (_gate) return _finished || (_cancelRequested && !_started); } }
    public int ReturnValue
    {
        get
        {
            CheckForgotten();
            if (!Finished)
                throw new AsyncCallException("The asynchronous call is not finished yet.");
            return GetResult();
        }
    }
    public bool Canceled { get { lock (_gate) return _canceled; } }

    public void ForceDifferentThread()
    {
        CheckForgotten();
        lock (_gate) _forceDifferentThread = true;
    }

    public void CancelInvocation()
    {
        CheckForgotten();
        lock (_gate)
        {
            if (_started || _finished)
                return;
            _cancelRequested = true;
        }
    }

    public void Forget()
    {
        CheckForgotten();
        lock (_gate)
        {
            _forgotten = true;
            _forceDifferentThread = true;
        }
    }

    internal void RunDispatched() => RunBody();
    internal void RunInline() => RunBody();

    internal void RunFromPool()
    {
        try { RunBody(); }
        finally { _pool.OnFinished(); }
    }

    private void RunBody()
    {
        lock (_gate)
        {
            if (_finished || _started)
                return;
            if (_cancelRequested)
            {
                _canceled = true;
                _finished = true;
                _result = 0;
                _completed.TrySetResult(true);
                return;
            }
            _started = true;
        }

        int value = 0;
        Exception? error = null;
        try { value = _function(); }
        catch (Exception ex) { error = ex; }
        lock (_gate)
        {
            _result = value;
            _exception = error;
            _finished = true;
            _completed.TrySetResult(true);
        }
    }

    internal int GetResult()
    {
        Exception? error;
        int value;
        lock (_gate) { error = _exception; value = _result; }
        if (error is not null)
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
        return value;
    }

    private void CheckForgotten()
    {
        lock (_gate)
            if (_forgotten)
                throw new AsyncCallException("IAsyncCall.Forget was called. The interface is no longer connected to the asynchronous call.");
    }
}
