namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Adapter for the shared MakeGameLogin gResourcesChanged global.</summary>
public interface ITfrmGUICbbUpdateStateDlgHorzAlignChangeHost
{
    void SetResourcesChanged(bool value);
}

/// <summary>
/// Recovered translation of TfrmGUI.cbbUpdateStateDlgHorzAlignChange.
/// The original routine does only `gResourcesChanged := True`; it does not inspect
/// Sender, the combo ItemIndex, or map that index to an alignment enum. Each DFM
/// Change event therefore has the same single global-flag side effect.
/// </summary>
public static class TfrmGUI_cbbUpdateStateDlgHorzAlignChange
{
    public static void Execute(ITfrmGUICbbUpdateStateDlgHorzAlignChangeHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.SetResourcesChanged(true);
    }
}
