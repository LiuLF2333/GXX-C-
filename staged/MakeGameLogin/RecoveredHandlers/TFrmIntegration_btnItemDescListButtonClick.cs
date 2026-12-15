namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>The shared TOpenDialog instance used by the integration form.</summary>
public interface IIntegrationItemDescOpenDialog
{
    string Filter { get; set; }
    bool Execute();
    string FileName { get; }
}

/// <summary>The btnItemDescList TRzButtonEdit.Text property.</summary>
public interface IIntegrationItemDescPathEdit
{
    string Text { get; set; }
}

/// <summary>
/// Behavior slice for TFrmIntegration.btnItemDescListButtonClick.
/// Sets the shared dialog filter first, then executes it, and only on success
/// reads FileName and assigns the edit text. Dialog exceptions are allowed to
/// propagate just as in the unguarded Delphi handler.
/// </summary>
public sealed class TFrmIntegration_btnItemDescListButtonClick
{
    public const string TextFileFilter = "文本文件(*.txt)|*.txt";

    private readonly IIntegrationItemDescOpenDialog _openDialog;
    private readonly IIntegrationItemDescPathEdit _itemDescPath;

    public TFrmIntegration_btnItemDescListButtonClick(
        IIntegrationItemDescOpenDialog openDialog,
        IIntegrationItemDescPathEdit itemDescPath)
    {
        _openDialog = openDialog ?? throw new ArgumentNullException(nameof(openDialog));
        _itemDescPath = itemDescPath ?? throw new ArgumentNullException(nameof(itemDescPath));
    }

    public void OnButtonClick(object? sender)
    {
        _ = sender;
        _openDialog.Filter = TextFileFilter;
        if (_openDialog.Execute())
            _itemDescPath.Text = _openDialog.FileName;
    }
}
