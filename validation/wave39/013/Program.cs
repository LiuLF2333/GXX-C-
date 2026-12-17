using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

static TException Expect<TException>(Action action, string message) where TException : Exception
{
    try
    {
        action();
    }
    catch (TException ex)
    {
        return ex;
    }
    catch (Exception ex)
    {
        throw new InvalidOperationException(
            $"{message}: expected {typeof(TException).Name}, got {ex.GetType().Name}: {ex.Message}", ex);
    }
    throw new InvalidOperationException($"{message}: expected {typeof(TException).Name}, no exception was thrown");
}

static void WaitEvent(ManualResetEventSlim signal, string message)
{
    Check(signal.Wait(TimeSpan.FromSeconds(5)), message + " (event timeout)");
}

static void WaitUntilCompleted(Task task, string message)
{
    var asyncResult = (IAsyncResult)task;
    Check(asyncResult.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(5)),
        message + " (task completion timeout)");
}

static void WaitSuccess(Task task, string message)
{
    WaitUntilCompleted(task, message);
    task.GetAwaiter().GetResult();
}

static T WaitResult<T>(Task<T> task, string message)
{
    WaitUntilCompleted(task, message);
    return task.GetAwaiter().GetResult();
}

static Mutex CreateAbandonedMutex()
{
    var mutex = new Mutex();
    using var acquired = new ManualResetEventSlim();
    var owner = new Thread(() =>
    {
        mutex.WaitOne();
        acquired.Set();
    });
    owner.Start();
    WaitEvent(acquired, "abandoned-mutex owner acquires");
    Check(owner.Join(TimeSpan.FromSeconds(5)), "abandoned-mutex owner exits while holding the mutex");
    return mutex;
}

static void WithFakeClock(Action<FakeClock> test)
{
    IAsyncCallClock previous = AsyncCalls.WaitClock;
    var clock = new FakeClock();
    AsyncCalls.WaitClock = clock;
    try
    {
        test(clock);
    }
    finally
    {
        AsyncCalls.WaitClock = previous;
    }
}

static void ValidateDelphiAnchors()
{
    string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "AsyncCalls.pas"))
        .Replace("\r\n", "\n", StringComparison.Ordinal);
    string[] anchors =
    [
        "RsAsyncCallNotFinished = 'The asynchronous call is not finished yet';",
        "RsForgetWasCalled = 'IAsyncCall.Forget was called. The interface isn''t connected to the asynchronous call anymore';",
        "RsNoVclSyncPossible = 'Cannot synchronize with the main thread anymore. Don''t call IAsyncCall.Forget for functions that access the VCL';",
        "if MaxThreads >= Length(ThreadPool.FThreads) then",
        "FMaxThreads := FThreadCount;",
        "FThreads[I].Free;",
        "if AvailableThreadCount <= 0 then",
        "if FThreadCount < MaxThreads then",
        "FFatalException := nil;",
        "if FCanceled or (FCancelInvocation and not FExecuted) then",
        "FCanceled := True;",
        "MsgWaitForMultipleObjects(Count + 2, Handles[0], False, Timeout, dwWakeMask);",
        "FirstFinished := WAIT_TIMEOUT;",
        "if FirstFinished = WAIT_TIMEOUT then",
        "WaitForMultipleObjects(Count + 2, @Handles[0], WaitAll, Timeout);",
        "MsgWaitForMultipleObjects(Count, WaitHandles[0], WaitAll, Milliseconds, dwWakeMask);",
        "if SignalState = Count then // \"message\" was signaled",
        "Result := WAIT_OBJECT_0 + Mapping[SignalState - WAIT_OBJECT_0]",
        "Result := WAIT_ABANDONED_0 + Mapping[SignalState - WAIT_ABANDONED_0]",
        "Result := TSyncCall.Create(0);",
        "while MsgAsyncMultiSync([AsyncCall], False, INFINITE, QS_ALLINPUT or QS_ALLPOSTMESSAGE) = 1 do",
        "FCall.Sync; // throws raised exception"
    ];
    foreach (string anchor in anchors)
        Check(source.Contains(anchor, StringComparison.Ordinal), "Delphi source anchor missing: " + anchor);
}

static void TestInlineModeAndReentrancy()
{
    using var scheduler = new AsyncCallScheduler(new FakeSignal());
    scheduler.Maximum = 2;
    scheduler.Maximum = -1;
    Check(scheduler.Maximum == 2, "negative SetMaxAsyncCallThreads is ignored");
    scheduler.Maximum = 999;
    Check(scheduler.Maximum == 256, "SetMaxAsyncCallThreads caps at 256");
    scheduler.Maximum = 0;

    int callerThread = Environment.CurrentManagedThreadId;
    int callbackThread = 0;
    IAsyncCall completed = scheduler.QueueCall(() =>
    {
        callbackThread = Environment.CurrentManagedThreadId;
        IAsyncCall nested = scheduler.QueueCall(() => 5);
        return nested.Sync() + 2;
    });
    Check(callbackThread == callerThread, "max=0 executes the callback directly on the caller");
    Check(completed is CompletedAsyncCall, "max=0 returns a TSyncCall-equivalent handle");
    IAsyncCall completedAsInterface = completed;
    Check(completedAsInterface is not IAsyncCallEx,
        "TSyncCall-equivalent does not implement IAsyncCallEx");
    Check(completed.Sync() == 7 && completed.ReturnValue == 7, "completed handle preserves the callback result");
    completed.Forget();
    completed.ForceDifferentThread();
    completed.CancelInvocation();
    Check(completed.Finished && !completed.Canceled && completed.Sync() == 7 && completed.ReturnValue == 7,
        "TSyncCall.Forget, ForceDifferentThread, and CancelInvocation are no-ops");

    ProbeException inlineError = Expect<ProbeException>(
        () => scheduler.QueueCall(() => throw new ProbeException("inline-boom")),
        "max=0 callback exception");
    Check(inlineError.Message == "inline-boom", "max=0 propagates the original callback exception");

    IAsyncCall reentrant = scheduler.QueueCall(() =>
    {
        scheduler.Maximum = 1;
        return 3;
    });
    Check(reentrant.Sync() == 3 && scheduler.Maximum == 1,
        "inline callback may reenter scheduler controls without holding the scheduler lock");
}

static void TestExceptionConsumptionAndNotFinished()
{
    using var scheduler = new AsyncCallScheduler(new FakeSignal()) { Maximum = 1 };
    IAsyncCall failedSync = scheduler.QueueCall(() => throw new ProbeException("sync-once"));
    ProbeException first = Expect<ProbeException>(() => _ = failedSync.Sync(), "Sync exception");
    Check(first.Message == "sync-once", "Sync preserves the callback exception message");
    Check(failedSync.Finished && failedSync.Sync() == 0 && failedSync.ReturnValue == 0,
        "Sync consumes FFatalException exactly once");

    IAsyncCall failedReturn = scheduler.QueueCall(() => throw new ProbeException("return-once"));
    failedReturn.ForceDifferentThread();
    WaitUntilCompleted(((IAsyncCallEx)failedReturn).Completion, "failed ReturnValue worker call");
    ProbeException returned = Expect<ProbeException>(() => _ = failedReturn.ReturnValue, "ReturnValue exception");
    Check(returned.Message == "return-once", "ReturnValue preserves the callback exception message");
    Check(failedReturn.Sync() == 0 && failedReturn.ReturnValue == 0,
        "ReturnValue consumes FFatalException exactly once");

    using var started = new ManualResetEventSlim();
    using var release = new ManualResetEventSlim();
    IAsyncCall blocker = scheduler.QueueCall(() =>
    {
        started.Set();
        release.Wait(TimeSpan.FromSeconds(5));
        return 7;
    });
    WaitEvent(started, "not-finished blocker starts");
    EAsyncCallError notFinished = Expect<EAsyncCallError>(
        () => _ = blocker.ReturnValue, "unfinished ReturnValue");
    Check(notFinished.Message == AsyncCallMessages.NotFinished,
        "unfinished ReturnValue uses Delphi's RsAsyncCallNotFinished text");

    IAsyncCall inlineFailure = scheduler.QueueCall(() => throw new ProbeException("inline-sync-path"));
    ProbeException inline = Expect<ProbeException>(
        () => _ = ((IAsyncCallEx)inlineFailure).SyncInThisThreadIfPossible(),
        "SyncInThisThreadIfPossible inline exception");
    Check(inline.Message == "inline-sync-path" && inlineFailure.Finished &&
          inlineFailure.Sync() == 0 && inlineFailure.ReturnValue == 0,
        "inline exception escapes the first call but is not stored for a second throw");

    blocker.CancelInvocation();
    Check(!blocker.Finished && !blocker.Canceled, "CancelInvocation has no effect on a running callback");
    release.Set();
    Check(blocker.Sync() == 7 && !blocker.Canceled, "running callback finishes with its original result");
    scheduler.Shutdown();
}

static void TestCancellationAndDeferredCanceledState()
{
    var scheduler = new AsyncCallScheduler(new FakeSignal()) { Maximum = 1 };
    try
    {
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        IAsyncCall blocker = scheduler.QueueCall(() =>
        {
            started.Set();
            release.Wait(TimeSpan.FromSeconds(5));
            return 11;
        });
        WaitEvent(started, "cancellation blocker starts");

        int canceledRuns = 0;
        IAsyncCall canceled = scheduler.QueueCall(() =>
        {
            Interlocked.Increment(ref canceledRuns);
            return 9;
        });
        canceled.CancelInvocation();
        Check(canceled.Finished, "queued cancellation is logically finished immediately");
        Check(!canceled.Canceled, "Canceled stays false until a worker consumes the queued cancellation");
        Check(!((IAsyncCallEx)canceled).Completion.IsCompleted,
            "underlying completion event stays pending until a worker consumes cancellation");
        Check(canceled.ReturnValue == 0, "ReturnValue returns zero for a logically canceled queued call");
        WithFakeClock(clock =>
        {
            uint wait = AsyncCalls.AsyncMultiSync(new IAsyncCall[] { canceled }, true, 3);
            Check(wait == AsyncCalls.WaitTimeout && clock.WaitCalls == 3,
                "AsyncMultiSync waits on the completion event rather than logically Finished cancellation state");
        });

        Task<int> immediateSync = Task.Run(() => canceled.Sync());
        Check(WaitResult(immediateSync, "logically canceled Sync") == 0,
            "Sync returns zero without waiting for the blocked worker to dequeue the cancellation");

        release.Set();
        Check(blocker.Sync() == 11, "blocker completes before canceled work is drained");
        scheduler.Shutdown();
        Check(canceled.Canceled, "worker marks Canceled when it consumes the queued request");
        Check(canceled.Sync() == 0 && canceledRuns == 0, "canceled callback is skipped");
    }
    finally
    {
        scheduler.Shutdown();
    }
}

static void TestForgetDetachesWithoutCanceling()
{
    var scheduler = new AsyncCallScheduler(new FakeSignal()) { Maximum = 1 };
    try
    {
        using var blockerStarted = new ManualResetEventSlim();
        using var blockerRelease = new ManualResetEventSlim();
        using var executed = new ManualResetEventSlim();
        IAsyncCall blocker = scheduler.QueueCall(() =>
        {
            blockerStarted.Set();
            blockerRelease.Wait(TimeSpan.FromSeconds(5));
            return 1;
        });
        WaitEvent(blockerStarted, "Forget blocker starts");

        IAsyncCall forgotten = scheduler.QueueCall(() =>
        {
            executed.Set();
            return 5;
        });
        forgotten.Forget();
        foreach (Action operation in new Action[]
        {
            () => _ = forgotten.Finished,
            () => _ = forgotten.ReturnValue,
            () => _ = forgotten.Sync(),
            () => _ = forgotten.Canceled,
            forgotten.ForceDifferentThread,
            forgotten.CancelInvocation,
            forgotten.Forget
        })
        {
            EAsyncCallError error = Expect<EAsyncCallError>(operation, "operation after Forget");
            Check(error.Message == AsyncCallMessages.ForgetWasCalled,
                "post-Forget operation uses Delphi's RsForgetWasCalled text");
        }
        EAsyncCallError completionError = Expect<EAsyncCallError>(
            () => _ = ((IAsyncCallEx)forgotten).Completion, "IAsyncCallEx completion after Forget");
        Check(completionError.Message == AsyncCallMessages.ForgetWasCalled,
            "wait integration checks Forgetting just like TAsyncCall.GetEvent");
        EAsyncCallError waitError = Expect<EAsyncCallError>(
            () => _ = AsyncCalls.AsyncMultiSyncEx(new IAsyncCall[] { forgotten },
                new WaitHandle[] { null! }, waitAll: true, millisecondsTimeout: 0),
            "wait-set construction after Forget");
        Check(waitError.Message == AsyncCallMessages.ForgetWasCalled,
            "call events are checked before wait-handle validation");

        blockerRelease.Set();
        Check(blocker.Sync() == 1, "blocker finishes");
        WaitEvent(executed, "forgotten call still executes");
        scheduler.Shutdown();
    }
    finally
    {
        scheduler.Shutdown();
    }
}

static void TestThreadPoolLoweringAndWorkerReentry()
{
    var signal = new FakeSignal();
    var scheduler = new AsyncCallScheduler(signal) { Maximum = 1 };
    try
    {
        int callerThread = Environment.CurrentManagedThreadId;
        using var blockerStarted = new ManualResetEventSlim();
        using var blockerRelease = new ManualResetEventSlim();
        int blockerThread = 0;
        IAsyncCall blocker = scheduler.QueueCall(() =>
        {
            blockerThread = Environment.CurrentManagedThreadId;
            blockerStarted.Set();
            blockerRelease.Wait(TimeSpan.FromSeconds(5));
            return 1;
        });
        WaitEvent(blockerStarted, "thread-limit blocker starts");
        Check(blockerThread != callerThread, "worker callback runs on a pool thread");
        Check(signal.SignalCount > 0, "scheduler uses the injected synchronization primitive to wake workers");

        int queuedThread = 0;
        IAsyncCall queued = scheduler.QueueCall(() =>
        {
            queuedThread = Environment.CurrentManagedThreadId;
            return 22;
        });
        queued.ForceDifferentThread();
        Task<int> queuedSync = Task.Run(() => queued.Sync());
        Check(!queuedSync.IsCompleted, "ForceDifferentThread prevents Sync from running the queued call inline");
        scheduler.Maximum = 0;
        Check(scheduler.WorkerCount == 1, "lowering Maximum retains existing allocated workers");

        int inlineThread = 0;
        IAsyncCall inline = scheduler.QueueCall(() =>
        {
            inlineThread = Environment.CurrentManagedThreadId;
            return 33;
        });
        Check(inline is CompletedAsyncCall && inlineThread == callerThread && inline.Sync() == 33,
            "while Maximum is zero, new calls run inline without disturbing queued work");

        blockerRelease.Set();
        Check(WaitResult(queuedSync,
                "existing worker drains queued work after Maximum is lowered to zero") == 22,
            "forced queued Sync completes on the retained worker");
        Check(queuedThread == blockerThread && queued.ReturnValue == 22,
            "queued call is drained by the retained worker rather than stranded");
        Check(blocker.Sync() == 1, "blocker completes");

        scheduler.Maximum = 1;
        IAsyncCall outer = scheduler.QueueCall(() =>
        {
            IAsyncCall inner = scheduler.QueueCall(() => 5);
            return inner.Sync() + 1;
        });
        outer.ForceDifferentThread();
        WaitUntilCompleted(((IAsyncCallEx)outer).Completion,
            "worker callback queues and Syncs a nested call without deadlock");
        Check(outer.ReturnValue == 6, "nested call executes reentrantly on the same worker");
    }
    finally
    {
        scheduler.Shutdown();
    }
}

static void TestWorkerAllocationLimit()
{
    var scheduler = new AsyncCallScheduler(new FakeSignal()) { Maximum = 3 };
    try
    {
        using var threeStarted = new CountdownEvent(3);
        using var release = new ManualResetEventSlim();
        int startedCount = 0;
        var calls = new IAsyncCall[5];
        for (int i = 0; i < calls.Length; i++)
        {
            calls[i] = scheduler.QueueCall(() =>
            {
                if (Interlocked.Increment(ref startedCount) <= 3)
                    threeStarted.Signal();
                release.Wait(TimeSpan.FromSeconds(5));
                return 1;
            });
        }

        Check(threeStarted.Wait(TimeSpan.FromSeconds(5)), "three workers start under Maximum=3");
        Check(Volatile.Read(ref startedCount) == 3 && scheduler.WorkerCount == 3 && scheduler.QueuedCount == 2,
            "lazy allocation stops at Maximum and leaves remaining FIFO calls queued");
        release.Set();
        foreach (IAsyncCall call in calls)
        {
            WaitUntilCompleted(((IAsyncCallEx)call).Completion, "bounded worker drain");
            Check(call.ReturnValue == 1, "queued call drains after workers are released");
        }
    }
    finally
    {
        scheduler.Shutdown();
    }
}

static void TestRaisingThreadLimitAllocatesOnDemand()
{
    var scheduler = new AsyncCallScheduler(new FakeSignal()) { Maximum = 1 };
    try
    {
        using var blockerStarted = new ManualResetEventSlim();
        using var blockerRelease = new ManualResetEventSlim();
        IAsyncCall blocker = scheduler.QueueCall(() =>
        {
            blockerStarted.Set();
            blockerRelease.Wait(TimeSpan.FromSeconds(5));
            return 1;
        });
        WaitEvent(blockerStarted, "thread-limit raise blocker starts");

        IAsyncCall first = scheduler.QueueCall(() => 2);
        IAsyncCall second = scheduler.QueueCall(() => 3);
        Check(scheduler.WorkerCount == 1 && scheduler.QueuedCount == 2,
            "a full pool leaves work queued at the current limit");

        scheduler.Maximum = 3;
        Check(scheduler.WorkerCount == 1 && scheduler.QueuedCount == 2,
            "SetMaxAsyncCallThreads only changes the limit and does not allocate or drain");

        IAsyncCall third = scheduler.QueueCall(() => 4);
        Check(scheduler.WorkerCount == 2,
            "one call after raising the limit allocates exactly one additional worker");

        blockerRelease.Set();
        Check(blocker.Sync() == 1 && first.Sync() == 2 && second.Sync() == 3 && third.Sync() == 4,
            "workers allocated after a limit raise drain the existing FIFO queue");
        Check(scheduler.WorkerCount == 2, "raising the limit does not preallocate unused worker slots");
    }
    finally
    {
        scheduler.Shutdown();
    }
}

static void TestShutdownDrainsAndJoins()
{
    var scheduler = new AsyncCallScheduler(new FakeSignal()) { Maximum = 1 };
    using var blockerStarted = new ManualResetEventSlim();
    using var blockerRelease = new ManualResetEventSlim();
    IAsyncCall blocker = scheduler.QueueCall(() =>
    {
        blockerStarted.Set();
        blockerRelease.Wait(TimeSpan.FromSeconds(5));
        return 1;
    });
    WaitEvent(blockerStarted, "shutdown blocker starts");

    int queuedRuns = 0;
    IAsyncCall queued = scheduler.QueueCall(() =>
    {
        Interlocked.Increment(ref queuedRuns);
        return 9;
    });
    int canceledRuns = 0;
    IAsyncCall canceled = scheduler.QueueCall(() =>
    {
        Interlocked.Increment(ref canceledRuns);
        return 3;
    });
    canceled.CancelInvocation();

    Task shutdownTask = Task.Run(scheduler.Shutdown);
    Check(SpinWait.SpinUntil(() => scheduler.IsDestroying, TimeSpan.FromSeconds(5)),
        "shutdown enters destroying state");
    Check(!shutdownTask.IsCompleted, "shutdown waits for a running callback");
    EAsyncCallError rejected = Expect<EAsyncCallError>(
        () => scheduler.QueueCall(() => 1), "call during shutdown");
    Check(rejected.Message == AsyncCallMessages.SchedulerShuttingDown,
        "shutdown rejects new queued work");

    blockerRelease.Set();
    WaitSuccess(shutdownTask, "shutdown joins workers after draining the queue");
    Check(blocker.Sync() == 1 && queued.Sync() == 9 && queuedRuns == 1,
        "shutdown lets workers drain queued calls before exit");
    Check(canceled.Canceled && canceled.Sync() == 0 && canceledRuns == 0,
        "queued cancellation is consumed during shutdown drain");
    scheduler.Shutdown();

    var reentrantScheduler = new AsyncCallScheduler(new FakeSignal()) { Maximum = 1 };
    try
    {
        IAsyncCall reentrant = reentrantScheduler.QueueCall(() =>
        {
            EAsyncCallError error = Expect<EAsyncCallError>(
                reentrantScheduler.Shutdown, "worker calls Shutdown");
            return error.Message.Contains("worker callback", StringComparison.Ordinal) ? 1 : 0;
        });
        reentrant.ForceDifferentThread();
        WaitUntilCompleted(((IAsyncCallEx)reentrant).Completion, "reentrant Shutdown guard");
        Check(reentrant.ReturnValue == 1, "Shutdown from a worker fails instead of deadlocking on itself");
    }
    finally
    {
        reentrantScheduler.Shutdown();
    }

    var reentrantQueueScheduler = new AsyncCallScheduler(new FakeSignal()) { Maximum = 1 };
    try
    {
        using var entered = new ManualResetEventSlim();
        using var allowQueue = new ManualResetEventSlim();
        IAsyncCall outer = reentrantQueueScheduler.QueueCall(() =>
        {
            entered.Set();
            WaitEvent(allowQueue, "worker waits for shutdown destroying state");
            IAsyncCall nested = reentrantQueueScheduler.QueueCall(() => 17);
            nested.ForceDifferentThread();
            return nested.Sync();
        });
        WaitEvent(entered, "reentrant enqueue worker starts");

        Task reentrantShutdownTask = Task.Run(reentrantQueueScheduler.Shutdown);
        Check(SpinWait.SpinUntil(() => reentrantQueueScheduler.IsDestroying, TimeSpan.FromSeconds(5)),
            "reentrant enqueue scheduler enters destroying state");
        allowQueue.Set();
        WaitSuccess(reentrantShutdownTask, "shutdown drains a worker-enqueued call");
        Check(outer.Sync() == 17,
            "a worker callback may enqueue and Sync during shutdown like TThreadPool.Destroy");
    }
    finally
    {
        reentrantQueueScheduler.Shutdown();
    }
}

static void TestWaitAllWaitAnyAndFakeClock()
{
    Check(AsyncCalls.AsyncMultiSync(Array.Empty<IAsyncCall>()) == AsyncCalls.WaitFailed,
        "empty wait set returns WAIT_FAILED");
    _ = Expect<ArgumentOutOfRangeException>(
        () => _ = AsyncCalls.AsyncMultiSync(Array.Empty<IAsyncCall>(), false, -2),
        "timeout below Timeout.Infinite");

    WaitHandle[] oversized = Enumerable.Range(0, 62)
        .Select(_ => (WaitHandle)new AutoResetEvent(true)).ToArray();
    try
    {
        Check(AsyncCalls.AsyncMultiSyncEx(Array.Empty<IAsyncCall>(), oversized, true, 0) == AsyncCalls.WaitFailed,
            "62 wait objects exceed Delphi's 61-object cap");
    }
    finally
    {
        foreach (WaitHandle handle in oversized)
            handle.Dispose();
    }
    Check(AsyncCalls.AsyncMultiSyncEx(Array.Empty<IAsyncCall>(), [null!], false, 0) == AsyncCalls.WaitFailed,
        "null wait handle returns WAIT_FAILED");
    using (var duplicate = new AutoResetEvent(true))
    {
        Check(AsyncCalls.AsyncMultiSyncEx(Array.Empty<IAsyncCall>(),
                new WaitHandle[] { duplicate, duplicate }, waitAll: false, millisecondsTimeout: 0) ==
              AsyncCalls.WaitFailed,
            "duplicate wait handles return WAIT_FAILED in wait-any");
        Check(AsyncCalls.AsyncMultiSyncEx(Array.Empty<IAsyncCall>(),
                new WaitHandle[] { duplicate, duplicate }, waitAll: true, millisecondsTimeout: 0) ==
              AsyncCalls.WaitFailed,
            "duplicate wait handles return WAIT_FAILED in main-thread wait-all");
        Check(duplicate.WaitOne(0), "duplicate wait-set validation does not consume the signaled handle");
    }
    var disposed = new AutoResetEvent(true);
    disposed.Dispose();
    using (var beforeDisposed = new AutoResetEvent(true))
    {
        Check(AsyncCalls.AsyncMultiSyncEx(Array.Empty<IAsyncCall>(),
                new WaitHandle[] { beforeDisposed, disposed }, waitAll: false, millisecondsTimeout: 0) ==
              AsyncCalls.WaitFailed,
            "an invalid later wait handle returns WAIT_FAILED in wait-any");
        Check(beforeDisposed.WaitOne(0),
            "wait-any validates the whole wait set before consuming an earlier signaled handle");
    }
    IAsyncCall[] nullCall = [null!];
    Check(AsyncCalls.AsyncMultiSync(nullCall, waitAll: false, 0) == 0,
        "null call is immediately ready in wait-any, like Delphi's non-IAsyncCallEx entry");
    Check(AsyncCalls.AsyncMultiSync(nullCall, waitAll: true, 0) == 0,
        "null call is skipped in wait-all");

    var readyEx = new ManualAsyncCall();
    readyEx.Complete();
    var completedSync = new CompletedAsyncCall(5);
    IAsyncCall completedSyncAsInterface = completedSync;
    Check(completedSyncAsInterface is not IAsyncCallEx,
        "TSyncCall-equivalent implements only IAsyncCall");
    Check(AsyncCalls.AsyncMultiSyncEx(new IAsyncCall[] { readyEx, completedSync },
            Array.Empty<WaitHandle>(), waitAll: false, 0) == 1,
        "wait-any returns the first non-IAsyncCallEx entry before checking earlier events");
    Check(AsyncCalls.AsyncMultiSyncEx(new IAsyncCall[] { completedSync },
            new WaitHandle[] { null! }, waitAll: false, 0) == 0,
        "wait-any non-IAsyncCallEx shortcut exits before examining later handles");
    Check(AsyncCalls.AsyncMultiSync(new IAsyncCall[] { null!, readyEx }, true, 0) == 1,
        "finite wait-all maps WAIT_OBJECT_0 through Mapping[0]");
    uint infiniteWaitResult = WaitResult(Task.Run(() => AsyncCalls.AsyncMultiSync(
        new IAsyncCall[] { null!, readyEx }, waitAll: true, millisecondsTimeout: Timeout.Infinite)),
        "non-main infinite wait-all mapping");
    Check(infiniteWaitResult == 0,
        "non-main infinite wait-all fast path returns WAIT_OBJECT_0 without Mapping[0]");

    using (Mutex abandonedAny = CreateAbandonedMutex())
    {
        uint abandonedResult = AsyncCalls.AsyncMultiSyncEx(Array.Empty<IAsyncCall>(),
            new WaitHandle[] { abandonedAny }, waitAll: false, millisecondsTimeout: 5000);
        Check(abandonedResult == AsyncCalls.WaitAbandoned0,
            "wait-any maps an abandoned mutex to WAIT_ABANDONED_0 + handle index");
        abandonedAny.ReleaseMutex();
    }
    using (Mutex abandonedAll = CreateAbandonedMutex())
    {
        var readyCall = new ManualAsyncCall();
        readyCall.Complete();
        uint abandonedResult = AsyncCalls.AsyncMultiSyncEx(
            new IAsyncCall[] { readyCall }, new WaitHandle[] { abandonedAll }, true, 5000);
        Check(abandonedResult == AsyncCalls.WaitAbandoned0,
            "wait-all maps WAIT_ABANDONED_0 through Mapping[0] (first call index)");
        abandonedAll.ReleaseMutex();
    }
    using (Mutex abandonedAfterSkippedCall = CreateAbandonedMutex())
    {
        uint abandonedResult = AsyncCalls.AsyncMultiSyncEx(
            new IAsyncCall[] { completedSync }, new WaitHandle[] { abandonedAfterSkippedCall }, true, 5000);
        Check(abandonedResult == AsyncCalls.WaitAbandoned0 + 1,
            "wait-all maps WAIT_ABANDONED_0 through the first included wait object's original index");
        abandonedAfterSkippedCall.ReleaseMutex();
    }
    uint ignoredNullHandleResult = WaitResult(Task.Run(() => AsyncCalls.AsyncMultiSyncEx(
        Array.Empty<IAsyncCall>(), new WaitHandle[] { null! }, waitAll: true, Timeout.Infinite)),
        "non-main infinite wait-all ignores an invalid handle");
    Check(ignoredNullHandleResult == AsyncCalls.WaitObject0,
        "non-main infinite wait-all ignores WAIT_FAILED from an invalid handle");
    Check(AsyncCalls.AsyncMultiSyncEx(Array.Empty<IAsyncCall>(),
            new WaitHandle[] { null! }, waitAll: true, 0) == AsyncCalls.WaitFailed,
        "finite wait-all reports WAIT_FAILED for a null handle");

    WithFakeClock(clock =>
    {
        using var first = new AutoResetEvent(false);
        using var second = new AutoResetEvent(false);
        first.Set();
        clock.Schedule(25, () => second.Set());
        uint result = AsyncCalls.AsyncMultiSyncEx(Array.Empty<IAsyncCall>(),
            new WaitHandle[] { first, second }, waitAll: true, millisecondsTimeout: 100);
        Check(result == AsyncCalls.WaitObject0, "scheduled wait-all becomes ready at virtual tick 25");
        Check(!first.WaitOne(0) && !second.WaitOne(0),
            "successful wait-all consumes both auto-reset handles");
        Check(clock.WaitCalls == 25, "wait-all advances the fake clock one tick per poll");

        first.Set();
        int before = clock.WaitCalls;
        result = WaitResult(Task.Run(() => AsyncCalls.AsyncMultiSyncEx(Array.Empty<IAsyncCall>(),
                new WaitHandle[] { first, second }, waitAll: true, millisecondsTimeout: 7)),
            "non-main wait-all timeout");
        Check(result == AsyncCalls.WaitTimeout, "non-main wait-all times out at exact virtual deadline");
        Check(clock.WaitCalls - before == 7, "timeout loop uses exact remaining ticks");
        Check(first.WaitOne(0),
            "non-main timed-out wait-all preserves an early auto-reset signal until all handles are ready");

        first.Set();
        before = clock.WaitCalls;
        result = AsyncCalls.AsyncMultiSyncEx(Array.Empty<IAsyncCall>(),
            new WaitHandle[] { first, second }, waitAll: true, millisecondsTimeout: 7);
        Check(result == AsyncCalls.WaitTimeout, "main wait-all times out at exact virtual deadline");
        Check(clock.WaitCalls - before == 7, "main timeout loop uses exact remaining ticks");
        Check(!first.WaitOne(0),
            "main timed-out wait-all consumes an early auto-reset handle like WaitForMultipleObjectsMainThread");

        using var unsignaled = new AutoResetEvent(false);
        before = clock.WaitCalls;
        Check(AsyncCalls.AsyncMultiSync(Array.Empty<IAsyncCall>(), false, 0) == AsyncCalls.WaitFailed,
            "empty wait-any remains WAIT_FAILED");
        Check(AsyncCalls.AsyncMultiSyncEx(Array.Empty<IAsyncCall>(),
                new WaitHandle[] { unsignaled }, false, 0) == AsyncCalls.WaitTimeout,
            "zero timeout returns immediately");
        Check(clock.WaitCalls == before, "zero timeout does not poll the clock");

        using var firstSignaled = new AutoResetEvent(true);
        using var secondSignaled = new AutoResetEvent(true);
        result = AsyncCalls.AsyncMultiSyncEx(Array.Empty<IAsyncCall>(),
            new WaitHandle[] { unsignaled, firstSignaled, secondSignaled }, waitAll: false, 0);
        Check(result == 1 && !firstSignaled.WaitOne(0) && secondSignaled.WaitOne(0),
            "wait-any returns the first signaled handle and consumes only that signal");

        var pending = new ManualAsyncCall();
        var finished = new ManualAsyncCall();
        finished.Complete();
        using var mappedHandle = new AutoResetEvent(true);
        result = AsyncCalls.AsyncMultiSyncEx(
            new IAsyncCall[] { pending, finished }, new WaitHandle[] { mappedHandle }, false, 0);
        Check(result == 1 && mappedHandle.WaitOne(0),
            "wait-any maps the lowest signaled call index before handles and leaves later handles untouched");

        var slowCall = new ManualAsyncCall();
        var readyCall = new ManualAsyncCall();
        readyCall.Complete();
        clock.Schedule(clock.Now + 2, slowCall.Complete);
        before = clock.WaitCalls;
        result = AsyncCalls.AsyncMultiSyncEx(
            new IAsyncCall[] { slowCall, readyCall }, Array.Empty<WaitHandle>(), waitAll: true, 10);
        Check(result == 1 && clock.WaitCalls - before == 2,
            "main wait-all returns the mapping of the first signaled call, not the first included call");

        var nonMainSlow = new ManualAsyncCall();
        var nonMainReady = new ManualAsyncCall();
        nonMainReady.Complete();
        clock.Schedule(clock.Now + 1, nonMainSlow.Complete);
        result = WaitResult(Task.Run(() => AsyncCalls.AsyncMultiSyncEx(
                new IAsyncCall[] { nonMainSlow, nonMainReady }, Array.Empty<WaitHandle>(), true, 5)),
            "non-main wait-all mapping");
        Check(result == 0,
            "non-main finite wait-all maps WAIT_OBJECT_0 through the first included wait object");

        using var nonMainFirst = new AutoResetEvent(true);
        using var nonMainSecond = new AutoResetEvent(false);
        var nonMainScheduled = new ManualAsyncCall();
        bool nonMainFirstSeenAtTickOne = false;
        clock.Schedule(clock.Now + 10, () =>
        {
            nonMainScheduled.Complete();
            nonMainSecond.Set();
        });
        clock.Schedule(clock.Now + 1, () =>
        {
            nonMainFirstSeenAtTickOne = nonMainFirst.WaitOne(0);
            if (nonMainFirstSeenAtTickOne)
                nonMainFirst.Set();
        });
        result = WaitResult(Task.Run(() => AsyncCalls.AsyncMultiSyncEx(
                new IAsyncCall[] { nonMainScheduled },
                new WaitHandle[] { nonMainFirst, nonMainSecond }, true, 50)),
            "non-main mixed wait-all");
        Check(result == 0 && nonMainFirstSeenAtTickOne &&
              !nonMainFirst.WaitOne(0) && !nonMainSecond.WaitOne(0),
            "non-main mixed wait-all preserves early auto-reset signals until the whole set is ready");

        using var mainFirst = new AutoResetEvent(true);
        using var mainSecond = new AutoResetEvent(false);
        var mainScheduled = new ManualAsyncCall();
        clock.Schedule(clock.Now + 10, () =>
        {
            mainScheduled.Complete();
            mainSecond.Set();
        });
        before = clock.WaitCalls;
        result = AsyncCalls.AsyncMultiSyncEx(
            new IAsyncCall[] { mainScheduled }, new WaitHandle[] { mainFirst, mainSecond }, true, 50);
        Check(result == 1 && clock.WaitCalls - before == 10 &&
              !mainFirst.WaitOne(0) && !mainSecond.WaitOne(0),
            "main mixed wait-all accumulates handles and returns the first signaled mapping");
    });
}

static void TestMessageWaitAndMsgExec()
{
    WithFakeClock(clock =>
    {
        var pending = new ManualAsyncCall();
        int idles = 0;
        uint result = AsyncCalls.MsgAsyncMultiSync(
            new IAsyncCall[] { pending }, waitAll: false, 50, () => idles++);
        Check(result == 1 && idles == 1,
            "message-aware wait returns the message index after one idle-message opportunity");
        Check(clock.WaitCalls == 0, "message wake returns without a fixed 10ms sleep or polling");

        var completedByPump = new ManualAsyncCall();
        idles = 0;
        result = AsyncCalls.MsgAsyncMultiSync(
            new IAsyncCall[] { completedByPump }, false, 50, () =>
            {
                idles++;
                completedByPump.Complete();
            });
        Check(result == 0 && idles == 1,
            "message-aware wait rechecks objects after the idle callback and returns WAIT_OBJECT_0");

        idles = 0;
        result = AsyncCalls.MsgAsyncMultiSync(new IAsyncCall[] { pending }, false, 0, () => idles++);
        Check(result == AsyncCalls.WaitTimeout && idles == 0,
            "zero-timeout message wait does not invent a message opportunity");

        var plain = new PlainAsyncCall();
        int plainIdles = 0;
        result = AsyncCalls.MsgAsyncMultiSync(new IAsyncCall[] { plain }, false, 50, () => plainIdles++);
        Check(result == 0 && plainIdles == 0,
            "message wait-any returns a non-IAsyncCallEx entry without pumping or consulting Finished");

        var timed = new ManualAsyncCall();
        clock.Schedule(clock.Now + 6, timed.Complete);
        int before = clock.WaitCalls;
        result = AsyncCalls.MsgAsyncMultiSync(new IAsyncCall[] { timed }, false, 50, idleAction: null);
        Check(result == 0 && clock.WaitCalls - before == 6,
            "message wait without a callback uses the injectable clock at the exact completion tick");

        var timedInfinite = new ManualAsyncCall
        {
            ThrowOnFirstSync = true,
            SyncError = "message wait must not call Sync"
        };
        clock.Schedule(clock.Now + 3, timedInfinite.Complete);
        before = clock.WaitCalls;
        var infiniteMessageWait = WaitResult(Task.Run(() =>
        {
            uint wait = AsyncCalls.MsgAsyncMultiSync(
                new IAsyncCall[] { timedInfinite }, waitAll: true,
                millisecondsTimeout: Timeout.Infinite, idleAction: null);
            return (Wait: wait, Ticks: clock.WaitCalls - before);
        }), "non-main infinite message wait without callback");
        Check(infiniteMessageWait.Wait == 0 && infiniteMessageWait.Ticks == 3 &&
              timedInfinite.SyncCalls == 0,
            "message wait without callback does not take the non-message infinite Sync fast path");

        uint invalidMessageWait = WaitResult(Task.Run(() => AsyncCalls.MsgAsyncMultiSyncEx(
                Array.Empty<IAsyncCall>(), new WaitHandle[] { null! }, waitAll: true,
                millisecondsTimeout: Timeout.Infinite, idleAction: null)),
            "non-main infinite message wait with null handle");
        Check(invalidMessageWait == AsyncCalls.WaitFailed,
            "message wait without callback reports WAIT_FAILED instead of ignoring invalid handles");

        var skippedPending = new ManualAsyncCall();
        using var skippedHandle = new AutoResetEvent(false);
        int skippedIdles = 0;
        result = AsyncCalls.MsgAsyncMultiSyncEx(
            new IAsyncCall[] { null!, skippedPending }, new WaitHandle[] { skippedHandle },
            waitAll: true, millisecondsTimeout: 50, () => skippedIdles++);
        Check(result == 2 && skippedIdles == 1 && !skippedHandle.WaitOne(0),
            "message index counts only included calls and handles, excluding skipped entries");

        var slowMessageCall = new ManualAsyncCall();
        var fastMessageCall = new ManualAsyncCall();
        fastMessageCall.Complete();
        result = AsyncCalls.MsgAsyncMultiSync(new IAsyncCall[] { slowMessageCall, fastMessageCall },
            waitAll: true, millisecondsTimeout: 50, () => slowMessageCall.Complete());
        Check(result == 1,
            "main message wait-all returns the mapping of the first signaled wait object");

        using var first = new AutoResetEvent(true);
        using var second = new AutoResetEvent(false);
        idles = 0;
        result = AsyncCalls.MsgAsyncMultiSyncEx(Array.Empty<IAsyncCall>(),
            new WaitHandle[] { first, second }, true, 100, () => idles++);
        Check(result == 2 && idles == 1 && !first.WaitOne(0) && !second.WaitOne(0),
            "main message wait-all consumes early auto-reset handles before returning the message index");
        first.Set();
        second.Set();
        result = AsyncCalls.MsgAsyncMultiSyncEx(Array.Empty<IAsyncCall>(),
            new WaitHandle[] { first, second }, true, 100, () => idles++);
        Check(result == 0 && !first.WaitOne(0) && !second.WaitOne(0) && idles == 1,
            "main message wait-all completes without another message opportunity when all handles are ready");

        using var zeroFirst = new AutoResetEvent(true);
        using var zeroSecond = new AutoResetEvent(false);
        idles = 0;
        result = AsyncCalls.MsgAsyncMultiSyncEx(Array.Empty<IAsyncCall>(),
            new WaitHandle[] { zeroFirst, zeroSecond }, true, 0, () => idles++);
        Check(result == AsyncCalls.WaitTimeout && idles == 0 && !zeroFirst.WaitOne(0),
            "main zero-timeout message wait-all still consumes currently signaled handles without pumping");
    });

    WithFakeClock(fakeClock =>
    {
        _ = fakeClock;
        var untouched = new ManualAsyncCall();
        AsyncCalls.MsgExec(untouched, idleAction: null);
        Check(!untouched.ForceCalled && untouched.SyncCalls == 0,
            "main-thread MsgExec without an idle callback does nothing");

        var completed = new ManualAsyncCall { SyncValue = 8 };
        completed.Complete();
        int idleCalls = 0;
        AsyncCalls.MsgExec(completed, () => idleCalls++);
        Check(idleCalls == 1 && completed.SyncCalls == 0,
            "main-thread MsgExec pumps once and does not call Sync itself");

        var pumped = new ManualAsyncCall { SyncValue = 12 };
        idleCalls = 0;
        AsyncCalls.MsgExec(pumped, () =>
        {
            idleCalls++;
            if (idleCalls == 2)
                pumped.Complete();
        });
        Check(idleCalls == 2 && pumped.ForceCalled && pumped.SyncCalls == 0,
            "main-thread MsgExec pumps until the completion event is signaled");

        var failed = new ManualAsyncCall { ThrowOnFirstSync = true, SyncError = "msg-delayed" };
        failed.Complete();
        AsyncCalls.MsgExec(failed, () => { });
        Check(failed.SyncCalls == 0, "MsgExec does not consume a captured callback exception");
        ProbeException delayed = Expect<ProbeException>(() => _ = failed.Sync(), "caller Sync after MsgExec");
        Check(delayed.Message == "msg-delayed" && failed.Sync() == 0,
            "caller observes the captured exception exactly once after MsgExec");

        var plainCall = new PlainAsyncCall();
        int plainIdles = 0;
        AsyncCalls.MsgExec(plainCall, () => plainIdles++);
        Check(plainIdles == 1 && plainCall.SyncCalls == 0,
            "main-thread MsgExec treats a non-IAsyncCallEx call as the wait-any shortcut");

        var workerCall = new ManualAsyncCall { SyncValue = 13 };
        workerCall.Complete();
        var workerResult = WaitResult(Task.Run(() =>
        {
            AsyncCalls.MsgExec(workerCall, () => { });
            return workerCall.SyncCalls;
        }), "non-main MsgExec");
        Check(workerResult == 1, "non-main MsgExec delegates directly to Sync");
    });
}

static void TestAsyncExec()
{
    WithFakeClock(_ =>
    {
        int originalMax = AsyncCalls.GetMaxAsyncCallThreads();
        try
        {
            AsyncCalls.SetMaxAsyncCallThreads(1);
            using var started = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            Task withoutIdle = Task.Run(() => AsyncCalls.AsyncExec<int>(_ =>
            {
                started.Set();
                release.Wait(TimeSpan.FromSeconds(5));
            }, 1, idleAction: null));
            WaitEvent(started, "AsyncExec without idle enters callback");
            Check(!withoutIdle.IsCompleted, "AsyncExec without idle blocks in the released handle's Sync");
            release.Set();
            WaitSuccess(withoutIdle, "AsyncExec without idle completes after Sync");

            using var idleStarted = new ManualResetEventSlim();
            using var idleRelease = new ManualResetEventSlim();
            int callbackThread = 0;
            int idleCount = 0;
            Task withIdle = Task.Run(() => AsyncCalls.AsyncExec<int>(_ =>
            {
                callbackThread = Environment.CurrentManagedThreadId;
                idleStarted.Set();
                idleRelease.Wait(TimeSpan.FromSeconds(5));
            }, 2, () =>
            {
                idleCount++;
                if (idleCount == 1)
                {
                    WaitEvent(idleStarted, "AsyncExec worker starts");
                    idleRelease.Set();
                }
            }));
            WaitSuccess(withIdle, "AsyncExec with idle pumps until completion");
            Check(callbackThread != Environment.CurrentManagedThreadId && idleCount >= 1,
                "AsyncExec with idle forces a different thread and pumps");

            using var errorStarted = new ManualResetEventSlim();
            using var errorRelease = new ManualResetEventSlim();
            using var errorFinished = new ManualResetEventSlim();
            int errorIdles = 0;
            Task failing = Task.Run(() => AsyncCalls.AsyncExec<int>(_ =>
            {
                errorStarted.Set();
                errorRelease.Wait(TimeSpan.FromSeconds(5));
                try
                {
                    throw new ProbeException("async-exec");
                }
                finally
                {
                    errorFinished.Set();
                }
            }, 3, () =>
            {
                if (errorIdles++ == 0)
                {
                    WaitEvent(errorStarted, "failing AsyncExec worker starts");
                    errorRelease.Set();
                }
                WaitEvent(errorFinished, "failing AsyncExec callback returns");
            }));
            WaitUntilCompleted(failing, "AsyncExec exception completion");
            ProbeException error = Expect<ProbeException>(() => failing.GetAwaiter().GetResult(),
                "AsyncExec released-handle exception");
            Check(error.Message == "async-exec", "AsyncExec propagates the captured callback exception");

            Task failingWithoutIdle = Task.Run(() =>
                AsyncCalls.AsyncExec<int>(_ => throw new ProbeException("async-exec-inline"), 4, null));
            WaitUntilCompleted(failingWithoutIdle, "AsyncExec without idle exception completion");
            ProbeException inline = Expect<ProbeException>(() => failingWithoutIdle.GetAwaiter().GetResult(),
                "AsyncExec without idle exception");
            Check(inline.Message == "async-exec-inline", "AsyncExec without idle propagates inline callback failure");

            using var idleErrorStarted = new ManualResetEventSlim();
            using var idleErrorRelease = new ManualResetEventSlim();
            bool callbackFinished = false;
            Task idleFails = Task.Run(() => AsyncCalls.AsyncExec<int>(_ =>
            {
                idleErrorStarted.Set();
                idleErrorRelease.Wait(TimeSpan.FromSeconds(5));
                callbackFinished = true;
            }, 5, () =>
            {
                WaitEvent(idleErrorStarted, "AsyncExec idle-error worker starts");
                idleErrorRelease.Set();
                throw new ProbeException("async-exec-idle");
            }));
            WaitUntilCompleted(idleFails, "AsyncExec idle callback exception completion");
            ProbeException idleFailure = Expect<ProbeException>(
                () => idleFails.GetAwaiter().GetResult(), "AsyncExec idle callback exception");
            Check(idleFailure.Message == "async-exec-idle" && callbackFinished,
                "AsyncExec releases and Syncs its handle after an idle callback failure");

            using var precedenceStarted = new ManualResetEventSlim();
            using var precedenceRelease = new ManualResetEventSlim();
            Task precedence = Task.Run(() => AsyncCalls.AsyncExec<int>(_ =>
            {
                precedenceStarted.Set();
                precedenceRelease.Wait(TimeSpan.FromSeconds(5));
                throw new ProbeException("callback-after-idle");
            }, 6, () =>
            {
                WaitEvent(precedenceStarted, "AsyncExec exception-precedence worker starts");
                precedenceRelease.Set();
                throw new ProbeException("idle-before-sync");
            }));
            WaitUntilCompleted(precedence, "AsyncExec idle/callback exception completion");
            ProbeException finalFailure = Expect<ProbeException>(
                () => precedence.GetAwaiter().GetResult(), "AsyncExec idle/callback exceptions");
            Check(finalFailure.Message == "callback-after-idle",
                "AsyncExec handle release propagates the callback exception over an earlier idle exception");
        }
        finally
        {
            AsyncCalls.SetMaxAsyncCallThreads(originalMax);
        }
    });
}

static void TestVclDispatch(QueuedUiContext uiContext)
{
    int mainThread = Environment.CurrentManagedThreadId;
    int inlineCalls = 0;
    AsyncCalls.VclSync(() =>
    {
        inlineCalls++;
        Check(Environment.CurrentManagedThreadId == mainThread, "main-thread VclSync executes inline");
    });
    Check(inlineCalls == 1, "main-thread VclSync invokes its callback");

    ProbeException syncInlineError = Expect<ProbeException>(
        () => AsyncCalls.VclSync(() => throw new ProbeException("vcl-sync-inline")),
        "main-thread VclSync exception");
    Check(syncInlineError.Message == "vcl-sync-inline", "main-thread VclSync exception is direct");

    int invokeThread = 0;
    IAsyncCall immediate = AsyncCalls.VclInvoke(() =>
    {
        invokeThread = Environment.CurrentManagedThreadId;
        inlineCalls++;
    });
    Check(invokeThread == mainThread && inlineCalls == 2 && immediate is CompletedAsyncCall,
        "main-thread VclInvoke runs immediately and returns TSyncCall");
    immediate.Forget();
    Check(immediate.Finished && immediate.Sync() == 0, "main-thread VclInvoke handle behaves like TSyncCall");
    ProbeException invokeInlineError = Expect<ProbeException>(
        () => AsyncCalls.VclInvoke(() => throw new ProbeException("vcl-invoke-inline")),
        "main-thread VclInvoke exception");
    Check(invokeInlineError.Message == "vcl-invoke-inline", "main-thread VclInvoke exception is direct");

    int vclSyncThread = 0;
    Task syncWorker = Task.Run(() => AsyncCalls.VclSync(() =>
        vclSyncThread = Environment.CurrentManagedThreadId));
    uiContext.WaitForWork("non-main VclSync posts");
    uiContext.PumpOne();
    WaitSuccess(syncWorker, "non-main VclSync resumes");
    Check(vclSyncThread == mainThread, "non-main VclSync executes on captured main thread");

    Task failingSyncWorker = Task.Run(() => AsyncCalls.VclSync(
        () => throw new ProbeException("vcl-sync-posted")));
    uiContext.WaitForWork("failing VclSync posts");
    uiContext.PumpOne();
    WaitUntilCompleted(failingSyncWorker, "failing VclSync completion");
    ProbeException postedError = Expect<ProbeException>(
        () => failingSyncWorker.GetAwaiter().GetResult(), "failing VclSync");
    Check(postedError.Message == "vcl-sync-posted", "non-main VclSync rethrows callback failure");

    int invokedThread = 0;
    Task<IAsyncCall> invokeProducer = Task.Run(() =>
        AsyncCalls.VclInvoke(() => invokedThread = Environment.CurrentManagedThreadId));
    uiContext.WaitForWork("non-main VclInvoke posts");
    IAsyncCall invoked = WaitResult(invokeProducer, "VclInvoke returns before UI executes callback");
    Check(!invoked.Finished && invokedThread == 0, "non-main VclInvoke returns an incomplete handle");
    uiContext.PumpOne();
    Check(invoked.Finished && invoked.Sync() == 0 && invokedThread == mainThread,
        "posted VclInvoke executes and completes on main thread");

    int canceledInvokeRuns = 0;
    Task<IAsyncCall> canceledProducer = Task.Run(() =>
        AsyncCalls.VclInvoke(() => Interlocked.Increment(ref canceledInvokeRuns)));
    uiContext.WaitForWork("cancellable VclInvoke posts");
    IAsyncCall cancelInvoke = WaitResult(canceledProducer, "cancellable VclInvoke handle");
    cancelInvoke.CancelInvocation();
    Check(cancelInvoke.Finished && !cancelInvoke.Canceled,
        "queued VCL invocation exposes logical Finished before Canceled");
    uiContext.PumpOne();
    Check(cancelInvoke.Canceled && cancelInvoke.Sync() == 0 && canceledInvokeRuns == 0,
        "queued VCL invocation skips its callback when canceled");
}

static void TestPublicFacadeAndShutdown(QueuedUiContext uiContext)
{
    int originalMax = AsyncCalls.GetMaxAsyncCallThreads();
    try
    {
        AsyncCalls.SetMaxAsyncCallThreads(0);
        IAsyncCall inline = TAsyncCalls.Invoke(static () => 42);
        Check(inline.Sync() == 42 && inline.Finished, "TAsyncCalls.Invoke works in zero-thread mode");
        inline.Forget();
        Check(inline.ReturnValue == 42, "public zero-thread handle preserves TSyncCall Forget semantics");

        AsyncCalls.SetMaxAsyncCallThreads(1);
        IAsyncCall failed = AsyncCalls.AsyncCall(static () => throw new ProbeException("public-once"));
        ProbeException error = Expect<ProbeException>(() => _ = failed.Sync(), "public Sync exception");
        Check(error.Message == "public-once" && failed.Sync() == 0,
            "public facade consumes an exception once");

        IAsyncCall engineCall = AsyncCalls.AsyncCall(static () => 44);
        using var first = new AutoResetEvent(true);
        using var second = new AutoResetEvent(true);
        uint waitResult = WaitResult(Task.Run(() => AsyncCalls.AsyncMultiSyncEx(
            new IAsyncCall[] { engineCall }, new WaitHandle[] { first, second },
            waitAll: true, millisecondsTimeout: Timeout.Infinite)), "non-main infinite wait-all");
        Check(waitResult == 0 && engineCall.ReturnValue == 44 && !first.WaitOne(0) && !second.WaitOne(0),
            "non-main infinite wait-all syncs calls and atomically consumes all handles");
    }
    finally
    {
        AsyncCalls.SetMaxAsyncCallThreads(originalMax);
    }

    AsyncCalls.ShutdownForValidation();
    int mainThread = Environment.CurrentManagedThreadId;
    int afterShutdown = 0;
    IAsyncCall mainVcl = AsyncCalls.VclInvoke(() =>
    {
        Check(Environment.CurrentManagedThreadId == mainThread, "post-shutdown main VclInvoke inline");
        afterShutdown++;
    });
    Check(mainVcl.Sync() == 0 && afterShutdown == 1,
        "main-thread VCLInvoke still executes inline without CheckDestroying, as in Delphi");
    Task postShutdown = Task.Run(() =>
    {
        EAsyncCallError syncError = Expect<EAsyncCallError>(
            () => AsyncCalls.VclSync(() => { }), "post-shutdown VclSync");
        Check(syncError.Message == AsyncCallMessages.NoVclSyncPossible,
            "post-shutdown VclSync uses RsNoVclSyncPossible");
        EAsyncCallError invokeError = Expect<EAsyncCallError>(
            () => _ = AsyncCalls.VclInvoke(() => { }), "post-shutdown VclInvoke");
        Check(invokeError.Message == AsyncCallMessages.NoVclSyncPossible,
            "post-shutdown VclInvoke uses RsNoVclSyncPossible");
        EAsyncCallError callError = Expect<EAsyncCallError>(
            () => _ = AsyncCalls.AsyncCall(() => 1), "post-shutdown AsyncCall");
        Check(callError.Message == AsyncCallMessages.SchedulerShuttingDown,
            "post-shutdown AsyncCall is rejected");
    });
    WaitSuccess(postShutdown, "post-shutdown non-main rejections");
    _ = uiContext;
}

ValidateDelphiAnchors();
var uiContext = new QueuedUiContext();
AsyncCalls.CaptureMainThread(uiContext);
TestInlineModeAndReentrancy();
TestExceptionConsumptionAndNotFinished();
TestCancellationAndDeferredCanceledState();
TestForgetDetachesWithoutCanceling();
TestThreadPoolLoweringAndWorkerReentry();
TestWorkerAllocationLimit();
TestRaisingThreadLimitAllocatesOnDemand();
TestShutdownDrainsAndJoins();
TestWaitAllWaitAnyAndFakeClock();
TestMessageWaitAndMsgExec();
TestAsyncExec();
TestVclDispatch(uiContext);
TestPublicFacadeAndShutdown(uiContext);
Console.WriteLine("Wave 39 / 013 AsyncCalls parity Release checks passed.");

sealed class ProbeException(string message) : Exception(message);

sealed class FakeClock : IAsyncCallClock
{
    private readonly object _gate = new();
    private readonly SortedDictionary<long, List<Action>> _scheduled = new();
    private long _now;
    private int _waitCalls;

    public long Now
    {
        get
        {
            lock (_gate)
                return _now;
        }
    }

    public int WaitCalls
    {
        get
        {
            lock (_gate)
                return _waitCalls;
        }
    }

    public void Schedule(long virtualMilliseconds, Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        lock (_gate)
        {
            long due = Math.Max(virtualMilliseconds, _now);
            if (!_scheduled.TryGetValue(due, out List<Action>? actions))
            {
                actions = new List<Action>();
                _scheduled.Add(due, actions);
            }
            actions.Add(action);
        }
    }

    public long GetTimestamp()
    {
        lock (_gate)
            return _now;
    }

    public long GetElapsedMilliseconds(long startTimestamp)
    {
        lock (_gate)
            return _now - startTimestamp;
    }

    public void WaitForNextTick()
    {
        lock (_gate)
        {
            _now++;
            _waitCalls++;
        }

        while (true)
        {
            List<Action>? due = null;
            lock (_gate)
            {
                if (_scheduled.Count == 0)
                    break;
                long earliest = long.MaxValue;
                foreach (long timestamp in _scheduled.Keys)
                {
                    earliest = timestamp;
                    break;
                }
                if (earliest > _now)
                    break;
                due = _scheduled[earliest];
                _scheduled.Remove(earliest);
            }
            foreach (Action action in due)
                action();
        }
    }
}

sealed class FakeSignal : IAsyncCallSignal
{
    private readonly object _gate = new();
    private int _count;

    public int SignalCount { get; private set; }

    public void Signal()
    {
        lock (_gate)
        {
            SignalCount++;
            _count++;
            Monitor.Pulse(_gate);
        }
    }

    public void Wait()
    {
        lock (_gate)
        {
            while (_count == 0)
                Monitor.Wait(_gate);
            _count--;
        }
    }

    public void Dispose() { }
}

sealed class QueuedUiContext : SynchronizationContext
{
    private readonly object _gate = new();
    private readonly Queue<(SendOrPostCallback Callback, object? State)> _work = new();
    private readonly ManualResetEventSlim _available = new(false);

    public override void Post(SendOrPostCallback d, object? state)
    {
        ArgumentNullException.ThrowIfNull(d);
        lock (_gate)
        {
            _work.Enqueue((d, state));
            _available.Set();
        }
    }

    public void WaitForWork(string message)
    {
        if (!_available.Wait(TimeSpan.FromSeconds(5)))
            throw new TimeoutException(message + " (post timeout)");
    }

    public void PumpOne()
    {
        (SendOrPostCallback callback, object? state) item;
        lock (_gate)
        {
            if (_work.Count == 0)
                throw new InvalidOperationException("No posted UI work to pump.");
            item = _work.Dequeue();
            if (_work.Count == 0)
                _available.Reset();
        }
        item.callback(item.state);
    }
}

sealed class ManualAsyncCall : IAsyncCall, IAsyncCallEx
{
    private readonly TaskCompletionSource<bool> _completion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _completed;
    private bool _throwOnFirstSync;

    public int SyncValue { get; set; }
    public bool ThrowOnFirstSync { get => _throwOnFirstSync; set => _throwOnFirstSync = value; }
    public string SyncError { get; set; } = "scripted";
    public int SyncCalls { get; private set; }
    public bool ForceCalled { get; private set; }
    public bool Canceled { get; private set; }
    public bool Finished => _completed;
    public Task Completion => _completion.Task;
    public int ReturnValue => Sync();

    public void Complete()
    {
        _completed = true;
        _completion.TrySetResult(true);
    }

    public int Sync()
    {
        SyncCalls++;
        if (_throwOnFirstSync)
        {
            _throwOnFirstSync = false;
            throw new ProbeException(SyncError);
        }
        return SyncValue;
    }

    public void ForceDifferentThread() => ForceCalled = true;

    public void CancelInvocation() => Canceled = true;

    public void Forget() { }

    public bool SyncInThisThreadIfPossible() => false;
}

sealed class PlainAsyncCall : IAsyncCall
{
    public bool Finished => false;
    public int SyncCalls { get; private set; }
    public int ReturnValue => Sync();

    public int Sync()
    {
        SyncCalls++;
        return 0;
    }

    public bool Canceled => false;
    public void ForceDifferentThread() { }
    public void CancelInvocation() { }
    public void Forget() { }
}
