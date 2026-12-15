namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Adapter for the shared resource-changed flag owned by MakeGameLogin.</summary>
public interface ITfrmGUICbbOtherHintAlignmentClickHost
{
    void SetResourcesChanged(bool value);
}

/// <summary>
/// Recovered translation of TfrmGUI.cbbOtherHintAlignmentClick.
/// The Delphi handler only sets gResourcesChanged to True. It does not read the
/// combo's ItemIndex or update hint rows; those semantics belong to other events.
/// </summary>
public static class TfrmGUI_cbbOtherHintAlignmentClick
{
    public static void Execute(ITfrmGUICbbOtherHintAlignmentClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.SetResourcesChanged(true);
    }
}
