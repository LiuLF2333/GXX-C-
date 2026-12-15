namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Open-dialog operations used by the recovered custom-magic config picker.</summary>
public interface IMagicConfigOpenDialog
{
    string Filter { get; set; }
    bool Execute();
    string FileName { get; }
}

/// <summary>Text access to the form's TRzButtonEdit control.</summary>
public interface IMagicConfigButtonEdit
{
    string Text { get; set; }
}

/// <summary>Host-owned controls used by TFrmIntegration.btnMagicConfigButtonClick.</summary>
public interface IIntegrationMagicConfigPickerHost
{
    IMagicConfigOpenDialog OpenDialog { get; }
    IMagicConfigButtonEdit MagicConfigButton { get; }
}

/// <summary>Recovered TFrmIntegration.btnMagicConfigButtonClick handler.</summary>
public static class TFrmIntegration_btnMagicConfigButtonClick
{
    public const string MagicConfigFileFilter = "自定义技能配置文件(*.dat)|*.dat";

    /// <summary>
    /// Assigns the filter before opening the dialog. Cancel leaves the edit unchanged;
    /// success copies FileName verbatim. Dialog and control exceptions propagate as in Delphi.
    /// No file-existence check or configuration-global update occurs in this event handler.
    /// </summary>
    public static void Handle(IIntegrationMagicConfigPickerHost host, object? sender = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _ = sender;

        var dialog = host.OpenDialog;
        dialog.Filter = MagicConfigFileFilter;
        if (dialog.Execute())
        {
            // Read the Delphi dialog's FileName before resolving the button control;
            // the source calls GetFileName first, then assigns TRzEdit.Text.
            var fileName = dialog.FileName;
            host.MagicConfigButton.Text = fileName;
        }
    }
}
