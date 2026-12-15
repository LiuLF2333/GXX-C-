namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>
/// Deterministic slices of the Delphi TAcceptExWorkedThread completion handlers.
/// The production worker is asynchronous; these policies preserve the native
/// branch order and partial-buffer side effects for callers and tests.
/// </summary>
public enum AcceptWorkerWorkType
{
    Read = 1,
    Send = 2,
    Accept = 3
}

public static class AcceptWorkerPolicy
{
    public static void HandleAllError(
        AcceptWorkerWorkType workType,
        int acceptKey,
        object? user,
        Action<int> freeAccept,
        Action<object?> deleteUser)
    {
        ArgumentNullException.ThrowIfNull(freeAccept);
        ArgumentNullException.ThrowIfNull(deleteUser);
        switch (workType)
        {
            case AcceptWorkerWorkType.Accept:
                freeAccept(acceptKey);
                break;
            case AcceptWorkerWorkType.Read:
            case AcceptWorkerWorkType.Send:
                deleteUser(user);
                break;
        }
    }

    public static bool HandleRecvEvent(
        Action setBuffers,
        Func<bool> handleRead,
        Action<string> handleException)
    {
        ArgumentNullException.ThrowIfNull(setBuffers);
        ArgumentNullException.ThrowIfNull(handleRead);
        ArgumentNullException.ThrowIfNull(handleException);
        setBuffers();
        try
        {
            return handleRead();
        }
        catch (Exception exception)
        {
            handleException(exception.Message);
            return false;
        }
    }

    public static bool HandleSendEvent(
        uint ioLength,
        ref uint bufferOffset,
        ref uint bufferLength,
        Func<bool> handleSendFinished,
        Func<(bool Queued, int ErrorCode)> postSend,
        Action<string> handleException)
    {
        ArgumentNullException.ThrowIfNull(handleSendFinished);
        ArgumentNullException.ThrowIfNull(postSend);
        ArgumentNullException.ThrowIfNull(handleException);

        if (bufferLength == ioLength)
            return handleSendFinished();

        // Delphi Inc/Dec on DWORD are unchecked operations.
        bufferOffset = unchecked(bufferOffset + ioLength);
        bufferLength = unchecked(bufferLength - ioLength);
        var result = postSend();
        if (!result.Queued)
            handleException($"Error code: {result.ErrorCode}");
        return result.Queued;
    }
}

