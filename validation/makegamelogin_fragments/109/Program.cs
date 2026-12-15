using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var accepted = new FakeForm("old-config.dat", true, "D:\\MirServer\\Npc\\custom.dat");
TFrmIntegration_btnNpcConfigButtonClick.Execute(accepted);
Check(accepted.Events.SequenceEqual(["filter", "execute", "filename", "assign"]), "filter, Execute, FileName, then edit assignment ordering");
Check(accepted.Dialog.Filter == TFrmIntegration_btnNpcConfigButtonClick.NpcConfigFilter, "exact custom-NPC .dat filter");
Check(accepted.NpcConfigButtonText == "D:\\MirServer\\Npc\\custom.dat", "accepted selection updates button edit");

var canceled = new FakeForm("existing.dat", false, "must-not-read.dat");
TFrmIntegration_btnNpcConfigButtonClick.Execute(canceled);
Check(canceled.NpcConfigButtonText == "existing.dat", "cancel preserves prior edit text");
Check(canceled.Events.SequenceEqual(["filter", "execute"]), "cancel does not read FileName or assign edit text");

var repeated = new FakeForm("first", true, "second");
repeated.OpenDialog.Filter = "stale-filter";
TFrmIntegration_btnNpcConfigButtonClick.Execute(repeated);
Check(repeated.Dialog.Filter == TFrmIntegration_btnNpcConfigButtonClick.NpcConfigFilter, "filter is reset on every invocation");

var throwing = new FakeForm("preserved", true, "unused") { ThrowOnExecute = true };
bool exceptionPropagated = false;
try
{
    TFrmIntegration_btnNpcConfigButtonClick.Execute(throwing);
}
catch (IOException)
{
    exceptionPropagated = true;
}
Check(exceptionPropagated && throwing.NpcConfigButtonText == "preserved", "dialog exception propagates before edit assignment");
Check(throwing.Events.SequenceEqual(["filter", "execute"]), "dialog exception occurs after filter is assigned");

Console.WriteLine("MakeGameLogin fragment 109 checks passed.");

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException($"Failed: {description}");
}

sealed class FakeForm : ITFrmIntegrationNpcConfigForm
{
    private string _buttonText;
    public FakeDialog Dialog { get; }
    public IList<string> Events { get; } = new List<string>();
    public bool ThrowOnExecute { get => Dialog.ThrowOnExecute; set => Dialog.ThrowOnExecute = value; }
    public INpcConfigOpenDialog OpenDialog => Dialog;
    public string NpcConfigButtonText
    {
        get => _buttonText;
        set { Events.Add("assign"); _buttonText = value; }
    }
    public FakeForm(string buttonText, bool result, string fileName)
    {
        _buttonText = buttonText;
        Dialog = new FakeDialog(Events, result, fileName);
    }
}

sealed class FakeDialog(IList<string> events, bool result, string fileName) : INpcConfigOpenDialog
{
    private string _filter = string.Empty;
    public bool ThrowOnExecute { get; set; }
    public string Filter
    {
        get => _filter;
        set { events.Add("filter"); _filter = value; }
    }
    public string FileName
    {
        get { events.Add("filename"); return fileName; }
    }
    public bool Execute()
    {
        events.Add("execute");
        if (ThrowOnExecute) throw new IOException("dialog failure");
        return result;
    }
}
