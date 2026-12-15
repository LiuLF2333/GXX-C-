// C# translation of MakeGameLogin/ports/uFrmIntegration/
// TFrmIntegration.btnFilterItemListButtonClick.pas.

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Host-facing subset of the Delphi dlgOpen TOpenDialog.</summary>
public interface IIntegrationFilterItemListOpenFileDialog
{
    string Filter { get; set; }
    bool Execute();
    string FileName { get; }
}

/// <summary>Host-facing subset of the form's TRzButtonEdit.Text property.</summary>
public interface IIntegrationFileNameEdit
{
    string Text { get; set; }
}

/// <summary>Explicit access to the dialog and target button-edit control.</summary>
public interface ITFrmIntegrationFilterItemListHost
{
    IIntegrationFilterItemListOpenFileDialog OpenDialog { get; }
    IIntegrationFileNameEdit FilterItemListEdit { get; }
}

/// <summary>
/// Browse for the filter-item text file. The filter is changed before showing
/// the dialog; the edit text is changed only after Execute returns true.
/// </summary>
public static class TFrmIntegration_btnFilterItemListButtonClick
{
    public const string TextFileFilter = "文本文件(*.txt)|*.txt";

    public static void Execute(object? sender, ITFrmIntegrationFilterItemListHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        IIntegrationFilterItemListOpenFileDialog dialog = host.OpenDialog;
        dialog.Filter = TextFileFilter;
        if (dialog.Execute())
            host.FilterItemListEdit.Text = dialog.FileName;
    }
}
