namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Open-dialog operations used by the server-list file picker.</summary>
public interface IIntegrationServerListOpenDialog
{
    string Filter { set; }
    bool Execute();
    string FileName { get; }
}

/// <summary>The Text property exposed by the server-list path edit control.</summary>
public interface IIntegrationServerListPathEdit
{
    void SetText(string value);
}

/// <summary>Host-owned controls accessed by TFrmIntegration.btnServerListFileButtonClick.</summary>
public interface IIntegrationServerListFilePickerHost
{
    IIntegrationServerListOpenDialog OpenDialog { get; }
    IIntegrationServerListPathEdit ServerListFileEdit { get; }
}

/// <summary>
/// Port of MakeGameLogin/ports/uFrmIntegration/TFrmIntegration.btnServerListFileButtonClick.pas.
/// The filter is assigned before Execute. Cancel leaves the current edit unchanged;
/// success copies FileName verbatim, without existence checks or path normalization.
/// Dialog and control exceptions propagate in their original order.
/// </summary>
public static class TFrmIntegration_btnServerListFileButtonClick
{
    public const string ServerListFileFilter = "文本文件(*.txt)|*.txt";

    public static void Execute(IIntegrationServerListFilePickerHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var dialog = host.OpenDialog ?? throw new InvalidOperationException("OpenDialog host adapter returned null.");
        dialog.Filter = ServerListFileFilter;
        if (dialog.Execute())
        {
            var fileName = dialog.FileName;
            var edit = host.ServerListFileEdit ?? throw new InvalidOperationException("ServerListFileEdit host adapter returned null.");
            edit.SetText(fileName);
        }
    }
}
