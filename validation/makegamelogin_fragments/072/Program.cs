using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new Host { Dirty = true };
TFrmMain_ButtonSaveConfigClick.Handle(null, host);
Check(host.Calls.SequenceEqual(new[] { "save", "message" }), "save happens before success message");
Check(host.Message == (TFrmMain_ButtonSaveConfigClick.SuccessText,
    TFrmMain_ButtonSaveConfigClick.SuccessCaption, TFrmMain_ButtonSaveConfigClick.MB_ICONQUESTION),
    "success message text, caption, and MB_ICONQUESTION flag");
Check(!host.Dirty, "successful SaveAllConfig clears the shared dirty flag");

var failedSave = new Host { Dirty = true, FailSave = true };
try
{
    TFrmMain_ButtonSaveConfigClick.Handle(null, failedSave);
    throw new InvalidOperationException("save exception should propagate");
}
catch (IOException ex) when (ex.Message == "write failed") { }
Check(failedSave.Calls.SequenceEqual(new[] { "save" }), "failed save suppresses success message");
Check(failedSave.Dirty, "failed save leaves dirty state unchanged");

var failedMessage = new Host { Dirty = false, FailMessage = true };
try
{
    TFrmMain_ButtonSaveConfigClick.Handle(null, failedMessage);
    throw new InvalidOperationException("message exception should propagate");
}
catch (InvalidOperationException ex) when (ex.Message == "message failed") { }
Check(failedMessage.Calls.SequenceEqual(new[] { "save", "message" }), "message is attempted after completed save");
Check(!failedMessage.Dirty, "successful save dirty-state result is retained if dialog fails");

Console.WriteLine("MGL fragment 072 checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class Host : ITFrmMainButtonSaveConfigClickHost
{
    public bool Dirty { get; set; }
    public bool FailSave { get; set; }
    public bool FailMessage { get; set; }
    public List<string> Calls { get; } = new();
    public (string Text, string Caption, uint Flags)? Message { get; private set; }

    public void SaveAllConfig()
    {
        Calls.Add("save");
        if (FailSave) throw new IOException("write failed");
        // The host's real SaveAllConfig implementation clears Dirty only after
        // its ordered config/list writes complete; this harness mirrors success.
        Dirty = false;
    }

    public void ShowMessageBox(string text, string caption, uint flags)
    {
        Calls.Add("message");
        Message = (text, caption, flags);
        if (FailMessage) throw new InvalidOperationException("message failed");
    }
}
