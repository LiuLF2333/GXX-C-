using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new LoginSkinDialogHostSpy();
object sender = new();

TFrmMain_ButtonGameLoginClick.Handle(sender, host);
if (host.CallCount != 1)
    throw new InvalidOperationException($"Expected one ShowLoginSkinDialog call, got {host.CallCount}.");

TFrmMain_ButtonGameLoginClick.Handle(null, host);
if (host.CallCount != 2)
    throw new InvalidOperationException($"Sender must be ignored and each click forwarded once; got {host.CallCount} calls.");

var throwingHost = new LoginSkinDialogHostSpy { ExceptionToThrow = new ExpectedHostException() };
try
{
    TFrmMain_ButtonGameLoginClick.Handle(sender, throwingHost);
    throw new InvalidOperationException("Expected the host exception to propagate through the one-call forwarder.");
}
catch (ExpectedHostException)
{
    if (throwingHost.CallCount != 1)
        throw new InvalidOperationException("The host should still be invoked exactly once when it throws.");
}

Console.WriteLine("ButtonGameLoginClick routing checks passed.");

sealed class LoginSkinDialogHostSpy : ILoginSkinDialogHost
{
    public int CallCount { get; private set; }
    public Exception? ExceptionToThrow { get; init; }

    public void ShowLoginSkinDialog()
    {
        CallCount++;
        if (ExceptionToThrow is not null) throw ExceptionToThrow;
    }
}

sealed class ExpectedHostException : Exception;
