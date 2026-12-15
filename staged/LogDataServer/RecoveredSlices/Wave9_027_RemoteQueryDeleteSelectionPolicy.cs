namespace GameOfGeeM2.CSharp.LogDataServer.RecoveredSlices;

/// <summary>Host operations used by the Delphi mniIPDeleteClick event.</summary>
public interface IWave9_027_RemoteQueryDeleteHost
{
    int ItemIndex { get; }
    int ItemCount { get; }
    IDisposable LockControlIps();
    void DeleteGlobalItem(int index);
    void DeleteVisibleItem(int index);
    void SaveGlobalList();
}

/// <summary>
/// Preserves Delphi's repeated live ItemIndex reads and its global-list-delete,
/// unlock, visible-row-delete, save ordering. The original handler does not
/// snapshot ItemIndex before entering the lock.
/// </summary>
public static class Wave9_027_RemoteQueryDeleteSelectionPolicy
{
    public static void Execute(IWave9_027_RemoteQueryDeleteHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (host.ItemIndex >= 0 && host.ItemIndex < host.ItemCount)
        {
            using (host.LockControlIps())
                host.DeleteGlobalItem(host.ItemIndex);

            host.DeleteVisibleItem(host.ItemIndex);
            host.SaveGlobalList();
        }
    }
}
