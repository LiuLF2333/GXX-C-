using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var host = new Host();
int code = 10061;
var sender = new object();
var errorEvent = new object();
ServerSocketClientErrorHandler.Handle(sender, errorEvent, ref code, host);
Check(code == 0, "ErrorCode is zeroed");
Check(host.Calls == 1, "socket is closed once");

var nullArgsHost = new Host();
int secondCode = -7;
ServerSocketClientErrorHandler.Handle(null, null, ref secondCode, nullArgsHost);
Check(secondCode == 0 && nullArgsHost.Calls == 1, "ignored Sender/ErrorEvent values do not gate the handler");

var throwingHost = new Host { Failure = new IOException("close failed") };
int thirdCode = 123;
bool propagated = false;
try { ServerSocketClientErrorHandler.Handle(null, null, ref thirdCode, throwingHost); }
catch (IOException ex) when (ReferenceEquals(ex, throwingHost.Failure)) { propagated = true; }
Check(propagated, "Close exception propagates unchanged");
Check(thirdCode == 0, "ErrorCode remains cleared when Close throws");
Check(throwingHost.Calls == 1, "Close is attempted once even when it fails");

bool nullHostRejected = false;
int fourthCode = 4;
try { ServerSocketClientErrorHandler.Handle(null, null, ref fourthCode, null!); }
catch (ArgumentNullException) { nullHostRejected = true; }
Check(nullHostRejected && fourthCode == 4, "missing socket host is rejected before mutation");

Console.WriteLine("Wave7 ServerSocket1ClientError checks passed.");

sealed class Host : IServerSocketClientErrorHost
{
    public int Calls { get; private set; }
    public IOException? Failure { get; init; }
    public void CloseSocket()
    {
        Calls++;
        if (Failure is not null) throw Failure;
    }
}
