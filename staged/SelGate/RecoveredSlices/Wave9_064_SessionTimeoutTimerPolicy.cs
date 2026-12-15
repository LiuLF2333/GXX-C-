namespace GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

/// <summary>Session state observed by SelGate's Delphi TProcMsgThread.Run timer.</summary>
public interface IWave9_064_Session
{
    bool HasLastGameServer { get; }
    bool KickFlag { get; set; }
    byte HandleLogin { get; }
    uint ClientTimeoutTick { get; set; }
    int ServerObjectId { get; }
    int Socket { get; }
    string ClientIpAddress { get; }
    void SendDefMessage(int ident, int serverObjectId, int param, int tag, int series, string message);
}

/// <summary>Host operations used by SelGate's periodic client timeout callback.</summary>
public interface IWave9_064_SessionTimeoutHost
{
    bool ServiceStarted { get; }
    int ClientTimeoutMilliseconds { get; }
    void LockSessions();
    void UnlockSessions();
    int SessionCount { get; }
    IWave9_064_Session? GetSession(int index);
    uint GetTickCount();
    void BlockUser(IWave9_064_Session session);
    void FreeSocket(int socket);
    bool CheckLogLevel(int level);
    void Log(string message);
}

/// <summary>
/// Behavior port of `SelGate/FuncForComm.pas:TProcMsgThread.Run`. It keeps the
/// snapshot lock boundary, Delphi DWORD wraparound, strict timeout threshold,
/// and fresh clock reads at each source call site.
/// </summary>
public static class Wave9_064_SessionTimeoutTimerPolicy
{
    public const int OutOfConnectionMessageId = 528;

    public static void Run(
        IWave9_064_SessionTimeoutHost host,
        List<IWave9_064_Session?> temporarySessions)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(temporarySessions);

        if (!host.ServiceStarted)
            return;

        if (temporarySessions.Count > 0)
            temporarySessions.Clear();

        host.LockSessions();
        try
        {
            int count = host.SessionCount;
            for (int index = 0; index < count; index++)
                temporarySessions.Add(host.GetSession(index));
        }
        finally
        {
            host.UnlockSessions();
        }

        foreach (IWave9_064_Session? session in temporarySessions)
        {
            if (session is null || !session.HasLastGameServer)
                continue;

            if (!session.KickFlag)
            {
                if (session.HandleLogin >= 3)
                    continue;

                if (Elapsed(host.GetTickCount(), session.ClientTimeoutTick) > unchecked((uint)host.ClientTimeoutMilliseconds))
                {
                    session.ClientTimeoutTick = host.GetTickCount();
                    session.SendDefMessage(OutOfConnectionMessageId, session.ServerObjectId, 0, 0, 0, string.Empty);
                    session.KickFlag = true;
                    host.BlockUser(session);
                    if (host.CheckLogLevel(5))
                        host.Log("Client Connect Time Out: " + session.ClientIpAddress);
                }
            }
            else if (Elapsed(host.GetTickCount(), session.ClientTimeoutTick) > unchecked((uint)host.ClientTimeoutMilliseconds))
            {
                session.ClientTimeoutTick = host.GetTickCount();
                host.FreeSocket(session.Socket);
            }
        }
    }

    private static uint Elapsed(uint now, uint then) => unchecked(now - then);
}
