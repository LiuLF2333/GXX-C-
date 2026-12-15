namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

public enum OversizedPacketBlockMethod
{
    Disconnect = 0,
    TemporaryBlock = 1,
    PermanentBlock = 2
}

/// <summary>Host effects called by TMirClientContext.CheckRecvPacketSize.</summary>
public interface IReceivePacketSizeHost
{
    void AddTemporaryBlockIp(string remoteAddress);
    void AddPermanentBlockIp(string remoteAddress);
    void LogOversizedPacket(int packetLength, string characterName, string remoteAddress, int messageIdent);
    void DelayClose(uint delayMilliseconds);
}

/// <summary>
/// Ports the RunGate packet-size gate, keeping the exact strict comparison and
/// the Delphi order: optional IP block, diagnostic log, delayed close, reject.
/// </summary>
public static class ReceivePacketSizePolicy
{
    public static bool Check(
        int packetLength,
        int maximumLength,
        int messageIdent,
        bool kickOversizedPackets,
        OversizedPacketBlockMethod blockMethod,
        string characterName,
        string remoteAddress,
        IReceivePacketSizeHost host)
    {
        ArgumentNullException.ThrowIfNull(characterName);
        ArgumentNullException.ThrowIfNull(remoteAddress);
        ArgumentNullException.ThrowIfNull(host);

        if (packetLength <= maximumLength || !kickOversizedPackets)
            return true;

        switch (blockMethod)
        {
            case OversizedPacketBlockMethod.TemporaryBlock:
                host.AddTemporaryBlockIp(remoteAddress);
                break;
            case OversizedPacketBlockMethod.PermanentBlock:
                host.AddPermanentBlockIp(remoteAddress);
                break;
        }

        host.LogOversizedPacket(packetLength, characterName, remoteAddress, messageIdent);
        host.DelayClose(100);
        return false;
    }
}
