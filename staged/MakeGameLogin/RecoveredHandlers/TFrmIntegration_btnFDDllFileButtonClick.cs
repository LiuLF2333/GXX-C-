// Port of MakeGameLogin/ports/uFrmIntegration/TFrmIntegration.btnFDDllFileButtonClick.pas.
// This handler only configures and executes the open dialog; selecting a path does not
// load or validate the DLL. The original btnOKClick later copies this edit text to globals.

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Open-dialog behavior used by this recovered event handler.</summary>
public interface IIntegrationFdDllOpenFileDialog
{
    string Filter { get; set; }
    bool Execute();
    string FileName { get; }
}

/// <summary>The text setter exposed by the Delphi TRzButtonEdit target control.</summary>
public interface IIntegrationFdDllButtonEdit
{
    string Text { get; set; }
}

/// <summary>Host-owned controls from the integration form.</summary>
public interface IIntegrationDllFilePickerHost
{
    IIntegrationFdDllOpenFileDialog OpenDialog { get; }
    IIntegrationFdDllButtonEdit FDDllFileButton { get; }
}

/// <summary>Recovered TFrmIntegration.btnFDDllFileButtonClick behavior.</summary>
public sealed class TFrmIntegrationBtnFDDllFileButtonClick
{
    public const string DllFileFilter = "Dll文件(*.dll)|*.dll";

    private readonly IIntegrationDllFilePickerHost _host;

    public TFrmIntegrationBtnFDDllFileButtonClick(IIntegrationDllFilePickerHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    /// <summary>
    /// Sets the filter first, then executes the dialog. On cancel it leaves the button-edit
    /// text untouched; on success it assigns the dialog's FileName verbatim. Exceptions from
    /// the dialog or edit setter are allowed to propagate, as in the Pascal procedure.
    /// </summary>
    public void ButtonClick(object? sender, EventArgs e)
    {
        _ = sender;
        _ = e;

        var dialog = _host.OpenDialog;
        dialog.Filter = DllFileFilter;
        if (dialog.Execute())
            _host.FDDllFileButton.Text = dialog.FileName;
    }
}
