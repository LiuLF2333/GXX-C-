namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required host operations used by TFrmSafeFilter.mniTempClearClick.</summary>
public interface IWave7TemporaryListClearHost
{
    void LockGlobalAddressList();
    /// <summary>Runs Method_728CB0: frees all backing records and clears the backing list.</summary>
    void ClearGlobalAddressListBackingStore();
    void UnlockGlobalAddressList();
    /// <summary>Equivalent to lstTemp.Clear after the global-list lock is released.</summary>
    void ClearTemporaryListView();
}

/// <summary>
/// Ports the recovered Delphi click handler. No finally is introduced: if backing
/// cleanup throws, the outer lock remains held; if unlock throws, the view is not cleared.
/// </summary>
public static class Wave7_056_TemporaryListClear
{
    public static void OnClick(IWave7TemporaryListClearHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.LockGlobalAddressList();
        host.ClearGlobalAddressListBackingStore();
        host.UnlockGlobalAddressList();
        host.ClearTemporaryListView();
    }
}
