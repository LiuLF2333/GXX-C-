namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Adapter for the Delphi TOpenDialog instance used by TFrmIntegration.</summary>
public interface IMonsterConfigOpenDialog
{
    string Filter { get; set; }
    string FileName { get; }
    bool Execute();
}

/// <summary>Adapter for the TRzButtonEdit.Text target control.</summary>
public interface IMonsterConfigFileEdit
{
    string Text { get; set; }
}

/// <summary>Explicit host boundary for the form's open dialog and monster-config file edit.</summary>
public interface ITFrmIntegrationMonsterConfigHost
{
    IMonsterConfigOpenDialog OpenDialog { get; }
    IMonsterConfigFileEdit MonsterConfigButton { get; }
}

/// <summary>
/// Port of TFrmIntegration.btnMonsterConfigButtonClick. The handler sets the shared dialog
/// filter before executing it and only reads FileName/updates the edit after acceptance.
/// Cancellation leaves the existing edit text unchanged; dialog exceptions propagate.
/// </summary>
public static class TFrmIntegration_btnMonsterConfigButtonClick
{
    public const string MonsterConfigFilter = "自定义怪物配置文件(*.dat)|*.dat";

    public static void Handle(ITFrmIntegrationMonsterConfigHost host, object? sender = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _ = sender;

        IMonsterConfigOpenDialog dialog = host.OpenDialog;
        dialog.Filter = MonsterConfigFilter;
        if (dialog.Execute())
        {
            string selectedFileName = dialog.FileName;
            host.MonsterConfigButton.Text = selectedFileName;
        }
    }
}
