using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var affirmative = new FakeHost(TfrmGUIRecoverGuiMessageBox.IDYES);
TfrmGUI_btnRecoverGuiClick.Execute(affirmative);
Assert(affirmative.MessageCalls.SequenceEqual(new[]
{
    (TfrmGUI_btnRecoverGuiClick.ConfirmationMessage,
     TfrmGUI_btnRecoverGuiClick.ConfirmationCaption,
     TfrmGUIRecoverGuiMessageBox.MB_YESNO | TfrmGUIRecoverGuiMessageBox.MB_ICONQUESTION)
}), "confirmation message, caption, and flags preserved");
Assert(affirmative.RestoreCalls.SequenceEqual(new[]
{
    (0, false), (1, false), (2, false), (3, true), (4, true), (5, true)
}), "six restore calls and version flags are exact and ordered");
Assert(affirmative.Events.SequenceEqual(new[]
{
    "message", "restore:0:False", "restore:1:False", "restore:2:False",
    "restore:3:True", "restore:4:True", "restore:5:True"
}), "confirmation occurs before ordered restores");

foreach (int answer in new[] { 0, 7, -1 })
{
    var negative = new FakeHost(answer);
    TfrmGUI_btnRecoverGuiClick.Execute(negative);
    Assert(negative.MessageCalls.Count == 1, $"answer {answer} still prompts once");
    Assert(negative.RestoreCalls.Count == 0, $"answer {answer} does not restore files");
}

var throwing = new FakeHost(TfrmGUIRecoverGuiMessageBox.IDYES, throwOnRestoreIndex: 2);
bool exceptionPropagated = false;
try
{
    TfrmGUI_btnRecoverGuiClick.Execute(throwing);
}
catch (InvalidOperationException error) when (error.Message == "restore failed")
{
    exceptionPropagated = true;
}
Assert(exceptionPropagated, "host failure propagates");
Assert(throwing.RestoreCalls.SequenceEqual(new[] { (0, false), (1, false), (2, false) }),
    "a failed restore stops later calls");

Console.WriteLine("MakeGameLogin fragment 021 checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost(int answer, int? throwOnRestoreIndex = null) : ITfrmGUIRecoverGuiHost
{
    public List<(string Message, string Caption, uint Flags)> MessageCalls { get; } = new();
    public List<(int Index, bool VersionFlag)> RestoreCalls { get; } = new();
    public List<string> Events { get; } = new();

    public int MessageBox(string message, string caption, uint flags)
    {
        Events.Add("message");
        MessageCalls.Add((message, caption, flags));
        return answer;
    }

    public void RestoreUiFile(int index, bool versionFlag)
    {
        Events.Add($"restore:{index}:{versionFlag}");
        RestoreCalls.Add((index, versionFlag));
        if (index == throwOnRestoreIndex) throw new InvalidOperationException("restore failed");
    }
}
