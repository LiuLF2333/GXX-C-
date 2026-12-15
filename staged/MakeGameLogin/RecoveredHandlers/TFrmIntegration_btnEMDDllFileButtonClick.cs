// Focused behavior slice translated from
// MakeGameLogin/ports/uFrmIntegration/TFrmIntegration.btnEMDDllFileButtonClick.pas.
// The file dialog and TRzButtonEdit are explicit host contracts; no filesystem
// behavior is added because the Delphi handler only displays a dialog and copies
// its selected FileName into the edit control.

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

public interface IIntegrationEmdDllOpenDialog
{
    string Filter { get; set; }
    bool Execute();
    string FileName { get; }
}

public interface IIntegrationEmdDllButtonEdit
{
    string Text { get; set; }
}

public interface IIntegrationEmdDllButtonHost
{
    IIntegrationEmdDllOpenDialog OpenDialog { get; }
    IIntegrationEmdDllButtonEdit EmdDllFileEdit { get; }
}

/// <summary>Recovered TFrmIntegration.btnEMDDllFileButtonClick behavior.</summary>
public static class TFrmIntegrationBtnEMDDllFileButtonClick
{
    public const string DllFilter = "Dll文件(*.dll)|*.dll";

    public static void Execute(IIntegrationEmdDllButtonHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        IIntegrationEmdDllOpenDialog dialog = host.OpenDialog;
        dialog.Filter = DllFilter;
        if (dialog.Execute())
        {
            string fileName = dialog.FileName;
            host.EmdDllFileEdit.Text = fileName;
        }
    }
}
