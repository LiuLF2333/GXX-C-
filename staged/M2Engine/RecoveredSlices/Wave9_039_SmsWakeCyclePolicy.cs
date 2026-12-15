namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Models one body of TAliyunSendSMSThread.Execute after the outer
/// `while not Terminated` guard has passed. Delphi waits, then always runs one
/// dequeue cycle even if termination is requested while WaitFor is blocked.
/// </summary>
public static class Wave9_039_SmsWakeCyclePolicy
{
    public static bool Run(
        bool terminatedBeforeGuard,
        Action waitForEvent,
        Action executeBody,
        Action<bool> setInExecuteLoop)
    {
        ArgumentNullException.ThrowIfNull(waitForEvent);
        ArgumentNullException.ThrowIfNull(executeBody);
        ArgumentNullException.ThrowIfNull(setInExecuteLoop);

        if (terminatedBeforeGuard)
            return false;

        waitForEvent();
        setInExecuteLoop(true);
        try
        {
            executeBody();
            return true;
        }
        finally
        {
            setInExecuteLoop(false);
        }
    }
}
