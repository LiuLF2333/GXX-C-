using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var acceptedDialog = new DialogFake
{
    Accepted = true,
    SelectedFile = @"C:\assets\login background.bmp"
};
var acceptedHost = new HostFake(acceptedDialog, "old.bmp");
Check(TFrmMain_EditBackgroundImageButtonClick.Handle(acceptedHost), "accepted dialog returns true");
Check(acceptedDialog.Filter == "位图|*.bmp", "bitmap filter text is exact");
Check(acceptedHost.EditBackgroundImageText == @"C:\assets\login background.bmp", "selected path copied verbatim");
Check(acceptedDialog.Events.SequenceEqual(["filter:位图|*.bmp", "execute", "filename"]), "filter, execute, then filename order");
Check(acceptedHost.Events.SequenceEqual([@"set:C:\assets\login background.bmp"]), "one edit assignment after acceptance");

var cancelDialog = new DialogFake
{
    Accepted = false,
    SelectedFile = @"D:\ignored.bmp"
};
var cancelHost = new HostFake(cancelDialog, "keep this path");
Check(!TFrmMain_EditBackgroundImageButtonClick.Handle(cancelHost), "cancel returns false");
Check(cancelDialog.Filter == "位图|*.bmp", "filter is still set before cancelled execution");
Check(cancelHost.EditBackgroundImageText == "keep this path", "cancel leaves edit unchanged");
Check(cancelDialog.Events.SequenceEqual(["filter:位图|*.bmp", "execute"]), "cancel does not read filename");
Check(cancelHost.Events.Count == 0, "cancel does not update UI");

var emptyPathDialog = new DialogFake { Accepted = true, SelectedFile = string.Empty };
var emptyPathHost = new HostFake(emptyPathDialog, "prior");
Check(TFrmMain_EditBackgroundImageButtonClick.Handle(emptyPathHost), "accepted empty file name still follows source assignment");
Check(emptyPathHost.EditBackgroundImageText == string.Empty, "no extra path validation is added");

Console.WriteLine("Fragment 079 background image dialog behavior checks passed.");

sealed class DialogFake : IEditBackgroundImageOpenDialog
{
    private string _filter = string.Empty;
    public bool Accepted { get; init; }
    public string SelectedFile { get; init; } = string.Empty;
    public List<string> Events { get; } = new();
    public string Filter
    {
        get => _filter;
        set { _filter = value; Events.Add("filter:" + value); }
    }
    public bool Execute()
    {
        Events.Add("execute");
        return Accepted;
    }
    public string FileName
    {
        get { Events.Add("filename"); return SelectedFile; }
    }
}

sealed class HostFake(IEditBackgroundImageOpenDialog openDialog, string initialText) : IEditBackgroundImageButtonHost
{
    private string _text = initialText;
    public IEditBackgroundImageOpenDialog OpenDialog { get; } = openDialog;
    public List<string> Events { get; } = new();
    public string EditBackgroundImageText
    {
        get => _text;
        set { _text = value; Events.Add("set:" + value); }
    }
}
