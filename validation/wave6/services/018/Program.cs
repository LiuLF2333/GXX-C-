using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

var host = new RecordingHost();
Check(ReceivePacketSizePolicy.Check(100, 100, 3, true, OversizedPacketBlockMethod.PermanentBlock,
    "hero", "192.0.2.10", host), "equal-to-limit packet is accepted");
Check(host.Events.Count == 0, "equal size produces no effects");

Check(ReceivePacketSizePolicy.Check(101, 100, 3, false, OversizedPacketBlockMethod.TemporaryBlock,
    "hero", "192.0.2.10", host), "oversized packets are accepted when kick setting is off");
Check(host.Events.Count == 0, "disabled kick setting produces no effects");

Check(!ReceivePacketSizePolicy.Check(101, 100, 0x3456, true, OversizedPacketBlockMethod.Disconnect,
    "hero", "192.0.2.10", host), "oversized packet is rejected");
Check(host.Events.SequenceEqual(new[] { "log:101:hero:192.0.2.10:13398", "close:100" }),
    "disconnect method skips IP list mutation and logs before delayed close");

host.Events.Clear();
Check(!ReceivePacketSizePolicy.Check(200, 100, -7, true, OversizedPacketBlockMethod.TemporaryBlock,
    "角色", "203.0.113.4", host), "temporary-block method rejects oversize");
Check(host.Events.SequenceEqual(new[] { "temp:203.0.113.4", "log:200:角色:203.0.113.4:-7", "close:100" }),
    "temporary block precedes diagnostic and close");

host.Events.Clear();
Check(!ReceivePacketSizePolicy.Check(1, 0, 8, true, OversizedPacketBlockMethod.PermanentBlock,
    "name", "198.51.100.2", host), "permanent-block method rejects oversize");
Check(host.Events.SequenceEqual(new[] { "permanent:198.51.100.2", "log:1:name:198.51.100.2:8", "close:100" }),
    "permanent block precedes diagnostic and close");

host.Events.Clear();
Check(ReceivePacketSizePolicy.Check(-1, -1, 9, true, (OversizedPacketBlockMethod)99,
    "name", "address", host), "comparison is strictly greater and unknown block enum adds no IP action");
Check(host.Events.Count == 0, "equal negative packet length produces no effects");

var expected = new InvalidOperationException("block failure");
host.OnTemporaryBlock = () => throw expected;
try
{
    ReceivePacketSizePolicy.Check(2, 1, 4, true, OversizedPacketBlockMethod.TemporaryBlock,
        "name", "address", host);
    throw new InvalidOperationException("expected temporary block failure");
}
catch (InvalidOperationException error) when (ReferenceEquals(error, expected))
{
    Check(!host.Events.Any(e => e.StartsWith("log:", StringComparison.Ordinal)),
        "block exception propagates before logging and delayed close");
}

Console.WriteLine("ReceivePacketSizePolicy checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingHost : IReceivePacketSizeHost
{
    public List<string> Events { get; } = [];
    public Action? OnTemporaryBlock { get; set; }

    public void AddTemporaryBlockIp(string remoteAddress)
    {
        Events.Add($"temp:{remoteAddress}");
        OnTemporaryBlock?.Invoke();
    }

    public void AddPermanentBlockIp(string remoteAddress) => Events.Add($"permanent:{remoteAddress}");
    public void LogOversizedPacket(int packetLength, string characterName, string remoteAddress, int messageIdent) =>
        Events.Add($"log:{packetLength}:{characterName}:{remoteAddress}:{messageIdent}");
    public void DelayClose(uint delayMilliseconds) => Events.Add($"close:{delayMilliseconds}");
}
