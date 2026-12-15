namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>
/// A local copy of the online context list used by TFrmSafeFilter's active-list
/// refresh. The Delphi handler copies this list while the pool is locked, then
/// walks the snapshot after the pool lock has been released.
/// </summary>
public interface IActiveContextSnapshot
{
    int Count { get; }
    object Get(int index);
}

/// <summary>Required VCL and context-pool operations for the recovered handler.</summary>
public interface IActiveRefreshHost
{
    void ClearActiveList();
    IActiveContextSnapshot CreateContextList();
    void CopyOnlineContextsInto(IActiveContextSnapshot destination);
    string ReadContextStringAtOffset88(object context);
    void AddActiveObject(string ip, object context);
    void FreeContextList(IActiveContextSnapshot snapshot);
}

/// <summary>
/// Behavioral port of TFrmSafeFilter.mniActiveRefeshClick. No cleanup finally is
/// inserted: in Delphi, failures during snapshot population or AddObject skip
/// the explicit TList.Free at the end and leave already-added rows visible.
/// </summary>
public static class Wave7_041_ActiveRefreshPolicy
{
    public static void Refresh(IActiveRefreshHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.ClearActiveList();
        IActiveContextSnapshot contexts = host.CreateContextList();
        host.CopyOnlineContextsInto(contexts);

        // Delphi evaluates the for-loop's upper bound once before entering it.
        int index = contexts.Count - 1;
        for (; index >= 0; index--)
        {
            object context = contexts.Get(index);
            string ip = host.ReadContextStringAtOffset88(context);
            host.AddActiveObject(ip, context);
        }

        host.FreeContextList(contexts);
    }
}
