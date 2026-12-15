namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Adapter for the cross-unit gResourcesChanged flag owned by MakeGameLogin.</summary>
public interface ITfrmGUICustomConfigDlgClickHost
{
    void SetResourcesChanged(bool value);
}

/// <summary>
/// Recovered translation of TfrmGUI.chkCustomConfigDlgClick. The original event handler
/// has one side effect: it sets the shared gResourcesChanged byte to 1. It does not read
/// the checkbox, persist configuration, or open/change the custom configuration dialog.
/// </summary>
public static class TfrmGUI_chkCustomConfigDlgClick
{
    public static void Execute(ITfrmGUICustomConfigDlgClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.SetResourcesChanged(true);
    }
}
