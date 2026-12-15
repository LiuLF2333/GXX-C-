using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var dialog = new TestDialog { Accepted = true, SelectedPath = @"D:\Security Lists\外挂机检测.txt" };
var edit = new TestEdit("old-path.txt");
var host = new TestHost(dialog, edit);

TFrmIntegration_btnWGCheckListButtonClick.Handle(sender: null, host);

Check(dialog.Filter == "文本文件(*.txt)|*.txt", "the exact text-file filter is assigned");
Check(dialog.Calls.SequenceEqual(["filter", "execute", "filename"]), "filter, execute, and filename are accessed in order");
Check(dialog.ExecuteCount == 1 && edit.Text == dialog.SelectedPath, "accepted path is copied verbatim");
Check(edit.Calls.SequenceEqual(["set"]), "target is written only after dialog acceptance");

dialog = new TestDialog { Accepted = false, SelectedPath = @"C:\ignored.txt" };
edit = new TestEdit("keep.txt");
host = new TestHost(dialog, edit);
TFrmIntegration_btnWGCheckListButtonClick.Handle(new object(), host);
Check(dialog.Filter == "文本文件(*.txt)|*.txt", "filter is set even when cancelled");
Check(dialog.Calls.SequenceEqual(["filter", "execute"]), "cancel does not read FileName");
Check(edit.Text == "keep.txt" && edit.Calls.Count == 0, "cancel leaves the control unchanged");

dialog = new TestDialog { Accepted = true, SelectedPath = @"Z:\a\..\list.TXT" };
edit = new TestEdit("before");
host = new TestHost(dialog, edit);
TFrmIntegration_btnWGCheckListButtonClick.Handle(null, host);
Check(edit.Text == dialog.SelectedPath, "path is not normalized or extension-checked");

dialog = new TestDialog { ThrowOnExecute = true };
edit = new TestEdit("unchanged");
host = new TestHost(dialog, edit);
bool executeExceptionPropagated = false;
try { TFrmIntegration_btnWGCheckListButtonClick.Handle(null, host); }
catch (TestFailureException) { executeExceptionPropagated = true; }
Check(executeExceptionPropagated, "Execute exceptions propagate");
Check(dialog.Calls.SequenceEqual(["filter", "execute"]) && edit.Text == "unchanged", "Execute failure stops before FileName and target assignment");

dialog = new TestDialog { Accepted = true, ThrowOnFileName = true };
edit = new TestEdit("unchanged");
host = new TestHost(dialog, edit);
bool fileNameExceptionPropagated = false;
try { TFrmIntegration_btnWGCheckListButtonClick.Handle(null, host); }
catch (TestFailureException) { fileNameExceptionPropagated = true; }
Check(fileNameExceptionPropagated, "FileName exceptions propagate");
Check(dialog.Calls.SequenceEqual(["filter", "execute", "filename"]) && edit.Text == "unchanged", "FileName failure stops before edit assignment");

dialog = new TestDialog { Accepted = true, SelectedPath = "ok.txt" };
edit = new TestEdit("unchanged") { ThrowOnSet = true };
host = new TestHost(dialog, edit);
bool editExceptionPropagated = false;
try { TFrmIntegration_btnWGCheckListButtonClick.Handle(null, host); }
catch (TestFailureException) { editExceptionPropagated = true; }
Check(editExceptionPropagated, "target Text exceptions propagate");
Check(dialog.Calls.SequenceEqual(["filter", "execute", "filename"]) && edit.Calls.SequenceEqual(["set"]), "edit assignment is last");

Console.WriteLine("Fragment 113 file-dialog handler checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class TestFailureException : Exception;

sealed class TestDialog : IWgCheckListOpenDialog
{
    private string _filter = string.Empty;
    public List<string> Calls { get; } = [];
    public bool Accepted { get; init; }
    public string SelectedPath { get; init; } = string.Empty;
    public bool ThrowOnExecute { get; init; }
    public bool ThrowOnFileName { get; init; }
    public int ExecuteCount { get; private set; }

    public string Filter
    {
        get => _filter;
        set { Calls.Add("filter"); _filter = value; }
    }

    public bool Execute()
    {
        Calls.Add("execute");
        ExecuteCount++;
        if (ThrowOnExecute) throw new TestFailureException();
        return Accepted;
    }

    public string FileName
    {
        get
        {
            Calls.Add("filename");
            if (ThrowOnFileName) throw new TestFailureException();
            return SelectedPath;
        }
    }
}

sealed class TestEdit : IWgCheckListFileEdit
{
    private string _text;
    public TestEdit(string? initialText = null) => _text = initialText ?? string.Empty;
    public List<string> Calls { get; } = [];
    public bool ThrowOnSet { get; init; }

    public string Text
    {
        get => _text;
        set
        {
            Calls.Add("set");
            if (ThrowOnSet) throw new TestFailureException();
            _text = value;
        }
    }
}

sealed class TestHost(IWgCheckListOpenDialog dialog, IWgCheckListFileEdit edit) : ITFrmIntegrationWgCheckListHost
{
    public IWgCheckListOpenDialog OpenDialog { get; } = dialog;
    public IWgCheckListFileEdit WgCheckListButton { get; } = edit;
}
