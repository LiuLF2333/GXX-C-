namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Explicit boundary for the TOpenDialog fields and Execute call used by this event.</summary>
public interface INpcConfigOpenDialog
{
    string Filter { get; set; }
    string FileName { get; }
    bool Execute();
}

/// <summary>Form fields touched by TFrmIntegration.btnNpcConfigButtonClick.</summary>
public interface ITFrmIntegrationNpcConfigForm
{
    INpcConfigOpenDialog OpenDialog { get; }
    string NpcConfigButtonText { get; set; }
}

/// <summary>
/// Recovered translation of the Delphi file-selection event. It sets the dialog filter on
/// every click, executes the dialog, and updates the button edit only on acceptance. Cancel
/// therefore preserves its previous text. Exceptions from the host dialog propagate, matching
/// the source's lack of exception handling.
/// </summary>
public static class TFrmIntegration_btnNpcConfigButtonClick
{
    public const string NpcConfigFilter = "自定义NPC配置文件(*.dat)|*.dat";

    public static void Execute(ITFrmIntegrationNpcConfigForm form)
    {
        ArgumentNullException.ThrowIfNull(form);
        INpcConfigOpenDialog dialog = form.OpenDialog;
        dialog.Filter = NpcConfigFilter;
        if (dialog.Execute())
            form.NpcConfigButtonText = dialog.FileName;
    }
}
