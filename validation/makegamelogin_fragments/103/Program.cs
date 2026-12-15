using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

const string oldPath = "old-filter.txt";
var edit = new FakeEdit { Text = oldPath };
var dialog = new FakeDialog { Result = true, SelectedFileName = @"C:\data\filter.txt" };
var host = new FakeHost(dialog, edit);

TFrmIntegration_btnFilterItemListButtonClick.Execute(sender: new object(), host);
Assert(dialog.Filter == TFrmIntegration_btnFilterItemListButtonClick.TextFileFilter, "dialog filter set before use");
Assert(dialog.Calls.SequenceEqual(new[] { "set-filter", "execute", "filename" }), "dialog call order and lazy FileName access");
Assert(edit.Text == @"C:\data\filter.txt", "accepted file updates button edit text");

edit.Text = oldPath;
dialog.Reset();
dialog.Result = false;
dialog.SelectedFileName = "must-not-be-read.txt";
TFrmIntegration_btnFilterItemListButtonClick.Execute(null, host);
Assert(dialog.Filter == TFrmIntegration_btnFilterItemListButtonClick.TextFileFilter, "filter is still assigned when canceled");
Assert(dialog.Calls.SequenceEqual(new[] { "set-filter", "execute" }), "cancel does not read FileName");
Assert(edit.Text == oldPath, "cancel preserves existing text");

// Exceptions from Execute and FileName propagate in source order. A failing
// dialog does not modify the edit; a failing FileName read occurs before its setter.
edit.Text = oldPath;
dialog.Reset();
dialog.ExecuteException = new IOException("dialog failure");
Expect<IOException>(() => TFrmIntegration_btnFilterItemListButtonClick.Execute(null, host));
Assert(dialog.Calls.SequenceEqual(new[] { "set-filter", "execute" }) && edit.Text == oldPath,
    "Execute failure propagates without changing edit");

dialog.Reset();
dialog.Result = true;
dialog.FileNameException = new IOException("filename failure");
Expect<IOException>(() => TFrmIntegration_btnFilterItemListButtonClick.Execute(null, host));
Assert(dialog.Calls.SequenceEqual(new[] { "set-filter", "execute", "filename" }) && edit.Text == oldPath,
    "FileName failure propagates before setting edit");

Expect<ArgumentNullException>(() => TFrmIntegration_btnFilterItemListButtonClick.Execute(null, null!));
Console.WriteLine("FilterItemListButtonClick behavior checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Failed: " + message);
}

static void Expect<TException>(Action action) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
}

sealed class FakeHost(FakeDialog dialog, FakeEdit edit) : ITFrmIntegrationFilterItemListHost
{
    public IIntegrationFilterItemListOpenFileDialog OpenDialog => dialog;
    public IIntegrationFileNameEdit FilterItemListEdit => edit;
}

sealed class FakeEdit : IIntegrationFileNameEdit
{
    public string Text { get; set; } = string.Empty;
}

sealed class FakeDialog : IIntegrationFilterItemListOpenFileDialog
{
    private string _filter = string.Empty;
    public string Filter
    {
        get => _filter;
        set { Calls.Add("set-filter"); _filter = value; }
    }
    public bool Result { get; set; }
    public string SelectedFileName { get; set; } = string.Empty;
    public IOException? ExecuteException { get; set; }
    public IOException? FileNameException { get; set; }
    public List<string> Calls { get; } = new();

    public bool Execute()
    {
        Calls.Add("execute");
        if (ExecuteException is not null) throw ExecuteException;
        return Result;
    }

    public string FileName
    {
        get
        {
            Calls.Add("filename");
            if (FileNameException is not null) throw FileNameException;
            return SelectedFileName;
        }
    }

    public void Reset()
    {
        Calls.Clear();
        ExecuteException = null;
        FileNameException = null;
    }
}
