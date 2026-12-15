using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

VerifySuccessOrder();
VerifySaveFailureStopsFollowingEffects();
VerifyMessageFailureStopsRefresh();
Console.WriteLine("MakeGameLogin fragment 022 checks passed.");

static void VerifySuccessOrder()
{
    var host = new RecordingHost();
    TfrmGUI_btnSaveGuiClick.Execute(host);
    Check(host.Events.SequenceEqual(new[] { "save", "message:保存配置成功！", "refresh" }), "success call order and message text");
}

static void VerifySaveFailureStopsFollowingEffects()
{
    var host = new RecordingHost { FailOn = "save" };
    try { TfrmGUI_btnSaveGuiClick.Execute(host); throw new InvalidOperationException("save exception should propagate"); }
    catch (IOException ex) when (ex.Message == "save failed") { }
    Check(host.Events.SequenceEqual(new[] { "save" }), "save failure prevents message and refresh");
}

static void VerifyMessageFailureStopsRefresh()
{
    var host = new RecordingHost { FailOn = "message" };
    try { TfrmGUI_btnSaveGuiClick.Execute(host); throw new InvalidOperationException("message exception should propagate"); }
    catch (IOException ex) when (ex.Message == "message failed") { }
    Check(host.Events.SequenceEqual(new[] { "save", "message:保存配置成功！" }), "message failure prevents refresh");
}

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + description);
}

sealed class RecordingHost : ITfrmGUISaveGuiHost
{
    public List<string> Events { get; } = [];
    public string? FailOn { get; init; }
    public void SaveGuiConfig()
    {
        Events.Add("save");
        if (FailOn == "save") throw new IOException("save failed");
    }
    public void ShowMessage(string message)
    {
        Events.Add("message:" + message);
        if (FailOn == "message") throw new IOException("message failed");
    }
    public void RefreshMainForm() => Events.Add("refresh");
}
