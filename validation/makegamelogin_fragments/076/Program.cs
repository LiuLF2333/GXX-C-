using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var enabledHost = new RecordingHost(true);
TFrmMain_chkGamePlanClick.Handle(enabledHost);
Check(enabledHost.Events.SequenceEqual(new[] { "read:True", "enable:True", "read:True" }),
    "checked flow must read, enable, reread, then return without a warning");
Check(enabledHost.Messages.Count == 0, "checked mode does not show a warning");

var disabledHost = new RecordingHost(false);
TFrmMain_chkGamePlanClick.Handle(disabledHost);
Check(disabledHost.Events.SequenceEqual(new[] { "read:False", "enable:False", "read:False", "message" }),
    "unchecked flow must disable the edit before showing the warning");
var warning = disabledHost.Messages.Single();
Check(warning.Text == "你没有集成系统必备补丁，缺少该补丁登录器不能正常启动！", "warning text matches the Delphi literal");
Check(warning.Caption == "提示", "UpdatePatchMode uses the default prompt caption");
Check(warning.Flags == 0x40, "UpdatePatchMode kind 0 maps to MB_ICONASTERISK");

var changingHost = new ChangingHost();
TFrmMain_chkGamePlanClick.Handle(changingHost);
Check(changingHost.ReadCount == 2, "the original handler reads Checked twice");
Check(changingHost.EnabledValue is true && changingHost.MessageCount == 1,
    "the second Checked read decides the warning independently of the first read");

Console.WriteLine("TFrmMain.chkGamePlanClick compatibility checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingHost(bool checkedValue) : IGamePlanClickHost
{
    public List<string> Events { get; } = [];
    public List<(string Text, string Caption, uint Flags)> Messages { get; } = [];
    public bool GamePlanChecked { get { Events.Add($"read:{checkedValue}"); return checkedValue; } }
    public void SetGamePlanEditEnabled(bool enabled) => Events.Add($"enable:{enabled}");
    public void ShowMessage(string text, string caption, uint messageBoxFlags)
    {
        Events.Add("message");
        Messages.Add((text, caption, messageBoxFlags));
    }
}

sealed class ChangingHost : IGamePlanClickHost
{
    public int ReadCount { get; private set; }
    public bool? EnabledValue { get; private set; }
    public int MessageCount { get; private set; }
    public bool GamePlanChecked => ++ReadCount == 1;
    public void SetGamePlanEditEnabled(bool enabled) => EnabledValue = enabled;
    public void ShowMessage(string text, string caption, uint messageBoxFlags) => MessageCount++;
}
