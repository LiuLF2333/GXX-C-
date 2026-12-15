using System;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>The TOpenDialog surface used by the original shortcut-icon button handler.</summary>
public interface ILinkIcoOpenDialog
{
    string Filter { get; set; }
    string FileName { get; }
    bool Execute();
}

/// <summary>Host boundary for the dialog and edtLinkICO edit control.</summary>
public interface ITFrmMainEdtLinkIcoButtonClickHost
{
    ILinkIcoOpenDialog OpenDialog { get; }
    string LinkIcoText { get; set; }
}

/// <summary>WinForms adapter for the existing open dialog and edit control.</summary>
public sealed class WinFormsLinkIcoButtonClickHost : ITFrmMainEdtLinkIcoButtonClickHost
{
    private readonly TextBoxBase _linkIcoEdit;

    public WinFormsLinkIcoButtonClickHost(ILinkIcoOpenDialog openDialog, TextBoxBase linkIcoEdit)
    {
        OpenDialog = openDialog ?? throw new ArgumentNullException(nameof(openDialog));
        _linkIcoEdit = linkIcoEdit ?? throw new ArgumentNullException(nameof(linkIcoEdit));
    }

    public ILinkIcoOpenDialog OpenDialog { get; }
    public string LinkIcoText { get => _linkIcoEdit.Text; set => _linkIcoEdit.Text = value; }
}

/// <summary>Adapter that exposes a WinForms OpenFileDialog through the recovered host contract.</summary>
public sealed class WinFormsLinkIcoOpenDialog : ILinkIcoOpenDialog
{
    private readonly OpenFileDialog _dialog;

    public WinFormsLinkIcoOpenDialog(OpenFileDialog dialog) =>
        _dialog = dialog ?? throw new ArgumentNullException(nameof(dialog));

    public string Filter { get => _dialog.Filter; set => _dialog.Filter = value; }
    public string FileName => _dialog.FileName;
    public bool Execute() => _dialog.ShowDialog() == DialogResult.OK;
}

/// <summary>Recovered behavior of MakeGameLogin/ports/Main/TFrmMain.edtLinkICOButtonClick.pas.</summary>
public static class TFrmMain_edtLinkICOButtonClick
{
    public const string IcoFilter = "ICO图标|*.ico";

    /// <summary>
    /// Assigns the exact Delphi file filter, runs the dialog and copies the selected ICO path
    /// verbatim to edtLinkICO. Cancel leaves the control untouched.
    /// </summary>
    /// <returns>true when a file was selected and the edit was updated; false on cancel.</returns>
    public static bool Handle(ITFrmMainEdtLinkIcoButtonClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        ILinkIcoOpenDialog dialog = host.OpenDialog ??
            throw new InvalidOperationException("OpenDialog adapter is required.");

        dialog.Filter = IcoFilter;
        if (!dialog.Execute()) return false;

        host.LinkIcoText = dialog.FileName;
        return true;
    }
}
