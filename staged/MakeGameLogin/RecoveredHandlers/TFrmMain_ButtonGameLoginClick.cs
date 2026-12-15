namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Boundary for the Main unit's ShowLoginSkinDlg entry point. The originating
/// Delphi button handler does not create, inspect, or dispose the dialog itself.
/// </summary>
public interface ILoginSkinDialogHost
{
    void ShowLoginSkinDialog();
}

/// <summary>
/// Port of TFrmMain.ButtonGameLoginClick: the original event body consists of
/// exactly one forwarding call to ShowLoginSkinDlg.
/// </summary>
public static class TFrmMain_ButtonGameLoginClick
{
    public static void Handle(object? sender, ILoginSkinDialogHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.ShowLoginSkinDialog();
    }
}
