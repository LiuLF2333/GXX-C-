// C# migration of the SynEdit confirm-replace dialog used by M2Engine's script editor.
// The Delphi form's mrYes/mrNo/mrCancel/mrAll values are retained by ConfirmReplaceChoice.
using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Responses returned by the original Delphi modal dialog.</summary>
public enum ConfirmReplaceChoice
{
    Cancel = 2,
    Yes = 6,
    No = 7,
    YesToAll = 14
}

/// <summary>Pure dialog rules kept separate from WinForms so positioning/text/results are testable.</summary>
public static class ConfirmReplaceDialogLogic
{
    public const string PromptFormat = "是否要对 \"{0}\" 进行替换?";

    public static string FormatPrompt(string? replaceText) =>
        string.Format(CultureInfo.CurrentCulture, PromptFormat, replaceText ?? string.Empty);

    /// <summary>Matches the Delphi PrepareShow bounds calculation, using the form's outer size.</summary>
    public static Rectangle CalculateBounds(Rectangle editorBounds, int x, int y1, int y2, Size dialogSize)
    {
        var width = dialogSize.Width;
        var height = dialogSize.Height;
        var editorWidth = editorBounds.Right - editorBounds.Left;
        var editorHeight = editorBounds.Bottom - editorBounds.Top;

        if (editorWidth <= width)
            x = editorBounds.Left - (width - editorWidth) / 2;
        else if (x + width > editorBounds.Right)
            x = editorBounds.Right - width;

        // Delphi MulDiv rounds to nearest integer, unlike integer truncation.
        var twoThirds = (int)Math.Round(editorHeight * (2.0 / 3.0), MidpointRounding.AwayFromZero);
        y2 = y2 > editorBounds.Top + twoThirds
            ? y1 - height - 4
            : y2 + 4;

        return new Rectangle(x, y2, width, height);
    }
}

/// <summary>Host-facing modal UI boundary, so the editor can swap the dialog host in tests.</summary>
public interface IConfirmReplaceDialogHost
{
    ConfirmReplaceChoice ShowModal(
        IWin32Window? owner,
        Rectangle editorBounds,
        int x,
        int y1,
        int y2,
        string replaceText);
}

/// <summary>WinForms implementation of the original Yes/No/Cancel/Yes-to-all modal prompt.</summary>
public sealed class WinFormsConfirmReplaceDialogHost : IConfirmReplaceDialogHost
{
    public ConfirmReplaceChoice ShowModal(
        IWin32Window? owner,
        Rectangle editorBounds,
        int x,
        int y1,
        int y2,
        string replaceText)
    {
        using var dialog = new ConfirmReplaceDialog(replaceText);
        dialog.PrepareShow(editorBounds, x, y1, y2);
        if (owner is null)
            dialog.ShowDialog();
        else
            dialog.ShowDialog(owner);
        return dialog.Choice;
    }
}

public sealed class ConfirmReplaceDialog : Form
{
    private readonly Label _confirmation;
    private readonly Button _yes;
    private readonly Button _no;
    private readonly Button _cancel;
    private readonly Button _yesToAll;

    public ConfirmReplaceChoice Choice { get; private set; } = ConfirmReplaceChoice.Cancel;

    public ConfirmReplaceDialog(string replaceText)
    {
        Text = "Confirm replace";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(328, 98);
        Font = new Font("Microsoft Sans Serif", 8.25f, FontStyle.Regular, GraphicsUnit.Point);

        var icon = new PictureBox
        {
            Left = 16,
            Top = 16,
            Width = 32,
            Height = 32,
            Image = SystemIcons.Question.ToBitmap(),
            SizeMode = PictureBoxSizeMode.CenterImage
        };
        _confirmation = new Label
        {
            Left = 60,
            Top = 12,
            Width = 261,
            Height = 44,
            AutoSize = false,
            UseMnemonic = false,
            Text = ConfirmReplaceDialogLogic.FormatPrompt(replaceText)
        };

        _yes = MakeButton("&Yes", 8, ConfirmReplaceChoice.Yes);
        _yes.Top = 67;
        _no = MakeButton("&No", 87, ConfirmReplaceChoice.No);
        _no.Top = 67;
        _cancel = MakeButton("Cancel", 166, ConfirmReplaceChoice.Cancel);
        _cancel.Top = 67;
        _yesToAll = MakeButton("Yes to &all", 245, ConfirmReplaceChoice.YesToAll);
        _yesToAll.Top = 67;

        Controls.AddRange([icon, _confirmation, _yes, _no, _cancel, _yesToAll]);
        AcceptButton = _yes;  // DFM Default=True
        CancelButton = _cancel; // DFM Cancel=True; Esc returns mrCancel
    }

    public string ConfirmationText => _confirmation.Text;

    /// <summary>Applies the original editor-relative prompt placement before ShowDialog.</summary>
    public void PrepareShow(Rectangle editorBounds, int x, int y1, int y2)
    {
        var bounds = ConfirmReplaceDialogLogic.CalculateBounds(editorBounds, x, y1, y2, Size);
        Bounds = bounds;
    }

    private Button MakeButton(string caption, int left, ConfirmReplaceChoice choice)
    {
        var button = new Button
        {
            Text = caption,
            Left = left,
            Width = 75,
            Height = 23,
            DialogResult = DialogResult.None,
            UseVisualStyleBackColor = true
        };
        button.Click += (_, _) => SelectChoice(choice);
        return button;
    }

    private void SelectChoice(ConfirmReplaceChoice choice)
    {
        Choice = choice;
        // DialogResult is kept separate from Delphi mrAll (14), which WinForms has no named value for.
        DialogResult = choice == ConfirmReplaceChoice.Cancel ? DialogResult.Cancel : DialogResult.OK;
        Close();
    }
}
