using GameOfGeeM2.CSharp.RunGateNewIocp2;

var vectors = new (uint Data1, uint Data2, uint Expected)[]
{
    (0, 0, 0x724DCB78),
    (1, 2, 0x72BCB9B7),
    (0x12345678, 0x9ABCDEF0, 0x74B38D26),
    (0xFFFFFFFF, 0x80000000, 0x48CE2752),
};

foreach (var (data1, data2, expected) in vectors)
{
    uint actual = RunGateRegistrationCheck.ComputeResponse(data1, data2);
    if (actual != expected)
        throw new InvalidOperationException($"({data1:X8},{data2:X8}) expected {expected:X8}, got {actual:X8}");
}

Console.WriteLine($"{vectors.Length} RunGate challenge vectors passed.");
