namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>The shared TOpenDialog instance used by the integration form.</summary>
public interface ITZItemDescOpenDialog
{
    string Filter { get; set; }
    bool Execute();
    string FileName { get; }
}

/// <summary>The btnTZItemDescList TRzButtonEdit.Text property.</summary>
public interface ITZItemDescPathEdit
{
    string Text { get; set; }
}

/// <summary>
/// Exact behavior slice for TFrmIntegration.btnTZItemDescListButtonClick. It replaces the
/// shared open-dialog filter before executing the dialog, and copies FileName verbatim into
/// the edit only when the user accepts. Cancellation leaves the current edit text untouched.
/// Dialog and property errors propagate as in the unguarded Delphi handler.
/// </summary>
public static class TFrmIntegration_btnTZItemDescListButtonClick
{
    public const string TextFileFilter = "文本文件(*.txt)|*.txt";

    public static void Execute(ITZItemDescOpenDialog openDialog, ITZItemDescPathEdit pathEdit)
    {
        ArgumentNullException.ThrowIfNull(openDialog);
        ArgumentNullException.ThrowIfNull(pathEdit);

        openDialog.Filter = TextFileFilter;
        if (openDialog.Execute())
            pathEdit.Text = openDialog.FileName;
    }
}
