namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>
/// Models Delphi TIOCPServer.StopService's FreeAndNil loop. Each array slot is
/// cleared before its object's destructor runs; an exception stops the loop
/// and leaves ThreadCount unchanged.
/// </summary>
public static class Wave8_089_WorkerDisposeOrderPolicy
{
    public static void DisposeWorkers<T>(IList<T?> workers, Action<T> dispose, Action<int> setThreadCount)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(workers);
        ArgumentNullException.ThrowIfNull(dispose);
        ArgumentNullException.ThrowIfNull(setThreadCount);

        for (var index = 0; index < workers.Count; index++)
        {
            var worker = workers[index];
            workers[index] = null;
            if (worker is not null)
                dispose(worker);
        }

        setThreadCount(0);
    }
}
