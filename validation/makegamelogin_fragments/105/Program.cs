using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var dialog = new OpenDialogStub { IsAccepted = true, SelectedFile = @"C:\game\Data\ItemDesc.txt" };
var edit = new PathEditStub { Text = "old.txt" };
var handler = new TFrmIntegration_btnItemDescListButtonClick(dialog, edit);
handler.OnButtonClick(new object());
Require(dialog.Filter == TFrmIntegration_btnItemDescListButtonClick.TextFileFilter, "assign exact text-file filter");
Require(edit.Text == @"C:\game\Data\ItemDesc.txt", "accepted path updates the edit");
Require(dialog.Trace.SequenceEqual(new[] { "filter:set", "execute", "filename:get" }), "accepted operation order");

dialog = new OpenDialogStub { IsAccepted = false, SelectedFile = "must-not-be-read.txt" };
edit = new PathEditStub { Text = "keep.txt" };
handler = new TFrmIntegration_btnItemDescListButtonClick(dialog, edit);
handler.OnButtonClick(null);
Require(dialog.Filter == TFrmIntegration_btnItemDescListButtonClick.TextFileFilter, "filter is assigned even when canceled");
Require(edit.Text == "keep.txt", "cancel leaves prior edit text unchanged");
Require(dialog.Trace.SequenceEqual(new[] { "filter:set", "execute" }), "cancel does not read FileName");

dialog = new OpenDialogStub { ExecuteError = new IOException("dialog failure") };
edit = new PathEditStub { Text = "keep-on-error.txt" };
handler = new TFrmIntegration_btnItemDescListButtonClick(dialog, edit);
try
{
    handler.OnButtonClick(null);
    throw new InvalidOperationException("dialog error should propagate");
}
catch (IOException error) when (error.Message == "dialog failure") { }
Require(edit.Text == "keep-on-error.txt", "execute exception does not change edit text");
Require(dialog.Trace.SequenceEqual(new[] { "filter:set", "execute" }), "error preserves operation order");

dialog = new OpenDialogStub { IsAccepted = true, FileNameError = new IOException("filename failure") };
edit = new PathEditStub { Text = "keep-on-filename-error.txt" };
handler = new TFrmIntegration_btnItemDescListButtonClick(dialog, edit);
try
{
    handler.OnButtonClick(null);
    throw new InvalidOperationException("filename error should propagate");
}
catch (IOException error) when (error.Message == "filename failure") { }
Require(edit.Text == "keep-on-filename-error.txt", "filename exception does not change edit text");
Require(dialog.Trace.SequenceEqual(new[] { "filter:set", "execute", "filename:get" }), "filename read follows successful execute");

Console.WriteLine("MGL fragment 105 behavior checks passed.");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class OpenDialogStub : IIntegrationItemDescOpenDialog
{
    private string _filter = string.Empty;
    public List<string> Trace { get; } = [];
    public bool IsAccepted { get; init; }
    public string SelectedFile { get; init; } = string.Empty;
    public Exception? ExecuteError { get; init; }
    public Exception? FileNameError { get; init; }
    public string Filter { get => _filter; set { Trace.Add("filter:set"); _filter = value; } }
    public bool Execute()
    {
        Trace.Add("execute");
        if (ExecuteError is not null) throw ExecuteError;
        return IsAccepted;
    }
    public string FileName
    {
        get
        {
            Trace.Add("filename:get");
            if (FileNameError is not null) throw FileNameError;
            return SelectedFile;
        }
    }
}

sealed class PathEditStub : IIntegrationItemDescPathEdit
{
    public string Text { get; set; } = string.Empty;
}
