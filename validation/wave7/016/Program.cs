using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

// The two short-circuit gates must avoid handle creation and message dispatch.
var nilNodeHost = new RecordingHost();
PakNodeClickHandler.Handle(0, PakNodeClickHandler.PasswordColumn, nilNodeHost);
Check(nilNodeHost.Events.Count == 0, "nil HitNode exits before obtaining a handle");

var wrongColumnHost = new RecordingHost();
PakNodeClickHandler.Handle((nint)0x1234, 2, wrongColumnHost);
Check(wrongColumnHost.Events.Count == 0, "non-password column exits before obtaining a handle");

// Delphi uses the node pointer as WPARAM and the column as LPARAM after GetHandle.
var node = unchecked((nint)0x123456789ABCDEF0L);
var host = new RecordingHost { WindowHandle = (nint)0x7788 };
PakNodeClickHandler.Handle(node, 3, host);
Check(host.Events.SequenceEqual(["handle", "message"]), "window handle is requested before dispatch");
Check(host.MessageWindow == (nint)0x7788, "message targets the owning form's handle");
Check(host.MessageId == 0x70A, "Delphi custom message number 1802 is preserved");
Check(host.WParam == node, "HitNode pointer is preserved as WPARAM");
Check(host.LParam == (nint)3, "HitColumn is sign-extended as LPARAM");

// A GetHandle error prevents the message; a send error propagates after handle acquisition.
var getFailure = new RecordingHost { HandleException = new InvalidOperationException("handle") };
bool handleErrorPropagated = false;
try { PakNodeClickHandler.Handle((nint)5, 3, getFailure); }
catch (InvalidOperationException ex) when (ex.Message == "handle") { handleErrorPropagated = true; }
Check(handleErrorPropagated && getFailure.Events.SequenceEqual(["handle"]),
    "handle errors propagate and suppress dispatch");

var sendFailure = new RecordingHost { SendException = new InvalidOperationException("send") };
bool sendErrorPropagated = false;
try { PakNodeClickHandler.Handle((nint)6, 3, sendFailure); }
catch (InvalidOperationException ex) when (ex.Message == "send") { sendErrorPropagated = true; }
Check(sendErrorPropagated && sendFailure.Events.SequenceEqual(["handle", "message"]),
    "send errors propagate after handle acquisition");

bool nullHostRejected = false;
try { PakNodeClickHandler.Handle((nint)1, 3, null!); }
catch (ArgumentNullException ex) when (ex.ParamName == "host") { nullHostRejected = true; }
Check(nullHostRejected, "a missing host is rejected explicitly");

Console.WriteLine("Wave 7 PakNodeClick checks passed.");

sealed class RecordingHost : IPakNodeClickHost
{
    public nint WindowHandle { get; init; } = (nint)0x123;
    public Exception? HandleException { get; init; }
    public Exception? SendException { get; init; }
    public List<string> Events { get; } = [];
    public nint MessageWindow { get; private set; }
    public uint MessageId { get; private set; }
    public nint WParam { get; private set; }
    public nint LParam { get; private set; }

    public nint GetWindowHandle()
    {
        Events.Add("handle");
        if (HandleException is not null) throw HandleException;
        return WindowHandle;
    }

    public void SendWindowMessage(nint windowHandle, uint message, nint wParam, nint lParam)
    {
        Events.Add("message");
        MessageWindow = windowHandle;
        MessageId = message;
        WParam = wParam;
        LParam = lParam;
        if (SendException is not null) throw SendException;
    }
}
