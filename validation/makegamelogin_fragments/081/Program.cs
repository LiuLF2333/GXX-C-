using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var dialog = new FakeDialog { FileName = @"C:\Games\素材\client-icon.ico", ExecuteResult = true };
var host = new FakeHost(dialog) { LinkIcoText = "previous.ico" };
host.EditWrites = 0;

bool selected = TFrmMain_edtLinkICOButtonClick.Handle(host);
Check(selected, "selection returns true");
Check(dialog.Filter == "ICO图标|*.ico", "exact ICO dialog filter");
Check(dialog.ExecuteCalls == 1, "dialog executes once");
Check(host.LinkIcoText == @"C:\Games\素材\client-icon.ico", "selected file path is copied verbatim");
Check(host.EditWrites == 1, "selection updates control once");

dialog.ExecuteResult = false;
dialog.FileName = @"D:\ignored\cancelled.ico";
host.LinkIcoText = "keep-this-value.ico";
host.EditWrites = 0;
selected = TFrmMain_edtLinkICOButtonClick.Handle(host);
Check(!selected, "cancel returns false");
Check(dialog.Filter == "ICO图标|*.ico", "filter is assigned before cancelled execution too");
Check(dialog.ExecuteCalls == 2, "cancel still executes dialog once");
Check(host.LinkIcoText == "keep-this-value.ico" && host.EditWrites == 0, "cancel leaves control unchanged");

Console.WriteLine("TFrmMain ICO dialog handler checks passed.");

sealed class FakeDialog : ILinkIcoOpenDialog
{
    public string Filter { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public bool ExecuteResult { get; set; }
    public int ExecuteCalls { get; private set; }
    public bool Execute() { ExecuteCalls++; return ExecuteResult; }
}

sealed class FakeHost(ILinkIcoOpenDialog openDialog) : ITFrmMainEdtLinkIcoButtonClickHost
{
    private string _linkIcoText = string.Empty;
    public ILinkIcoOpenDialog OpenDialog { get; } = openDialog;
    public int EditWrites { get; set; }
    public string LinkIcoText
    {
        get => _linkIcoText;
        set { _linkIcoText = value; EditWrites++; }
    }
}
