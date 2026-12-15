using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

VerifySelectedPathAndOrdering();
VerifyCancelLeavesEditUnchangedAndDoesNotReadFileName();
VerifyExceptionsPropagateAtTheirOriginalStages();
VerifyNullHostIsRejected();
Console.WriteLine("MakeGameLogin fragment 107 checks passed.");

static void VerifySelectedPathAndOrdering()
{
    var host = new FakeHost { ExecuteResult = true, SelectedFileName = @"D:\Config\魔法.dat" };
    host.Button.Text = "old.dat";
    host.Events.Clear();

    TFrmIntegration_btnMagicConfigButtonClick.Handle(host, new object());

    Check(host.Dialog.Filter == TFrmIntegration_btnMagicConfigButtonClick.MagicConfigFileFilter,
        "the exact custom magic config filter is assigned");
    Check(host.Button.Text == @"D:\Config\魔法.dat", "selected FileName copied verbatim");
    Check(host.Events.SequenceEqual(["get-dialog", "set-filter", "execute", "get-file-name", "get-button", "set-text"]),
        "filter, Execute, filename read, and edit assignment ordering");
}

static void VerifyCancelLeavesEditUnchangedAndDoesNotReadFileName()
{
    var host = new FakeHost { ExecuteResult = false };
    host.Button.Text = "existing.dat";
    host.Dialog.ThrowOnFileNameRead = true;
    host.Events.Clear();

    TFrmIntegration_btnMagicConfigButtonClick.Handle(host);

    Check(host.Button.Text == "existing.dat", "cancel preserves prior text");
    Check(!host.Dialog.FileNameRead, "cancel does not query dialog FileName");
    Check(host.Events.SequenceEqual(["get-dialog", "set-filter", "execute"]), "cancel stops after Execute");
}

static void VerifyExceptionsPropagateAtTheirOriginalStages()
{
    var filterHost = new FakeHost();
    filterHost.Dialog.ThrowOnFilterWrite = true;
    CheckThrows<IOException>(() => TFrmIntegration_btnMagicConfigButtonClick.Handle(filterHost), "filter setter exception propagates");
    Check(filterHost.Events.SequenceEqual(["get-dialog", "set-filter"]), "filter failure prevents dialog execution");

    var executeHost = new FakeHost();
    executeHost.Dialog.ThrowOnExecute = true;
    CheckThrows<InvalidOperationException>(() => TFrmIntegration_btnMagicConfigButtonClick.Handle(executeHost), "dialog Execute exception propagates");
    Check(executeHost.Events.SequenceEqual(["get-dialog", "set-filter", "execute"]), "Execute failure prevents FileName/control access");

    var fileNameHost = new FakeHost { ExecuteResult = true };
    fileNameHost.Dialog.ThrowOnFileNameRead = true;
    CheckThrows<UnauthorizedAccessException>(() => TFrmIntegration_btnMagicConfigButtonClick.Handle(fileNameHost), "FileName getter exception propagates");
    Check(fileNameHost.Events.SequenceEqual(["get-dialog", "set-filter", "execute", "get-file-name"]), "FileName failure prevents edit assignment");

    var buttonHost = new FakeHost { ExecuteResult = true, SelectedFileName = "selected.dat" };
    buttonHost.Button.ThrowOnTextWrite = true;
    CheckThrows<ArgumentException>(() => TFrmIntegration_btnMagicConfigButtonClick.Handle(buttonHost), "button Text setter exception propagates");
    Check(buttonHost.Events.SequenceEqual(["get-dialog", "set-filter", "execute", "get-file-name", "get-button", "set-text"]), "button failure occurs after filename retrieval");
}

static void VerifyNullHostIsRejected() =>
    CheckThrows<ArgumentNullException>(() => TFrmIntegration_btnMagicConfigButtonClick.Handle(null!), "null host rejected");

static void CheckThrows<TException>(Action action, string description) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException(description);
}

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
}

sealed class FakeHost : IIntegrationMagicConfigPickerHost
{
    public List<string> Events { get; } = [];
    public FakeDialog Dialog { get; } = new();
    public FakeButton Button { get; } = new();
    public bool ExecuteResult { set => Dialog.ExecuteResult = value; }
    public string SelectedFileName { set => Dialog.SelectedFileName = value; }
    public IMagicConfigOpenDialog OpenDialog
    {
        get { Events.Add("get-dialog"); return Dialog; }
    }
    public IMagicConfigButtonEdit MagicConfigButton
    {
        get { Events.Add("get-button"); return Button; }
    }

    public FakeHost()
    {
        Dialog.Events = Events;
        Button.Events = Events;
    }
}

sealed class FakeDialog : IMagicConfigOpenDialog
{
    public List<string> Events { private get; set; } = [];
    public bool ExecuteResult { private get; set; }
    public string SelectedFileName { private get; set; } = string.Empty;
    public bool ThrowOnFilterWrite { private get; set; }
    public bool ThrowOnExecute { private get; set; }
    public bool ThrowOnFileNameRead { private get; set; }
    public bool FileNameRead { get; private set; }
    private string _filter = string.Empty;
    public string Filter
    {
        get => _filter;
        set
        {
            Events.Add("set-filter");
            if (ThrowOnFilterWrite) throw new IOException("filter failed");
            _filter = value;
        }
    }
    public bool Execute()
    {
        Events.Add("execute");
        if (ThrowOnExecute) throw new InvalidOperationException("dialog failed");
        return ExecuteResult;
    }
    public string FileName
    {
        get
        {
            Events.Add("get-file-name");
            FileNameRead = true;
            if (ThrowOnFileNameRead) throw new UnauthorizedAccessException("file name unavailable");
            return SelectedFileName;
        }
    }
}

sealed class FakeButton : IMagicConfigButtonEdit
{
    public List<string> Events { private get; set; } = [];
    public bool ThrowOnTextWrite { private get; set; }
    private string _text = string.Empty;
    public string Text
    {
        get => _text;
        set
        {
            Events.Add("set-text");
            if (ThrowOnTextWrite) throw new ArgumentException("button assignment failed");
            _text = value;
        }
    }
}
