namespace GameOfGeeM2.CSharp.LogDataServer.RecoveredSlices;

/// <summary>
/// Observable lifecycle rules from the legacy LogDataServer TPoolTask/TPoolThread.
/// This small policy keeps the generic base-unit behavior testable without
/// pretending that LogDataServer's abstract DoExecuteLoop has a concrete port.
/// </summary>
public static class Wave9_052_ThreadPoolLifecyclePolicy
{
    public static bool IsSleeping(bool inExecuteLoop, bool suspended) =>
        !inExecuteLoop && !suspended;

    /// <summary>
    /// Runs the base TPoolThread.Execute skeleton. Initialize is intentionally
    /// outside the try/finally, matching Delphi: an initialization exception
    /// does not call DoExecFinalize. The loop flag is scoped only around the
    /// callback, not the wait.
    /// </summary>
    public static void Execute(
        Action initialize,
        Func<bool> isTerminated,
        Action wait,
        Action executeLoop,
        Action finalize,
        Action<bool> setInExecuteLoop)
    {
        ArgumentNullException.ThrowIfNull(initialize);
        ArgumentNullException.ThrowIfNull(isTerminated);
        ArgumentNullException.ThrowIfNull(wait);
        ArgumentNullException.ThrowIfNull(executeLoop);
        ArgumentNullException.ThrowIfNull(finalize);
        ArgumentNullException.ThrowIfNull(setInExecuteLoop);

        initialize();
        try
        {
            while (!isTerminated())
            {
                wait();
                setInExecuteLoop(true);
                try
                {
                    executeLoop();
                }
                finally
                {
                    setInExecuteLoop(false);
                }
            }
        }
        finally
        {
            finalize();
        }
    }

    /// <summary>Delphi TPoolThread.Terminate order: cancel context, mark terminated, wake.</summary>
    public static void Terminate(Action? cancelContextTask, Action markTerminated, Action signalEvent)
    {
        ArgumentNullException.ThrowIfNull(markTerminated);
        ArgumentNullException.ThrowIfNull(signalEvent);
        cancelContextTask?.Invoke();
        markTerminated();
        signalEvent();
    }

    /// <summary>
    /// TPoolManager.FindTask checks worker contexts before taking the pending-list
    /// lock, then searches the queued list while locked. Any queued-search failure
    /// still releases that lock.
    /// </summary>
    public static TTask? FindTask<TTask>(
        IEnumerable<TTask?> workerContexts,
        IEnumerable<TTask> queuedTasks,
        TTask target,
        Func<TTask, TTask, bool> compare,
        Action enterQueueLock,
        Action leaveQueueLock)
        where TTask : class
    {
        ArgumentNullException.ThrowIfNull(workerContexts);
        ArgumentNullException.ThrowIfNull(queuedTasks);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(compare);
        ArgumentNullException.ThrowIfNull(enterQueueLock);
        ArgumentNullException.ThrowIfNull(leaveQueueLock);

        foreach (TTask? context in workerContexts)
            if (context is not null && compare(context, target))
                return context;

        enterQueueLock();
        try
        {
            foreach (TTask queued in queuedTasks)
                if (compare(queued, target))
                    return queued;
            return null;
        }
        finally
        {
            leaveQueueLock();
        }
    }

    /// <summary>
    /// AddTask appends under the queue lock, releases it, then signals only the
    /// first currently sleeping worker. The task stays queued if signaling fails.
    /// </summary>
    public static void AddTask<TTask>(
        TTask task,
        Action enterQueueLock,
        Action<TTask> appendTask,
        Action leaveQueueLock,
        IEnumerable<(bool Sleeping, Action Signal)> workers)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(enterQueueLock);
        ArgumentNullException.ThrowIfNull(appendTask);
        ArgumentNullException.ThrowIfNull(leaveQueueLock);
        ArgumentNullException.ThrowIfNull(workers);

        enterQueueLock();
        try
        {
            appendTask(task);
        }
        finally
        {
            leaveQueueLock();
        }

        foreach ((bool sleeping, Action signal) in workers)
        {
            if (!sleeping)
                continue;
            signal();
            break;
        }
    }
}
