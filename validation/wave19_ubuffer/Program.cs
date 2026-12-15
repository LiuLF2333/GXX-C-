using GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

using (var pool = new TDxMemoryPool(64, 0, TDxMemBlockType.MB_Small, maxFreeBlocks: 1))
{
    byte[] pointerOwnedMemory = pool.GetMemory(zero: false);
    pool.FreeMemory(pointerOwnedMemory);
    Check(pool.FreeCount == 0,
        "FreeMemory uses the strict less-than predicate at the exact max-free boundary");

    var blockOwned = pool.GetMemoryBlock();
    pool.FreeMemoryBlock(blockOwned);
    Check(pool.FreeCount == 1,
        "FreeMemoryBlock uses the inclusive predicate and caches exactly max-free blocks");
}

using (var pool = new TDxMemoryPool(64, 0, TDxMemBlockType.MB_Small, maxFreeBlocks: 2))
{
    byte[] first = pool.GetMemory(zero: false);
    pool.FreeMemory(first);
    Check(pool.FreeCount == 1, "FreeMemory caches while the post-return count remains below max");

    TMemoryBlock second = pool.GetMemoryBlock();
    TMemoryBlock third = pool.GetMemoryBlock();
    pool.FreeMemoryBlock(second);
    pool.FreeMemoryBlock(third);
    Check(pool.FreeCount == 2, "FreeMemoryBlock can reach the exact max-free count");
}

Console.WriteLine("uBuffer free-block boundary checks passed.");
