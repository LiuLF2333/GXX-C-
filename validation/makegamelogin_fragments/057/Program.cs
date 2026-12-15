using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var accepted = new IntegrationHost { Result = true };
TFrmMain_btnIntegrationClick.Handle(null, accepted);
Assert(accepted.CallCount == 1, "handler should forward exactly once");

var cancelled = new IntegrationHost { Result = false };
TFrmMain_btnIntegrationClick.Handle(new object(), cancelled);
Assert(cancelled.CallCount == 1, "handler should forward even when modal result is false");

var failing = new IntegrationHost { Exception = new InvalidOperationException("modal failure") };
try
{
    TFrmMain_btnIntegrationClick.Handle(null, failing);
    throw new InvalidOperationException("handler should propagate the modal exception");
}
catch (InvalidOperationException exception) when (exception.Message == "modal failure")
{
    Assert(failing.CallCount == 1, "failing modal entry point should still be invoked once");
}

try
{
    TFrmMain_btnIntegrationClick.Handle(null, null!);
    throw new InvalidOperationException("handler should reject a missing host");
}
catch (ArgumentNullException)
{
}

Console.WriteLine("TFrmMain.btnIntegrationClick forwarding checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class IntegrationHost : IIntegrationDialogHost
{
    public bool Result { get; init; }
    public Exception? Exception { get; init; }
    public int CallCount { get; private set; }

    public bool ShowIntegrationDlg()
    {
        CallCount++;
        if (Exception is not null) throw Exception;
        return Result;
    }
}
