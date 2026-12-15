namespace GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;

/// <summary>Operations performed by Delphi TSessionObj.UserLeave.</summary>
public interface IWave9_098_UserLeaveHost
{
    void ResetHandleLogin();
    void SendLogoutToGameServer();
    void DeleteConnectOfIp();
    void ClearPendingSendsUnderLock();
    bool HasProcessMessageThread { get; }
    void DeleteSessionFromProcessMessageThread();
    void Log(string message);
}

/// <summary>
/// Preserves the source handler's ordered cleanup and stage-numbered catch.
/// A failure stops later cleanup steps and is logged instead of rethrown.
/// </summary>
public static class Wave9_098_UserLeaveSequencePolicy
{
    public static void Execute(IWave9_098_UserLeaveHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        int stage = 0;
        try
        {
            stage = 1;
            host.ResetHandleLogin();
            host.SendLogoutToGameServer();

            stage = 2;
            host.DeleteConnectOfIp();

            stage = 3;
            host.ClearPendingSendsUnderLock();

            stage = 4;
            if (host.HasProcessMessageThread)
                host.DeleteSessionFromProcessMessageThread();
        }
        catch (Exception exception)
        {
            host.Log($"TSessionObj.UserLeave: {stage} {exception.Message}");
        }
    }
}
