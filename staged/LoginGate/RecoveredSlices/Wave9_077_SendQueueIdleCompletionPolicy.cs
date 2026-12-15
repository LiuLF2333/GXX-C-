namespace GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;

/// <summary>
/// Captures the Delphi GetBuffer initial/result rule for calls made when there
/// is no outstanding send: Delphi initializes Result to false and leaves it
/// false when InSend is false.
/// </summary>
public static class Wave9_077_SendQueueIdleCompletionPolicy
{
    public static bool CompleteWithoutActiveSend() => false;
}
