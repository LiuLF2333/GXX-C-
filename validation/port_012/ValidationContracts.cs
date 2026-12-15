namespace GameOfGeeM2.CSharp.SelGate;

public enum BlockIpMethod { Disconnect = 0, TemporaryBlock = 1, PermanentBlock = 2 }

public sealed class PacketRuleSettings
{
    public int MaxConnectOfIp { get; set; }
    public int ClientTimeoutMilliseconds { get; set; }
    public int NormalClientPacketSize { get; set; }
    public int MaxClientPacketCount { get; set; }
    public bool DefenceCcPacket { get; set; }
    public bool CheckNullSession { get; set; }
    public bool KickOverPacketSize { get; set; }
}

public sealed record SelGateAddress(string ServerAddress, int ServerPort, int GatePort);

public interface ISelGateConfig
{
    string Title { get; }
    int GateCount { get; }
    int MaxClientPacketCount { get; }
    SelGateAddress GetGate(int oneBasedIndex);
    void LoadConfig();
}
