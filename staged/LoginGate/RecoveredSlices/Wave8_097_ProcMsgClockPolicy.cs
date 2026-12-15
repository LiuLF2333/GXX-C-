namespace GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;

/// <summary>
/// Models the per-session clock reads in Delphi TProcMsgThread.Run. The source
/// samples GetTickCount at each condition and again when updating the timeout
/// field; it does not reuse one tick value across the timer pass.
/// </summary>
public static class Wave8_097_ProcMsgClockPolicy
{
    public static void RunSession(
        bool hasGameServer,
        bool hasUser,
        bool kickFlag,
        int handleLogin,
        bool delayClose,
        uint delayCloseTick,
        ref uint clientTimeoutTick,
        uint timeoutMilliseconds,
        Func<uint> getTickCount,
        Action freeDelayedSocket,
        Action sendTimeoutMessage,
        Action markKick,
        Action blockUser,
        Action freeTimedOutSocket)
    {
        ArgumentNullException.ThrowIfNull(getTickCount);
        ArgumentNullException.ThrowIfNull(freeDelayedSocket);
        ArgumentNullException.ThrowIfNull(sendTimeoutMessage);
        ArgumentNullException.ThrowIfNull(markKick);
        ArgumentNullException.ThrowIfNull(blockUser);
        ArgumentNullException.ThrowIfNull(freeTimedOutSocket);

        if (!hasGameServer || !hasUser)
            return;

        if (!kickFlag)
        {
            if (handleLogin >= 3)
                return;

            if (delayClose && getTickCount() >= delayCloseTick)
            {
                markKick();
                freeDelayedSocket();
            }
            else if (unchecked(getTickCount() - clientTimeoutTick) > timeoutMilliseconds)
            {
                clientTimeoutTick = getTickCount();
                sendTimeoutMessage();
                markKick();
                blockUser();
            }
        }
        else if (unchecked(getTickCount() - clientTimeoutTick) > timeoutMilliseconds)
        {
            clientTimeoutTick = getTickCount();
            freeTimedOutSocket();
        }
    }
}
