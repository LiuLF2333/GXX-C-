namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Host boundary for the uFrmIntegration unit's modal-dialog entry point.</summary>
public interface IIntegrationDialogHost
{
    bool ShowIntegrationDlg();
}

/// <summary>
/// Port of MakeGameLogin/ports/Main/TFrmMain.btnIntegrationClick.pas.
/// The Delphi handler is a single forwarding call; its Boolean modal result is ignored by Main.
/// </summary>
public static class TFrmMain_btnIntegrationClick
{
    public static void Handle(object? sender, IIntegrationDialogHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _ = host.ShowIntegrationDlg();
    }
}
