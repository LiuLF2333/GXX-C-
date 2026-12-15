namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Host boundary for the existing ShowLoginConfigDlg modal-dialog entry point.</summary>
public interface IGameConfigDialogHost
{
    bool ShowLoginConfigDlg();
}

/// <summary>
/// Port of MakeGameLogin/ports/Main/TFrmMain.ButtonGameConfigClick.pas. The Delphi event body
/// forwards once to ShowLoginConfigDlg and deliberately discards its Boolean result.
/// </summary>
public static class TFrmMain_ButtonGameConfigClick
{
    public static void Handle(object? sender, IGameConfigDialogHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _ = host.ShowLoginConfigDlg();
    }
}
