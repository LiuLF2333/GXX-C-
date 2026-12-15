using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var yes = new RecordingApplication(UpdateGateFormCloseQueryPolicy.IdYes);
bool canClose = false;
UpdateGateFormCloseQueryPolicy.Apply(ref canClose, yes);
Check(canClose, "IDYES permits close");
Check(yes.Calls.SequenceEqual(new[] { (UpdateGateFormCloseQueryPolicy.Prompt, UpdateGateFormCloseQueryPolicy.Caption, 0x24u) }),
    "passes exact Delphi text, caption, and MB_YESNO|MB_ICONQUESTION flags once");

var no = new RecordingApplication(7);
canClose = true;
UpdateGateFormCloseQueryPolicy.Apply(ref canClose, no);
Check(!canClose, "every non-IDYES response cancels close");
Check(no.Calls.Count == 1, "non-IDYES response still prompts once");

var throwing = new RecordingApplication(0) { Failure = new InvalidOperationException("VCL message box") };
canClose = true;
try
{
    UpdateGateFormCloseQueryPolicy.Apply(ref canClose, throwing);
    throw new InvalidOperationException("expected exception");
}
catch (InvalidOperationException ex) when (ex.Message == "VCL message box") { }
Check(canClose, "exception leaves the var CanClose value unchanged because assignment follows MessageBox");
Check(throwing.Calls.Count == 1, "message box exception propagates after one call");

try
{
    UpdateGateFormCloseQueryPolicy.Apply(ref canClose, null!);
    throw new InvalidOperationException("expected null host exception");
}
catch (ArgumentNullException ex) when (ex.ParamName == "application") { }

Console.WriteLine("Wave7 FormCloseQuery checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingApplication(int result) : IUpdateGateCloseConfirmation
{
    public Exception? Failure { get; init; }
    public List<(string Text, string Caption, uint Flags)> Calls { get; } = [];
    public int MessageBox(string text, string caption, uint flags)
    {
        Calls.Add((text, caption, flags));
        if (Failure is not null) throw Failure;
        return result;
    }
}
