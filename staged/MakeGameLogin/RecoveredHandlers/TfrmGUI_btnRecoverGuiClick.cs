namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Exact Win32 message-box values used by the recovered VCL handler.</summary>
public static class TfrmGUIRecoverGuiMessageBox
{
    public const uint MB_YESNO = 0x00000004;
    public const uint MB_ICONQUESTION = 0x00000020;
    public const uint MB_YESNO_ICONQUESTION = MB_YESNO | MB_ICONQUESTION;
    public const int IDYES = 6;
}

/// <summary>
/// Missing application services called by btnRecoverGuiClick. The message box
/// adapter receives the original text, caption and flags; RestoreUiFile owns the
/// resource lookup and mutation of the UI document stream.
/// </summary>
public interface ITfrmGUIRecoverGuiHost
{
    int MessageBox(string message, string caption, uint flags);
    void RestoreUiFile(int index, bool versionFlag);
}

/// <summary>Recovered translation of MakeGameLogin/ports/GuiEdit/TfrmGUI.btnRecoverGuiClick.pas.</summary>
public static class TfrmGUI_btnRecoverGuiClick
{
    public const string ConfirmationMessage = "是否要撤销所有UI修改，恢复到默认配置？";
    public const string ConfirmationCaption = "确认信息";

    /// <summary>
    /// On IDYES, calls RestoreUiFile for indices 0 through 5 in order, passing
    /// false for indices 0..2 and true for 3..5. Other message-box results do
    /// nothing. Any exception from a host call propagates and stops the loop,
    /// matching the Delphi event's ordinary call sequence.
    /// </summary>
    public static void Execute(ITfrmGUIRecoverGuiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        int answer = host.MessageBox(ConfirmationMessage, ConfirmationCaption,
            TfrmGUIRecoverGuiMessageBox.MB_YESNO_ICONQUESTION);
        if (answer != TfrmGUIRecoverGuiMessageBox.IDYES)
            return;

        for (int i = 0; i <= 5; i++)
            host.RestoreUiFile(i, i >= 3);
    }
}
