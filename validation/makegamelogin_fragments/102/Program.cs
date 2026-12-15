using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var dialog = new FakeOpenFileDialog { SelectedFileName = @"C:\Guard\fddll.dll", Result = true };
var edit = new FakeButtonEdit { Text = "old.dll" };
var handler = new TFrmIntegrationBtnFDDllFileButtonClick(new FakeHost(dialog, edit));

handler.ButtonClick(new object(), EventArgs.Empty);
Assert(dialog.Filter == "Dll文件(*.dll)|*.dll", "exact dialog filter");
Assert(dialog.Calls.SequenceEqual(new[] { "Filter", "Execute", "FileName" }), "filter -> execute -> filename order");
Assert(edit.Text == @"C:\Guard\fddll.dll", "selected path is copied verbatim");

// Cancel must not replace the previously entered path, although the filter is still assigned
// and Execute is still called before the result is examined.
dialog = new FakeOpenFileDialog { SelectedFileName = @"C:\ignored\other.dll", Result = false };
edit = new FakeButtonEdit { Text = "keep-this.dll" };
handler = new TFrmIntegrationBtnFDDllFileButtonClick(new FakeHost(dialog, edit));
handler.ButtonClick(null, EventArgs.Empty);
Assert(dialog.Calls.SequenceEqual(new[] { "Filter", "Execute" }), "cancel does not read FileName");
Assert(edit.Text == "keep-this.dll", "cancel preserves existing text");

// Errors are not caught by the Delphi handler; ensure the port also lets them propagate and
// does not touch the target edit if dialog execution fails.
dialog = new FakeOpenFileDialog { ThrowsOnExecute = true };
edit = new FakeButtonEdit { Text = "unchanged.dll" };
handler = new TFrmIntegrationBtnFDDllFileButtonClick(new FakeHost(dialog, edit));
var propagated = false;
try { handler.ButtonClick(null, EventArgs.Empty); }
catch (IOException) { propagated = true; }
Assert(propagated, "dialog exceptions propagate");
Assert(dialog.Calls.SequenceEqual(new[] { "Filter", "Execute" }), "failure stops before filename read");
Assert(edit.Text == "unchanged.dll", "failure preserves target text");

Console.WriteLine("Integration DLL picker handler checks passed.");

sealed class FakeOpenFileDialog : IIntegrationFdDllOpenFileDialog
{
    private string _filter = string.Empty;
    public string Filter
    {
        get => _filter;
        set { Calls.Add("Filter"); _filter = value; }
    }
    public bool Result { get; set; }
    public bool ThrowsOnExecute { get; set; }
    public string SelectedFileName { get; set; } = string.Empty;
    public List<string> Calls { get; } = new();
    public bool Execute()
    {
        Calls.Add("Execute");
        if (ThrowsOnExecute) throw new IOException("simulated native dialog failure");
        return Result;
    }
    public string FileName
    {
        get { Calls.Add("FileName"); return SelectedFileName; }
    }
}

sealed class FakeButtonEdit : IIntegrationFdDllButtonEdit
{
    public string Text { get; set; } = string.Empty;
}

sealed class FakeHost(IIntegrationFdDllOpenFileDialog dialog, IIntegrationFdDllButtonEdit edit) : IIntegrationDllFilePickerHost
{
    public IIntegrationFdDllOpenFileDialog OpenDialog { get; } = dialog;
    public IIntegrationFdDllButtonEdit FDDllFileButton { get; } = edit;
}
