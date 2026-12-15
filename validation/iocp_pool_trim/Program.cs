using GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var options = new IODataPoolOptions
{
    MaxBufferSizeKilobytes = 0,
    PreallocatedPerBucket = 2,
    ClientReceiveBufferSize = 0,
    ClientReceiveBufferCount = 0,
    DescriptorAccountingBytes = 8,
    TrimThresholdBytes = 16
};
using var pool = new TIODataPool(options);
Require(pool.BucketCount == 1 && pool.Count == 2, "zero KiB leaves only ordinary bucket zero");
TOverlappedEx active = pool.GetNewIOData(0);
Require(pool.AllocMemSize == 16, "checkout leaves the second descriptor idle at the trim threshold");
Require(pool.GiveBackIOData(active), "return succeeds when threshold is reached");
Require(pool.Count == 1 && pool.AllocMemSize == 8,
    "the sole bucket is selected for trimming, then the current active descriptor is returned");
Require(pool.UseCount == 0 && pool.NoUseCount == 1, "post-trim counters remain balanced");
Console.WriteLine("IODataPool single-bucket trim check passed.");
