namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Adapter for the OpenDialog component owned by the legacy TFrmMain form.</summary>
public interface ICursorFileDialog
{
    string Filter { get; set; }
    string FileName { get; }
    bool Execute();
}

/// <summary>Target contract implemented by the TRzButtonEdit control that raised the event.</summary>
public interface IButtonEditTextTarget
{
    string Text { get; set; }
}

/// <summary>
/// Recovered behavior for TFrmMain.edtGameDefCursorButtonClick. The dialog filter is assigned
/// before showing it. On cancel, the sender is never cast and its text is left untouched; on
/// success, the selected path is assigned to the button-edit sender itself.
/// </summary>
public sealed class TFrmMainEdtGameDefCursorButtonClick
{
    public const string CursorFileFilter = "光标文件(*.ani; *.cur)|*.ani;*.cur";
    private readonly ICursorFileDialog _openDialog;

    public TFrmMainEdtGameDefCursorButtonClick(ICursorFileDialog openDialog) =>
        _openDialog = openDialog ?? throw new ArgumentNullException(nameof(openDialog));

    public void Handle(object? sender)
    {
        _openDialog.Filter = CursorFileFilter;
        if (!_openDialog.Execute()) return;

        if (sender is not IButtonEditTextTarget target)
            throw new InvalidCastException("Sender must be a button-edit text target.");
        target.Text = _openDialog.FileName;
    }
}
