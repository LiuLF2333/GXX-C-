using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var successTrace = new List<string>();
var successDialog = new FakeDialog(successTrace, executeResult: true, fileName: "Z:\\Server Lists\\Current list.TXT");
var successEdit = new FakeEdit(successTrace, "old-list.txt");
var successHost = new FakeHost(successDialog, successEdit);
TFrmIntegration_btnServerListFileButtonClick.Execute(successHost);
Check(successDialog.FilterValue == "文本文件(*.txt)|*.txt", "exact Pascal filter assigned");
Check(successEdit.Text == "Z:\\Server Lists\\Current list.TXT", "selected path copied verbatim with original casing and spaces");
Check(successTrace.SequenceEqual(new[]
{
    "get-dialog", "set-filter:文本文件(*.txt)|*.txt", "execute", "get-file-name", "get-edit", "set-text:Z:\\Server Lists\\Current list.TXT"
}), "dialog setup, execution, filename read, and control assignment order");

var cancelTrace = new List<string>();
var cancelDialog = new FakeDialog(cancelTrace, executeResult: false, fileName: "should-not-be-read.txt");
var cancelEdit = new FakeEdit(cancelTrace, "keep-me.txt");
TFrmIntegration_btnServerListFileButtonClick.Execute(new FakeHost(cancelDialog, cancelEdit));
Check(cancelEdit.Text == "keep-me.txt", "cancel leaves existing path untouched");
Check(cancelTrace.SequenceEqual(new[] { "get-dialog", "set-filter:文本文件(*.txt)|*.txt", "execute" }),
    "cancel does not read FileName or access the edit control");
Check(cancelDialog.FileNameReads == 0 && cancelEdit.SetCount == 0, "cancel performs no path assignment");

var executeFailureTrace = new List<string>();
var executeFailureDialog = new FakeDialog(executeFailureTrace, executeResult: false, fileName: "unused")
{
    ExecuteFailure = new IOException("dialog failure")
};
bool executeThrew = false;
try { TFrmIntegration_btnServerListFileButtonClick.Execute(new FakeHost(executeFailureDialog, new FakeEdit(executeFailureTrace, "prior"))); }
catch (IOException ex) when (ex.Message == "dialog failure") { executeThrew = true; }
Check(executeThrew && executeFailureTrace.SequenceEqual(new[] { "get-dialog", "set-filter:文本文件(*.txt)|*.txt", "execute" }),
    "Execute errors propagate before filename/control access");

var filenameFailureTrace = new List<string>();
var filenameFailureDialog = new FakeDialog(filenameFailureTrace, executeResult: true, fileName: "unused")
{
    FileNameFailure = new InvalidOperationException("filename unavailable")
};
var filenameFailureEdit = new FakeEdit(filenameFailureTrace, "prior");
bool filenameThrew = false;
try { TFrmIntegration_btnServerListFileButtonClick.Execute(new FakeHost(filenameFailureDialog, filenameFailureEdit)); }
catch (InvalidOperationException ex) when (ex.Message == "filename unavailable") { filenameThrew = true; }
Check(filenameThrew && filenameFailureEdit.Text == "prior" && filenameFailureEdit.SetCount == 0,
    "FileName errors propagate and do not modify edit text");

var setterFailureTrace = new List<string>();
var setterFailureDialog = new FakeDialog(setterFailureTrace, executeResult: true, fileName: "chosen.txt");
var setterFailureEdit = new FakeEdit(setterFailureTrace, "prior") { SetFailure = new InvalidOperationException("edit failure") };
bool setterThrew = false;
try { TFrmIntegration_btnServerListFileButtonClick.Execute(new FakeHost(setterFailureDialog, setterFailureEdit)); }
catch (InvalidOperationException ex) when (ex.Message == "edit failure") { setterThrew = true; }
Check(setterThrew && setterFailureTrace.SequenceEqual(new[]
{
    "get-dialog", "set-filter:文本文件(*.txt)|*.txt", "execute", "get-file-name", "get-edit", "set-text:chosen.txt"
}), "edit setter errors propagate after dialog filename is read");

Console.WriteLine("MakeGameLogin fragment 111 checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException($"Failed: {message}");
}

sealed class FakeHost(FakeDialog dialog, FakeEdit edit) : IIntegrationServerListFilePickerHost
{
    public IIntegrationServerListOpenDialog OpenDialog { get { dialog.Trace.Add("get-dialog"); return dialog; } }
    public IIntegrationServerListPathEdit ServerListFileEdit { get { dialog.Trace.Add("get-edit"); return edit; } }
}

sealed class FakeDialog(List<string> trace, bool executeResult, string fileName) : IIntegrationServerListOpenDialog
{
    public List<string> Trace => trace;
    public string? FilterValue { get; private set; }
    public int FileNameReads { get; private set; }
    public Exception? ExecuteFailure { get; init; }
    public Exception? FileNameFailure { get; init; }
    public string Filter
    {
        set { trace.Add("set-filter:" + value); FilterValue = value; }
    }
    public bool Execute()
    {
        trace.Add("execute");
        if (ExecuteFailure is not null) throw ExecuteFailure;
        return executeResult;
    }
    public string FileName
    {
        get
        {
            trace.Add("get-file-name");
            FileNameReads++;
            if (FileNameFailure is not null) throw FileNameFailure;
            return fileName;
        }
    }
}

sealed class FakeEdit(List<string> trace, string text) : IIntegrationServerListPathEdit
{
    public string Text { get; private set; } = text;
    public int SetCount { get; private set; }
    public Exception? SetFailure { get; init; }
    public void SetText(string value)
    {
        trace.Add("set-text:" + value);
        SetCount++;
        if (SetFailure is not null) throw SetFailure;
        Text = value;
    }
}
