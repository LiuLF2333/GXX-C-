namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>The Delphi TOpenDialog operations touched by this button handler.</summary>
public interface IItemDescTopListOpenFileDialog
{
    string Filter { set; }
    bool Execute();
    string FileName { get; }
}

/// <summary>The editable path control corresponding to TRzButtonEdit.Text.</summary>
public interface IItemDescTopListFilePathEdit
{
    string Text { get; set; }
}

/// <summary>
/// Recovered TFrmIntegration.btnItemDescTopListButtonClick. It sets the dialog
/// filter before executing; cancellation leaves the edit unchanged. Exceptions
/// from either adapter are allowed to propagate, matching the Delphi body.
/// </summary>
public static class TFrmIntegration_btnItemDescTopListButtonClick
{
    public const string TextFileFilter = "文本文件(*.txt)|*.txt";

    public static void Handle(
        IItemDescTopListOpenFileDialog dialog,
        IItemDescTopListFilePathEdit filePathEdit,
        object? sender = null)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        ArgumentNullException.ThrowIfNull(filePathEdit);
        _ = sender;

        dialog.Filter = TextFileFilter;
        if (dialog.Execute())
            filePathEdit.Text = dialog.FileName;
    }
}
