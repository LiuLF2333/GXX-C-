using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

VerifyAcceptedSelection();
VerifyCancellation();
VerifyDialogFailureOrdering();
VerifyNullBoundaries();
Console.WriteLine("MakeGameLogin fragment 112 checks passed.");

static void VerifyAcceptedSelection()
{
    var events = new List<string>();
    var dialog = new FakeDialog(events) { Accepted = true, SelectedFileName = @"C:\Client\SetDescription.txt" };
    var edit = new FakePathEdit(events) { Text = "old-value" };
    events.Clear();

    TFrmIntegration_btnTZItemDescListButtonClick.Execute(dialog, edit);

    Check(dialog.Filter == "文本文件(*.txt)|*.txt", "exact text-file filter");
    Check(edit.Text == dialog.SelectedFileName, "selected filename copied verbatim");
    Check(events.SequenceEqual([
        "filter:文本文件(*.txt)|*.txt", "execute", "filename", "text:C:\\Client\\SetDescription.txt"]),
        "accepted dialog call order");
}

static void VerifyCancellation()
{
    var events = new List<string>();
    var dialog = new FakeDialog(events) { Accepted = false, SelectedFileName = "must-not-be-read.txt" };
    var edit = new FakePathEdit(events) { Text = "keep-this-value" };
    events.Clear();

    TFrmIntegration_btnTZItemDescListButtonClick.Execute(dialog, edit);

    Check(edit.Text == "keep-this-value", "cancel keeps the previous path");
    Check(!events.Contains("filename"), "cancel does not read FileName");
    Check(events.SequenceEqual(["filter:文本文件(*.txt)|*.txt", "execute"]), "cancel call order");
}

static void VerifyDialogFailureOrdering()
{
    var events = new List<string>();
    var dialog = new FakeDialog(events) { ThrowOnExecute = true };
    var edit = new FakePathEdit(events) { Text = "unchanged" };
    events.Clear();

    Expect<IOException>(() => TFrmIntegration_btnTZItemDescListButtonClick.Execute(dialog, edit),
        "Execute exceptions propagate");
    Check(edit.Text == "unchanged", "failed Execute leaves edit unchanged");
    Check(events.SequenceEqual(["filter:文本文件(*.txt)|*.txt", "execute"]),
        "filter is set before Execute and filename is not read after failure");
}

static void VerifyNullBoundaries()
{
    var events = new List<string>();
    var dialog = new FakeDialog(events);
    var edit = new FakePathEdit(events);
    Expect<ArgumentNullException>(() => TFrmIntegration_btnTZItemDescListButtonClick.Execute(null!, edit),
        "dialog adapter is required");
    Expect<ArgumentNullException>(() => TFrmIntegration_btnTZItemDescListButtonClick.Execute(dialog, null!),
        "edit adapter is required");
    Check(events.Count == 0, "null arguments fail before touching host objects");
}

static void Check(bool condition, string scenario)
{
    if (!condition) throw new InvalidOperationException("Check failed: " + scenario);
}

static void Expect<T>(Action action, string scenario) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException("Expected " + typeof(T).Name + ": " + scenario);
}

sealed class FakeDialog(List<string> events) : ITZItemDescOpenDialog
{
    private string _filter = string.Empty;
    public bool Accepted { get; init; }
    public bool ThrowOnExecute { get; init; }
    public string SelectedFileName { get; init; } = string.Empty;
    public string Filter
    {
        get => _filter;
        set { _filter = value; events.Add("filter:" + value); }
    }
    public string FileName
    {
        get { events.Add("filename"); return SelectedFileName; }
    }
    public bool Execute()
    {
        events.Add("execute");
        if (ThrowOnExecute) throw new IOException("dialog failed");
        return Accepted;
    }
}

sealed class FakePathEdit(List<string> events) : ITZItemDescPathEdit
{
    private string _text = string.Empty;
    public string Text
    {
        get => _text;
        set { _text = value; events.Add("text:" + value); }
    }
}
