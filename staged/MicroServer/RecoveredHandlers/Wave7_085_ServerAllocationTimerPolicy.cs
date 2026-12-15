namespace GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

public interface IServerAllocationSocket
{
    int Tag { get; }
}

public interface IServerAllocationRecord
{
    IServerAllocationSocket? Socket { get; }
    uint DisconnectTick { get; }
}

/// <summary>Required host bindings for TfrmMain.tmrCheckServerTimer.</summary>
public interface IServerAllocationTimerHost
{
    uint GetTickCount();
    void ScanClientSockets(bool startupMode);
    int ServerRecordCount { get; }
    IServerAllocationRecord? GetServerRecord(int index);
    int DisconnectedEligibleCount { get; set; }
    uint TenMinuteBaseTick { get; set; }
    bool HighDefenseOnly { get; set; }
    uint HighDefenseBaseTick { get; set; }
    void WriteLog(string message);
}

/// <summary>
/// Exact source-order projection of the UpdateGate high-defense/normal-server allocation gate.
/// Tick arithmetic deliberately wraps as Delphi LongWord.
/// </summary>
public static class ServerAllocationTimerPolicy
{
    public const uint TenMinuteInterval = 600_000;
    public const uint FiveMinuteInterval = 300_000;
    public const uint ReconnectGracePeriod = 5_000;
    public const string HighDefenseMessage = "5分钟内只分配高防组服务器";
    public const string NormalMessage = "分配普通组服务器";

    public static void OnTimer(IServerAllocationTimerHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.ScanClientSockets(false);

        uint now = host.GetTickCount();
        if (unchecked(now - host.TenMinuteBaseTick) >= TenMinuteInterval)
        {
            host.TenMinuteBaseTick = host.GetTickCount();
            host.DisconnectedEligibleCount = 0;
        }
        else if (host.DisconnectedEligibleCount >= 2 && !host.HighDefenseOnly)
        {
            host.HighDefenseOnly = true;
            host.HighDefenseBaseTick = host.GetTickCount();
            host.WriteLog(HighDefenseMessage);
        }
        else
        {
            int eligible = 0;
            int upperBound = unchecked(host.ServerRecordCount - 1);
            for (int index = 0; index <= upperBound; index = unchecked(index + 1))
            {
                IServerAllocationRecord? record = host.GetServerRecord(index);
                // Delphi dereferences the record before checking its Socket member.
                IServerAllocationSocket? socket = record!.Socket;
                if (socket is null) continue;
                if (socket.Tag != 0) continue;
                if (record.DisconnectTick == 0) continue;
                if (unchecked(host.GetTickCount() - record.DisconnectTick) < ReconnectGracePeriod) continue;
                eligible = unchecked(eligible + 1);
            }
            host.DisconnectedEligibleCount = eligible;
        }

        if (host.HighDefenseOnly &&
            unchecked(host.GetTickCount() - host.HighDefenseBaseTick) >= FiveMinuteInterval)
        {
            host.HighDefenseOnly = false;
            host.TenMinuteBaseTick = host.GetTickCount();
            host.DisconnectedEligibleCount = 0;
            host.WriteLog(NormalMessage);
        }
    }
}
