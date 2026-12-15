namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Open-dialog boundary used by the required-plugin file picker.</summary>
public interface IIntegrationPlugOpenDialog
{
    string Filter { get; set; }
    bool Execute();
    string FileName { get; }
}

/// <summary>The TRzButtonEdit.Text boundary for btnPlugFileName.</summary>
public interface IIntegrationPlugFileEdit
{
    string Text { get; set; }
}

/// <summary>Host view of the dialog and text edit owned by TFrmIntegration.</summary>
public interface IIntegrationPlugFilePickerHost
{
    IIntegrationPlugOpenDialog OpenDialog { get; }
    IIntegrationPlugFileEdit RequiredPlugFileEdit { get; }
}

/// <summary>Port of TFrmIntegration.btnPlugFileNameButtonClick.</summary>
public static class TFrmIntegrationBtnPlugFileNameButtonClick
{
    /// <summary>Exact Delphi TOpenDialog.Filter literal; this differs from other DLL pickers.</summary>
    public const string FilterValue = "dll|*.dll";

    /// <summary>
    /// Sets the DLL filter, executes the dialog, and copies FileName verbatim only on success.
    /// Cancel preserves the current edit text. Dialog and setter exceptions propagate.
    /// </summary>
    public static void Execute(IIntegrationPlugFilePickerHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        var dialog = host.OpenDialog;
        dialog.Filter = FilterValue;
        if (dialog.Execute())
            host.RequiredPlugFileEdit.Text = dialog.FileName;
    }
}
