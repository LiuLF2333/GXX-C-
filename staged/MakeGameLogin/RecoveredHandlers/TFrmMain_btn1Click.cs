namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host boundary for Main's existing ShowClientSettingDlg procedure, which
/// creates TFrmClientSetting, displays it modally, and frees it in a finally.
/// </summary>
public interface IClientSettingDialogHost
{
    void ShowClientSettingDlg();
}

/// <summary>
/// Port of MakeGameLogin/ports/Main/TFrmMain.btn1Click.pas.
/// The Delphi event body performs exactly one call to ShowClientSettingDlg;
/// it does not inspect the modal result or mutate controls itself.
/// </summary>
public static class TFrmMain_btn1Click
{
    public static void Handle(object? sender, IClientSettingDialogHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.ShowClientSettingDlg();
    }
}
