using GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void RequireThrows<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException(message);
}

ReuseAndBucketBoundaries();
ClientBufferRetentionLimit();
ClearAndConcurrentCounters();
Console.WriteLine("IODataPool reuse and bounds checks passed.");

static void ReuseAndBucketBoundaries()
{
    var options = new IODataPoolOptions
    {
        MaxBufferSizeKilobytes = 1,
        PreallocatedPerBucket = 1,
        ClientReceiveBufferSize = 2048,
        ClientReceiveBufferCount = 2,
        DescriptorAccountingBytes = 32,
        TrimThresholdBytes = long.MaxValue
    };
    using var pool = new TIODataPool(options);

    Require(pool.BucketCount == 9, "1 KiB produces buckets 0 through 8");
    Require(pool.Count == 9, "source Count initializes from ordinary buckets and omits initial dedicated buffers");
    Require(pool.NoUseCount == pool.Count, "ordinary preallocated buffers are idle");

    TOverlappedEx zero = pool.GetNewIOData(0);
    Require(zero.AllocSize == 0 && zero.DataBuffer.Length == 0, "zero-size request uses bucket zero");
    Require(zero.IoType == IoDataType.None && zero.DataLength == 0, "checkout initializes descriptor metadata");
    zero.IoType = IoDataType.Send;
    zero.DataLength = 0;
    Require(pool.GiveBackIOData(zero), "active buffer returns");
    Require(zero.IoType == IoDataType.None && zero.DataLength == 0, "return resets metadata");
    Require(!pool.GiveBackIOData(zero), "duplicate return is rejected without corrupting counters");
    TOverlappedEx bucketOne = pool.GetNewIOData(1);
    Require(bucketOne.AllocSize == 128, "one-byte request has 128-byte capacity");
    bucketOne.DataBuffer[0] = 0xA5;
    Require(pool.GiveBackIOData(bucketOne), "bucket-one object returns");
    TOverlappedEx bucketOneAgain = pool.GetNewIOData(128);
    Require(ReferenceEquals(bucketOne, bucketOneAgain), "rounded requests reuse the same bucket");
    Require(bucketOneAgain.DataBuffer[0] == 0xA5, "payload bytes are not cleared on reuse, matching source");
    Require(pool.GiveBackIOData(bucketOneAgain), "reused bucket-one object returns");

    TOverlappedEx boundary = pool.GetNewIOData(1024);
    Require(boundary.AllocSize == 1024, "exact maximum size is accepted");
    Require(pool.GiveBackIOData(boundary), "max bucket returns");
    RequireThrows<InvalidOperationException>(() => pool.GetNewIOData(1025), "request above max must fail");
    RequireThrows<ArgumentOutOfRangeException>(() => pool.GetNewIOData(-1), "negative request must fail");
    Require(!pool.GiveBackIOData(null), "null foreign return cannot alter pool counts");
}

static void ClientBufferRetentionLimit()
{
    var options = new IODataPoolOptions
    {
        MaxBufferSizeKilobytes = 0,
        PreallocatedPerBucket = 1,
        ClientReceiveBufferSize = 1024,
        ClientReceiveBufferCount = 1,
        DescriptorAccountingBytes = 16,
        TrimThresholdBytes = long.MaxValue
    };
    using var pool = new TIODataPool(options);
    int before = pool.Count;
    TOverlappedEx a = pool.GetNewIOData(1024);
    TOverlappedEx b = pool.GetNewIOData(1024);
    Require(a.IsClientReceiveBuffer && b.IsClientReceiveBuffer, "special size uses dedicated pool");
    Require(a.AllocSize == 1024 && b.AllocSize == 1024, "dedicated size remains exact");
    Require(pool.Count == before + 1 && pool.UseCount == 2, "on-demand dedicated allocation increments source Count");
    Require(pool.GiveBackIOData(a), "first dedicated buffer is retained");
    Require(pool.GiveBackIOData(b), "second return is accepted and freed at idle limit");
    Require(pool.Count == before && pool.UseCount == 0, "dedicated idle cap returns source Count to its baseline");
    TOverlappedEx reused = pool.GetNewIOData(1024);
    Require(ReferenceEquals(a, reused), "dedicated pool reuses retained entry");
    Require(pool.GiveBackIOData(reused), "dedicated buffer returns again");
}

static void ClearAndConcurrentCounters()
{
    var options = new IODataPoolOptions
    {
        MaxBufferSizeKilobytes = 1,
        PreallocatedPerBucket = 2,
        ClientReceiveBufferSize = 0,
        ClientReceiveBufferCount = 0,
        DescriptorAccountingBytes = 8,
        TrimThresholdBytes = long.MaxValue
    };
    using var pool = new TIODataPool(options);
    var checkedOut = new TOverlappedEx[256];
    Parallel.For(0, checkedOut.Length, i => checkedOut[i] = pool.GetNewIOData(300 + (i % 4) * 128));
    Require(pool.UseCount == checkedOut.Length, "concurrent checkout count");
    Parallel.ForEach(checkedOut, item => Require(pool.GiveBackIOData(item), "concurrent return"));
    Require(pool.UseCount == 0 && pool.NoUseCount == pool.Count, "concurrent counters settle");

    TOverlappedEx active = pool.GetNewIOData(512);
    pool.Clear();
    Require(pool.Count == 0 && pool.UseCount == 0 && pool.NoUseCount == 0, "Clear resets accounting including active buffers");
    Require(!active.IsAlive && !pool.GiveBackIOData(active), "Clear invalidates checked-out handles");
    RequireThrows<ObjectDisposedException>(() => { pool.Dispose(); pool.GetNewIOData(1); }, "disposed pool refuses rentals");
}
