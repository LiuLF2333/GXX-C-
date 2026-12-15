namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Adapter for the third-party TRzSelectFolderDialog Execute call.</summary>
public interface IMirDirectoryPicker
{
    bool Execute();
    string SelectedPathName { get; }
}

/// <summary>Adapter for the original edtMirDir.Text field.</summary>
public interface IMirDirectoryText
{
    string Text { get; set; }
}

/// <summary>
/// Recovered behavior of TfrmGUI.edtMirDirButtonClick. A successful folder
/// selection copies SelectedPathName verbatim into the edit control. Cancel
/// leaves the existing text untouched and does not read SelectedPathName.
/// </summary>
public sealed class TfrmGUI_edtMirDirButtonClick
{
    private readonly IMirDirectoryPicker _folderDialog;
    private readonly IMirDirectoryText _directoryEdit;

    public TfrmGUI_edtMirDirButtonClick(IMirDirectoryPicker folderDialog, IMirDirectoryText directoryEdit)
    {
        _folderDialog = folderDialog ?? throw new ArgumentNullException(nameof(folderDialog));
        _directoryEdit = directoryEdit ?? throw new ArgumentNullException(nameof(directoryEdit));
    }

    public void HandleClick(object? sender = null)
    {
        _ = sender; // Delphi receives Sender but the recovered handler never inspects it.
        if (_folderDialog.Execute())
            _directoryEdit.Text = _folderDialog.SelectedPathName;
    }
}
