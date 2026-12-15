namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Adapter for the shared resource-changed flag owned by MakeGameLogin.</summary>
public interface ITfrmGUIChkItemHintNoShowZeroValueClickHost
{
    void SetResourcesChanged(bool value);
}

/// <summary>
/// Recovered translation of TfrmGUI.chkItemHintNoShowZeroValueClick.
/// The Delphi handler performs one side effect only: it sets gResourcesChanged to True.
/// Checkbox state, persistence, and resource rebuilding belong to other handlers.
/// </summary>
public static class TfrmGUI_chkItemHintNoShowZeroValueClick
{
    public static void Execute(ITfrmGUIChkItemHintNoShowZeroValueClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.SetResourcesChanged(true);
    }
}
