using System.Collections.Concurrent;
using GameOfGeeM2.CSharp.SelGate;

using (var pool = new TFixedMemoryPool(13, 2))
{
    Check(pool.MemoryBlockCount == 2, "initial logical capacity");
    Check(pool.PhysicalBlockCount == 18, "source 16-block spare allocation");
    Check(pool.MemoryBlockSize == 13 + (IntPtr.Size == 4 ? 8 : 16), "legacy header-inclusive block size");

    var first = pool.GetMemory(out uint firstId) ?? throw new Exception("first allocation");
    var second = pool.GetMemory(out uint secondId) ?? throw new Exception("second allocation");
    Check(firstId == 1 && secondId == 2, "one-based stable ID sequence");
    first[0] = 0x41;
    second[0] = 0x42;
    Check(pool.FreeBlock == 0 && pool.InUseBlock == 2, "full logical capacity");

    byte[] third = pool.GetMemory(out uint thirdId) ?? throw new Exception("growth allocation");
    Check(thirdId == 3 && pool.MemoryBlockCount == 4 && pool.PhysicalBlockCount == 20,
        "growth allocates one initial-count segment");
    Check(ReferenceEquals(pool.GetMemoryFromID(firstId), first), "ID lookup keeps stable buffer reference");
    Check(pool.IsUserMemory(first)?.MemBuffer == first, "known buffer is recognized");
    Check(pool.IsUserMemory(new byte[13]) is null, "foreign buffer is rejected");
    Check(!pool.FreeMemory(new byte[13]), "foreign buffer cannot be freed");
    Check(pool.FreeMemory(first), "live block frees");
    Check(!pool.FreeMemory(first), "double free is rejected");
    Check(pool.FreeMemory(secondId), "ID-based convenience free");

    int callbackCount = 0;
    pool.OnDestroyEvent = (_, _) => callbackCount++;
    pool.ClearMemPool();
    Check(callbackCount == 1, "clear callback runs for outstanding block only");
    Check(pool.InUseBlock == 0 && pool.FreeBlock == pool.MemoryBlockCount && pool.MaxInUseBlock == 0,
        "clear resets counters and availability");
    Check(pool.IsEnd, "clear resets iterator");
}

var concurrentPool = new TFixedMemoryPool(32, 32);
var blocks = new ConcurrentBag<byte[]>();
Parallel.For(0, 240, _ =>
{
    byte[] block = concurrentPool.GetMemory(out uint ignoredId) ?? throw new Exception("concurrent allocation failed");
    block[0] = 0x7B;
    blocks.Add(block);
});
Check(concurrentPool.InUseBlock == 240 && concurrentPool.MaxInUseBlock == 240,
    "concurrent counters remain consistent");
Check(blocks.Distinct(ReferenceEqualityComparer.Instance).Count() == 240,
    "simultaneously checked-out blocks are unique");
Parallel.ForEach(blocks, block => Check(concurrentPool.FreeMemory(block), "concurrent free"));
Check(concurrentPool.InUseBlock == 0 && concurrentPool.FreeBlock == concurrentPool.MemoryBlockCount,
    "concurrent frees restore all logical availability");

int disposeCallbacks = 0;
var disposePool = new TFixedMemoryPool(4, 1) { OnDestroyEvent = (_, _) => disposeCallbacks++ };
_ = disposePool.GetMemory(out _);
_ = disposePool.GetMemory(out _); // crosses logical capacity and grows
disposePool.Dispose();
Check(disposeCallbacks == 2, "dispose releases all remaining checked-out blocks");
Check(disposePool.GetMemoryFromID(1) is null, "disposed storage is released from the managed pool");

Throws<EFixedMemoryPool>(() => new TFixedMemoryPool(-1), "negative block size rejected");
Throws<EFixedMemoryPool>(() => new TFixedMemoryPool(8, 0), "zero block count rejected");

Console.WriteLine("FixedMemoryPool boundary/concurrency smoke tests passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

static void Throws<TException>(Action action, string message) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new Exception(message);
}
