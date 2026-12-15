using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var dialog = new FakeDialog { Result = true, SelectedFileName = @"D:\Config\item-desc-top.txt" };
var edit = new FakeEdit { Text = "previous.txt" };
TFrmIntegration_btnItemDescTopListButtonClick.Handle(dialog, edit, new object());
Check(dialog.ExecutedFilter == "文本文件(*.txt)|*.txt", "the exact Delphi file filter is applied");
Check(dialog.Calls.SequenceEqual(new[] { "filter", "execute", "filename" }), "filter, dialog execution, then filename read order");
Check(edit.Text == @"D:\Config\item-desc-top.txt" && edit.WriteCount == 1, "selected file is assigned once");

dialog = new FakeDialog { Result = false, SelectedFileName = "must-not-be-read.txt" };
edit = new FakeEdit { Text = "keep-this.txt" };
TFrmIntegration_btnItemDescTopListButtonClick.Handle(dialog, edit);
Check(dialog.Calls.SequenceEqual(new[] { "filter", "execute" }), "cancel does not read FileName");
Check(edit.Text == "keep-this.txt" && edit.WriteCount == 0, "cancel leaves prior edit text unchanged");

dialog = new FakeDialog { Result = true, SelectedFileName = string.Empty };
edit = new FakeEdit { Text = "old" };
TFrmIntegration_btnItemDescTopListButtonClick.Handle(dialog, edit);
Check(edit.Text == string.Empty, "an empty selected FileName is assigned without extra validation");

dialog = new FakeDialog { ThrowOnFilter = true };
edit = new FakeEdit { Text = "unchanged" };
bool filterFailurePropagated = false;
try { TFrmIntegration_btnItemDescTopListButtonClick.Handle(dialog, edit); }
catch (IOException ex) when (ex.Message == "filter") { filterFailurePropagated = true; }
Check(filterFailurePropagated && dialog.Calls.SequenceEqual(new[] { "filter" }) && edit.WriteCount == 0,
    "filter exceptions propagate before executing dialog or changing the edit");

dialog = new FakeDialog { ThrowOnExecute = true };
edit = new FakeEdit { Text = "unchanged" };
bool executeFailurePropagated = false;
try { TFrmIntegration_btnItemDescTopListButtonClick.Handle(dialog, edit); }
catch (IOException ex) when (ex.Message == "execute") { executeFailurePropagated = true; }
Check(executeFailurePropagated && dialog.Calls.SequenceEqual(new[] { "filter", "execute" }) && edit.WriteCount == 0,
    "dialog exceptions propagate and do not update the edit");

dialog = new FakeDialog { Result = true, ThrowOnFileName = true };
edit = new FakeEdit { Text = "unchanged" };
bool fileNameFailurePropagated = false;
try { TFrmIntegration_btnItemDescTopListButtonClick.Handle(dialog, edit); }
catch (IOException ex) when (ex.Message == "filename") { fileNameFailurePropagated = true; }
Check(fileNameFailurePropagated && dialog.Calls.SequenceEqual(new[] { "filter", "execute", "filename" }) && edit.WriteCount == 0,
    "FileName getter exceptions propagate before edit assignment");

Console.WriteLine("OK: filter, execute/cancel, selected path, ordering, and exception behavior verified.");

sealed class FakeDialog : IItemDescTopListOpenFileDialog
{
    private string _filter = string.Empty;
    public List<string> Calls { get; } = [];
    public string SelectedFileName { get; set; } = string.Empty;
    public bool Result { get; set; }
    public bool ThrowOnFilter { get; set; }
    public bool ThrowOnExecute { get; set; }
    public bool ThrowOnFileName { get; set; }
    public string Filter
    {
        set
        {
            Calls.Add("filter");
            if (ThrowOnFilter) throw new IOException("filter");
            _filter = value;
        }
    }
    public string ExecutedFilter => _filter;
    public bool Execute()
    {
        Calls.Add("execute");
        if (ThrowOnExecute) throw new IOException("execute");
        return Result;
    }
    public string FileName
    {
        get
        {
            Calls.Add("filename");
            if (ThrowOnFileName) throw new IOException("filename");
            return SelectedFileName;
        }
    }
}

sealed class FakeEdit : IItemDescTopListFilePathEdit
{
    public string Text { get; set; } = string.Empty;
    public int WriteCount { get; private set; }
    string IItemDescTopListFilePathEdit.Text
    {
        get => Text;
        set { Text = value; WriteCount++; }
    }
}
