using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new Host(false);
TfrmGUI_cbbOtherHintAlignmentChange.Execute(host);
Check(host.SaveHintTextEnabled, "change enables SaveHintText unconditionally");
Check(host.Writes == 1, "handler performs exactly one property write");

host.SaveHintTextEnabled = false;
int writesBeforeSecondChange = host.Writes;
TfrmGUI_cbbOtherHintAlignmentChange.Execute(host);
Check(host.SaveHintTextEnabled && host.Writes == writesBeforeSecondChange + 1, "repeated change remains an unconditional enable");
Console.WriteLine("MakeGameLogin fragment 026 checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Check failed: " + message);
}

sealed class Host : ITfrmGUICbbOtherHintAlignmentChangeHost
{
    private bool _saveHintTextEnabled;
    public Host(bool enabled) => _saveHintTextEnabled = enabled;
    public int Writes { get; private set; }
    public bool SaveHintTextEnabled
    {
        get => _saveHintTextEnabled;
        set { Writes++; _saveHintTextEnabled = value; }
    }
}
