namespace GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

/// <summary>
/// Captures the return and post-selection behavior of Delphi
/// TSendQueue.GetBuffer after a send-completion callback.
/// </summary>
public static class Wave9_076_SendQueueCompletionPolicy
{
    public static bool Complete(
        bool inSend,
        int remainingBufferedBytes,
        bool hasLeftBuffer,
        bool hasDynamicPacket,
        Func<bool> postNextBufferSend,
        Func<bool> moveAndPostDynamicPacket)
    {
        ArgumentNullException.ThrowIfNull(postNextBufferSend);
        ArgumentNullException.ThrowIfNull(moveAndPostDynamicPacket);

        // Delphi initializes Result=False and only enters its completion state
        // machine when InSend is set. The managed port treats an idle queue as
        // successful, which hides an unexpected/duplicate completion callback.
        if (!inSend)
            return false;

        if (remainingBufferedBytes > 0 || hasLeftBuffer)
            return postNextBufferSend();

        if (hasDynamicPacket)
            return moveAndPostDynamicPacket();

        // A valid completion that drains all fixed and dynamic data succeeds
        // without posting another operation.
        return true;
    }
}
