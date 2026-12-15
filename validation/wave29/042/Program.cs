using GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

using var pool = new TIODataPool(new IODataPoolOptions
{
    MaxBufferSizeKilobytes = 1,
    PreallocatedPerBucket = 2,
    ClientReceiveBufferSize = 0,
    ClientReceiveBufferCount = 0,
    DescriptorAccountingBytes = 8,
    TrimThresholdBytes = long.MaxValue
});

TOverlappedEx first = pool.GetNewIOData(1);
TOverlappedEx second = pool.GetNewIOData(1);
first.DataBuffer[0] = 0x11;
second.DataBuffer[0] = 0x22;
Require(pool.GiveBackIOData(first), "first ordinary buffer return");
Require(pool.GiveBackIOData(second), "second ordinary buffer return");
Require(ReferenceEquals(first, pool.GetNewIOData(1)), "ordinary pool reuses the earliest idle descriptor first");
Require(ReferenceEquals(second, pool.GetNewIOData(1)), "ordinary pool preserves idle insertion order");

Console.WriteLine("IODataPool ordinary reuse order matches Delphi list traversal.");
