using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new DialogHost(false);
TFrmMain_ButtonGameConfigClick.Handle(new object(), host);
Check(host.Calls == 1, "event must forward exactly once");

host.Result = true;
TFrmMain_ButtonGameConfigClick.Handle(null, host);
Check(host.Calls == 2, "return value must not gate later invocations");
try
{
    TFrmMain_ButtonGameConfigClick.Handle(null, null!);
    throw new Exception("null host should fail before dispatch");
}
catch (ArgumentNullException) { }
Check(host.Calls == 2, "null host must not dispatch");
Console.WriteLine("MakeGameLogin fragment 069 behavior checks passed.");

static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
sealed class DialogHost(bool result) : IGameConfigDialogHost
{
    public bool Result { get; set; } = result;
    public int Calls { get; private set; }
    public bool ShowLoginConfigDlg() { Calls++; return Result; }
}
