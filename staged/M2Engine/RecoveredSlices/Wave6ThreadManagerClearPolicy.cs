namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Host operations required by TM2RunThreadMgr.Clear.</summary>
public interface IThreadManagerClearHost<TThread> where TThread : class
{
    int Count { get; }
    TThread GetAt(int index);
    void Terminate(TThread thread);
    void WaitFor(TThread thread);
    void Free(TThread thread);
    void ClearList();
}

/// <summary>
/// Source-order port of M2Threads.pas TM2RunThreadMgr.Clear. It signals every
/// worker first, then waits for and frees each worker in list order, and clears
/// the owning list only after all per-thread cleanup succeeds.
/// </summary>
public static class Wave6ThreadManagerClearPolicy
{
    public static void Clear<TThread>(IThreadManagerClearHost<TThread> host)
        where TThread : class
    {
        ArgumentNullException.ThrowIfNull(host);

        int count = host.Count;
        for (int i = 0; i < count; i++)
            host.Terminate(host.GetAt(i));

        count = host.Count;
        for (int i = 0; i < count; i++)
        {
            TThread thread = host.GetAt(i);
            host.WaitFor(thread);
            host.Free(thread);
        }

        host.ClearList();
    }
}
