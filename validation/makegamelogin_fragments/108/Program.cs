using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

const string expectedFilter = "自定义怪物配置文件(*.dat)|*.dat";

var accepted = new FakeHost(accepted: true, fileName: @"D:\Config\Monster.dat")
{
    MonsterText = "old.dat"
};
TFrmIntegration_btnMonsterConfigButtonClick.Handle(accepted, sender: new object());
Check(accepted.Dialog.Filter == expectedFilter, "sets exact monster config filter");
Check(accepted.MonsterText == @"D:\Config\Monster.dat", "accepted dialog copies file name to edit");
Check(accepted.Events.SequenceEqual(new[] { "get-dialog", "set-filter", "execute", "get-file-name", "get-edit", "set-text" }),
    "filter, execute, file name and target access order: " + string.Join(",", accepted.Events));

var cancelled = new FakeHost(accepted: false, fileName: @"D:\ignored.dat") { MonsterText = "keep.dat" };
TFrmIntegration_btnMonsterConfigButtonClick.Handle(cancelled);
Check(cancelled.Dialog.Filter == expectedFilter, "filter is set before cancelled dialog");
Check(cancelled.MonsterText == "keep.dat", "cancel preserves existing text");
Check(cancelled.Events.SequenceEqual(new[] { "get-dialog", "set-filter", "execute" }),
    "cancel does not read file name or access edit");

var failedDialog = new FakeHost(accepted: false, fileName: "unused") { MonsterText = "preserve" };
failedDialog.Dialog.ExecuteException = new InvalidOperationException("dialog failure");
try
{
    TFrmIntegration_btnMonsterConfigButtonClick.Handle(failedDialog);
    throw new InvalidOperationException("Expected Execute failure to propagate.");
}
catch (InvalidOperationException ex) when (ex.Message == "dialog failure") { }
Check(failedDialog.MonsterText == "preserve", "dialog exception prevents file-edit mutation");

try
{
    TFrmIntegration_btnMonsterConfigButtonClick.Handle(null!);
    throw new InvalidOperationException("Null host should be rejected at the adapter boundary.");
}
catch (ArgumentNullException) { }

Console.WriteLine("Fragment 108 behavior checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost : ITFrmIntegrationMonsterConfigHost
{
    public FakeHost(bool accepted, string fileName)
    {
        Events = new List<string>();
        Dialog = new FakeDialog(Events, accepted, fileName);
        Edit = new FakeEdit(Events);
    }

    public List<string> Events { get; }
    public FakeDialog Dialog { get; }
    public FakeEdit Edit { get; }
    public string MonsterText { get => Edit.CurrentText; set => Edit.Reset(value); }
    public IMonsterConfigOpenDialog OpenDialog { get { Events.Add("get-dialog"); return Dialog; } }
    public IMonsterConfigFileEdit MonsterConfigButton { get { Events.Add("get-edit"); return Edit; } }
}

sealed class FakeDialog(List<string> events, bool accepted, string fileName) : IMonsterConfigOpenDialog
{
    private string _filter = string.Empty;
    public InvalidOperationException? ExecuteException { get; set; }
    public string Filter
    {
        get => _filter;
        set { events.Add("set-filter"); _filter = value; }
    }
    public string FileName
    {
        get { events.Add("get-file-name"); return fileName; }
    }
    public bool Execute()
    {
        events.Add("execute");
        if (ExecuteException is not null) throw ExecuteException;
        return accepted;
    }
}

sealed class FakeEdit(List<string> events) : IMonsterConfigFileEdit
{
    private string _text = string.Empty;
    public string CurrentText => _text;
    public void Reset(string value) => _text = value;
    public string Text
    {
        get { events.Add("get-text"); return _text; }
        set { events.Add("set-text"); _text = value; }
    }
}
