using GameOfGeeM2.CSharp.SelGate;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

using (var pool = new TMemPool(memoryBlockCount: 2, memoryBlockSize: 4))
{
    Check(pool.MemoryBlockCount == 2 && pool.RealBlockCount == 34, "logical and physical counts");
    Check(pool.MemoryBlockSize == 4 && pool.FreeBlock == 2 && pool.InUseBlock == 0, "initial counters");

    var first = pool.GetMemory(out uint id1)!;
    var second = pool.GetMemory(out uint id2)!;
    Check(id1 == 1 && id2 == 2 && first.Length == 4 && second.Length == 4, "initial allocations");
    first[0] = 0x5a;
    Check(pool.GetMemory(out uint fullId) is null && fullId == 0, "logical capacity limit");
    Check(pool.InUseBlock == 2 && pool.FreeBlock == 0, "full counters");

    pool.FirstMemory();
    Check(ReferenceEquals(pool.MemoryIDItem(), pool.MemoryIDHeader), "live iterator head");
    Check(ReferenceEquals(pool.MemoryItem(), first) && !pool.IsEnd(), "iterator data");
    pool.NextMemory();
    Check(pool.MemoryIDItem()?.Id == id2 && !pool.IsEnd(), "iterator next");
    pool.NextMemory();
    Check(pool.IsEnd(), "iterator end");

    Check(pool.FreeMemory(id1), "free live node");
    Check(!pool.FreeMemory(id1) && !pool.FreeMemory(0) && !pool.FreeMemory(999), "invalid and duplicate frees");
    var third = pool.GetMemory(out uint id3)!;
    Check(id3 == 3 && !ReferenceEquals(third, first), "spare descriptors delay reuse");
    Check(pool.InUseBlock == 2 && pool.FreeBlock == 0, "reuse counters");

    var destroyed = new List<uint>();
    pool.OnDestroyEvent = (id, _) => destroyed.Add(id);
    pool.ClearMemPool();
    Check(destroyed.SequenceEqual(new uint[] { id2, id3 }), "clear notifies live blocks in list order");
    Check(pool.InUseBlock == 0 && pool.FreeBlock == 2 && pool.IsEnd(), "clear resets state");
    Check(pool.MemoryIDHeader?.Id == 1 && pool.MemoryIDHeader?.MemoryIDNext?.Id == 2, "clear restores free-list order");
    var afterClear = pool.GetMemory(out uint idAfterClear)!;
    Check(idAfterClear == 1 && afterClear[0] == 0x5a, "clear retains bytes and resets allocation order");

    pool.LockMemPool();
    pool.LockMemPool();
    pool.UnLockMemPool();
    pool.UnLockMemPool();
    Check(pool.FreeMemory(idAfterClear), "free after clear");
}

var disposeCalls = new List<uint>();
var disposable = new TMemPool(1, 0) { OnDestroyEvent = (id, _) => disposeCalls.Add(id) };
Check(disposable.GetMemory(out uint disposeId) is not null, "zero-size block allocation");
disposable.Dispose();
disposable.Dispose();
Check(disposeCalls.SequenceEqual(new[] { disposeId }), "dispose callback once");

Console.WriteLine("MemPool port checks passed.");
