namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host boundary for the FilesConfig unit's ShowFilesDlg entry point. A production
/// host can bind this to FilesConfigForm.ShowFilesDlg (and its shared configuration).
/// </summary>
public interface ITFrmMainButton1ClickHost
{
    void ShowFilesDialog();
}

/// <summary>Adapter for a FilesConfig dialog entry point without changing its exception behavior.</summary>
public sealed class FilesConfigDialogHostAdapter(Action showFilesDialog) : ITFrmMainButton1ClickHost
{
    private readonly Action _showFilesDialog = showFilesDialog ?? throw new ArgumentNullException(nameof(showFilesDialog));

    public void ShowFilesDialog() => _showFilesDialog();
}

/// <summary>
/// Port of MakeGameLogin/ports/Main/TFrmMain.Button1Click.pas. The original handler
/// consists solely of a call to ShowFilesDlg; exceptions are allowed to propagate.
/// </summary>
public static class TFrmMain_Button1Click
{
    public static void Execute(ITFrmMainButton1ClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.ShowFilesDialog();
    }
}
