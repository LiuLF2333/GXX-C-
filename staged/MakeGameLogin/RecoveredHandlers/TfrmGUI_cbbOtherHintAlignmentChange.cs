namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>The single Delphi control property written by this combo-box event.</summary>
public interface ITfrmGUICbbOtherHintAlignmentChangeHost
{
    bool SaveHintTextEnabled { get; set; }
}

/// <summary>
/// Recovered from TfrmGUI.cbbOtherHintAlignmentChange: the original handler
/// unconditionally enables btnSaveHintText. It does not inspect the selected
/// alignment index or change global resource state (that is the separate Click event).
/// </summary>
public static class TfrmGUI_cbbOtherHintAlignmentChange
{
    public static void Execute(ITfrmGUICbbOtherHintAlignmentChangeHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.SaveHintTextEnabled = true;
    }
}
