namespace GameOfGeeM2.CSharp.M2Engine.RecoveredHandlers;

/// <summary>Preserves InterMsgClient.Run's separate tick reads for the threshold and stored reconnect time.</summary>
public static class Wave8_046_InterMsgReconnectTickPolicy
{
    public static bool TryActivateReconnect(Func<uint> getTickCount, ref uint lastConnectTick, Action activate)
    {
        ArgumentNullException.ThrowIfNull(getTickCount);
        ArgumentNullException.ThrowIfNull(activate);

        if (unchecked(getTickCount() - lastConnectTick) <= 20_000)
            return false;

        lastConnectTick = getTickCount();
        activate();
        return true;
    }
}
