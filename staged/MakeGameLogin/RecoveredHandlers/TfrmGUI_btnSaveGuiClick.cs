namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host operations called by TfrmGUI.btnSaveGuiClick. Implement SaveGuiConfig with
/// the source helper's INI writes and cleanup behavior; the message and main-form
/// refresh are separate calls because Delphi performs them after the save returns.
/// </summary>
public interface ITfrmGUISaveGuiHost
{
    void SaveGuiConfig();
    void ShowMessage(string message);
    void RefreshMainForm();
}

/// <summary>Recovered translation of TfrmGUI.btnSaveGuiClick (VA 0x00600848).</summary>
public static class TfrmGUI_btnSaveGuiClick
{
    public const string SuccessMessage = "保存配置成功！";

    /// <summary>
    /// Preserves the exact source order and lets exceptions propagate: a failed
    /// SaveGuiConfig prevents both the success message and main-form refresh; a
    /// message failure prevents refresh.
    /// </summary>
    public static void Execute(ITfrmGUISaveGuiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.SaveGuiConfig();
        host.ShowMessage(SuccessMessage);
        host.RefreshMainForm();
    }
}
