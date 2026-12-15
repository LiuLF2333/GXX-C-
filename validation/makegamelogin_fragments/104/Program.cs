using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var accepted = new FakeHost { DialogResult = true, FileName = @"D:\notes\god-bless.txt", ButtonText = "old.txt" };
TFrmIntegration_btnGodBlessItemsButtonClick.Handle(accepted, new object());
Check(accepted.Events.SequenceEqual(["filter:" + TFrmIntegration_btnGodBlessItemsButtonClick.TextFileFilter, "execute", "filename", "set:" + accepted.FileName]),
    "Accepted dialog must set the exact text-file filter before execution, then copy its filename.");
Check(accepted.ButtonText == accepted.FileName, "Accepted dialog filename must replace button text.");

var cancelled = new FakeHost { DialogResult = false, FileName = "should-not-be-read.txt", ButtonText = "keep-me.txt" };
TFrmIntegration_btnGodBlessItemsButtonClick.Handle(cancelled);
Check(cancelled.Events.SequenceEqual(["filter:" + TFrmIntegration_btnGodBlessItemsButtonClick.TextFileFilter, "execute"]),
    "Cancelled dialog must stop after Execute and must not read FileName or assign button text.");
Check(cancelled.ButtonText == "keep-me.txt", "Cancelled dialog must preserve prior button text.");

var throwing = new FakeHost { ThrowOnExecute = true };
bool propagated = false;
try { TFrmIntegration_btnGodBlessItemsButtonClick.Handle(throwing); }
catch (IOException) { propagated = true; }
Check(propagated, "Dialog exceptions must propagate because Delphi handler has no exception wrapper.");
Check(throwing.Events.SequenceEqual(["filter:" + TFrmIntegration_btnGodBlessItemsButtonClick.TextFileFilter, "execute"]),
    "Filter must be assigned before Execute throws; later reads and writes must not occur.");

Console.WriteLine("OK: filter/execution/file-name order, accept/cancel behavior, and exception propagation verified.");

sealed class FakeHost : IGodBlessItemsButtonClickHost
{
    private string _filter = string.Empty;
    public bool DialogResult { get; init; }
    public bool ThrowOnExecute { get; init; }
    public string FileName { get; init; } = string.Empty;
    public string ButtonText { get; set; } = string.Empty;
    public List<string> Events { get; } = [];

    public string OpenDialogFilter
    {
        get => _filter;
        set { _filter = value; Events.Add("filter:" + value); }
    }

    public bool ExecuteOpenDialog()
    {
        Events.Add("execute");
        if (ThrowOnExecute) throw new IOException("simulated dialog failure");
        return DialogResult;
    }

    public string OpenDialogFileName
    {
        get { Events.Add("filename"); return FileName; }
    }

    public void SetGodBlessItemsButtonText(string value)
    {
        Events.Add("set:" + value);
        ButtonText = value;
    }

}
