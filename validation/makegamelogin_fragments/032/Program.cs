using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

VerifyAcceptedSelectionCopiesSelectedPathExactly();
VerifyCancelPreservesExistingTextAndSkipsSelectedPathRead();
VerifyRepeatedClicksUseCurrentPickerResult();
Console.WriteLine("MakeGameLogin fragment 032 checks passed.");

static void VerifyAcceptedSelectionCopiesSelectedPathExactly()
{
    var picker = new FakePicker(true, @"E:\Mir Data\Data");
    var edit = new FakeEdit("old path");
    var handler = new TfrmGUI_edtMirDirButtonClick(picker, edit);

    handler.HandleClick(new object());

    Check(picker.ExecuteCount == 1, "Execute called once");
    Check(picker.SelectedPathReadCount == 1, "SelectedPathName read after acceptance");
    Check(edit.Text == @"E:\Mir Data\Data", "selected path copied verbatim");
    Check(edit.WriteCount == 1, "edit text written exactly once");
}

static void VerifyCancelPreservesExistingTextAndSkipsSelectedPathRead()
{
    var picker = new FakePicker(false, @"C:\ignored");
    var edit = new FakeEdit("keep me");
    var handler = new TfrmGUI_edtMirDirButtonClick(picker, edit);

    handler.HandleClick();

    Check(picker.ExecuteCount == 1, "cancel still executes picker");
    Check(picker.SelectedPathReadCount == 0, "cancel does not query selected path");
    Check(edit.Text == "keep me", "cancel preserves original text");
    Check(edit.WriteCount == 0, "cancel performs no edit write");
}

static void VerifyRepeatedClicksUseCurrentPickerResult()
{
    var picker = new SequencePicker(
        (false, @"C:\not-used"),
        (true, @"D:\first"),
        (true, @"F:\second"));
    var edit = new FakeEdit("initial");
    var handler = new TfrmGUI_edtMirDirButtonClick(picker, edit);

    handler.HandleClick();
    handler.HandleClick();
    handler.HandleClick();

    Check(edit.Text == @"F:\second", "each accepted click copies the current selected folder");
    Check(edit.WriteCount == 2, "only accepted clicks update the edit");
    Check(picker.SelectedPathReadCount == 2, "path accessor used only for successful selections");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class FakePicker(bool executeResult, string selectedPath) : IMirDirectoryPicker
{
    public int ExecuteCount { get; private set; }
    public int SelectedPathReadCount { get; private set; }
    public bool Execute() { ExecuteCount++; return executeResult; }
    public string SelectedPathName { get { SelectedPathReadCount++; return selectedPath; } }
}

sealed class SequencePicker(params (bool Execute, string Path)[] results) : IMirDirectoryPicker
{
    private readonly Queue<(bool Execute, string Path)> _results = new(results);
    private string _selectedPath = string.Empty;
    public int SelectedPathReadCount { get; private set; }
    public bool Execute()
    {
        var result = _results.Dequeue();
        _selectedPath = result.Path;
        return result.Execute;
    }
    public string SelectedPathName { get { SelectedPathReadCount++; return _selectedPath; } }
}

sealed class FakeEdit(string initialText) : IMirDirectoryText
{
    private string _text = initialText;
    public int WriteCount { get; private set; }
    public string Text
    {
        get => _text;
        set { _text = value; WriteCount++; }
    }
}
