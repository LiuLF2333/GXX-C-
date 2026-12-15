using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new RecordingHost();
var sender = new object();
TFrmMain_btn1Click.Handle(sender, host);
Require(host.CallCount == 1, "button event routes exactly once to ShowClientSettingDlg");

// The modal wrapper's Boolean result is deliberately discarded by Main's
// procedure, represented by the host's void contract.
TFrmMain_btn1Click.Handle(null, host);
Require(host.CallCount == 2, "each click invokes the dialog and returns normally");

host.ThrowOnShow = true;
try
{
    TFrmMain_btn1Click.Handle(null, host);
    throw new InvalidOperationException("dialog exceptions should propagate through the forwarding handler");
}
catch (TestDialogException)
{
    Require(host.CallCount == 3, "failed dialog invocation is still performed exactly once");
}

try
{
    TFrmMain_btn1Click.Handle(null, null!);
    throw new InvalidOperationException("null host must be rejected");
}
catch (ArgumentNullException) { }

Console.WriteLine("MakeGameLogin fragment 049 routing checks passed.");

sealed class RecordingHost : IClientSettingDialogHost
{
    public int CallCount { get; private set; }
    public bool ThrowOnShow { get; set; }

    public void ShowClientSettingDlg()
    {
        CallCount++;
        if (ThrowOnShow) throw new TestDialogException();
    }
}

sealed class TestDialogException : Exception;
