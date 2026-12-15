using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new RecordingHost { RadioOrdinaryChecked = false };
TFrmMain_RadioOrdinaryClick.Handle(host);
Check(host.ReadCount == 1, "unchecked state read once");
Check(host.Messages.Count == 0, "unchecked radio does not show a message");

host.RadioOrdinaryChecked = true;
TFrmMain_RadioOrdinaryClick.Handle(host);
Check(host.ReadCount == 2, "checked state read once");
Check(host.Messages.Count == 1, "checked radio shows one message");
var message = host.Messages.Single();
Check(message.Text == "不加壳登录器，可自行加其他壳做免杀", "exact prompt text");
Check(message.Caption == "提示", "default UpdatePatchMode caption");
Check(message.Flags == 0x40, "MB_ICONASTERISK flags");

Console.WriteLine("RadioOrdinaryClick behavior checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Failed: {name}");
}

sealed class RecordingHost : IRadioOrdinaryClickHost
{
    private bool _checked;
    public bool RadioOrdinaryChecked
    {
        get { ReadCount++; return _checked; }
        set => _checked = value;
    }
    public int ReadCount { get; private set; }
    public List<(string Text, string Caption, uint Flags)> Messages { get; } = new();
    public void ShowMessage(string text, string caption, uint messageBoxFlags) =>
        Messages.Add((text, caption, messageBoxFlags));
}
