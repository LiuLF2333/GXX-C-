using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var mapA = new EnvironmentTag("same-name");
var mapASameValue = mapA;
var mapB = new EnvironmentTag("same-name");

var registry = new FakeRegistry([
    null,
    new Merchant(true, mapA, 10, 20),
    new Merchant(false, mapB, 10, 20),
    new Merchant(false, mapA, 11, 20),
    new Merchant(false, mapASameValue, 10, 20),
    new Merchant(false, mapA, 10, 20)
]);

Check(UserEnginePopulationPolicy.MerchantExists(registry, mapA, 10, 20), "find active merchant after filtering null, ghost, other environment, and other coordinates");
Check(registry.LockReasons.SequenceEqual([4]) && registry.UnlockCount == 1, "LockR(4) wraps the query and releases after early match");
Check(registry.ReadIndexes.SequenceEqual([0, 1, 2, 3, 4]), "short-circuits at the first matching merchant");

var noMatch = new FakeRegistry([
    new Merchant(true, mapA, 3, 4),
    new Merchant(false, mapB, 3, 4),
    new Merchant(false, mapA, 3, 5)
]);
Check(!UserEnginePopulationPolicy.MerchantExists(noMatch, mapA, 3, 4), "ghosts, different environment instances, and coordinate mismatch do not count");
Check(noMatch.ReadIndexes.SequenceEqual([0, 1, 2]) && noMatch.UnlockCount == 1, "full scan stays locked through final row then unlocks");

var empty = new FakeRegistry([]);
Check(!UserEnginePopulationPolicy.MerchantExists(empty, mapA, 0, 0), "empty merchant table reports false");
Check(empty.CountReadCount == 1 && empty.UnlockCount == 1, "count is read only under lease and empty scan unlocks");

var nilEnvironment = new FakeRegistry([new Merchant(false, null, 7, 8)]);
Check(UserEnginePopulationPolicy.MerchantExists(nilEnvironment, null, 7, 8), "nil environment identity is compared like a Delphi object pointer");

var throwing = new FakeRegistry([new Merchant(false, mapA, 1, 2)]) { ThrowAtIndex = 0 };
bool propagated = false;
try
{
    UserEnginePopulationPolicy.MerchantExists(throwing, mapA, 1, 2);
}
catch (IOException)
{
    propagated = true;
}
Check(propagated && throwing.UnlockCount == 1, "table exception propagates after finally-style unlock");

Console.WriteLine("UserEngine population/query policy checks passed.");

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException($"Failed: {description}");
}

sealed record Merchant(bool IsGhost, object? EnvironmentIdentity, int CurrentX, int CurrentY) : IUserEngineMerchant;
sealed record EnvironmentTag(string Name);

sealed class FakeRegistry(IReadOnlyList<IUserEngineMerchant?> entries) : IUserEngineMerchantRegistry
{
    private bool _locked;
    public List<int> LockReasons { get; } = [];
    public List<int> ReadIndexes { get; } = [];
    public int UnlockCount { get; private set; }
    public int CountReadCount { get; private set; }
    public int? ThrowAtIndex { get; set; }
    public IDisposable AcquireReadLock(int reason)
    {
        if (_locked) throw new InvalidOperationException("Already locked.");
        _locked = true;
        LockReasons.Add(reason);
        return new Lease(this);
    }
    public int Count
    {
        get
        {
            if (!_locked) throw new InvalidOperationException("Count read outside lock.");
            CountReadCount++;
            return entries.Count;
        }
    }
    public IUserEngineMerchant? GetAt(int index)
    {
        if (!_locked) throw new InvalidOperationException("Item read outside lock.");
        ReadIndexes.Add(index);
        if (ThrowAtIndex == index) throw new IOException("table read failure");
        return entries[index];
    }
    private void Unlock()
    {
        if (!_locked) throw new InvalidOperationException("Not locked.");
        _locked = false;
        UnlockCount++;
    }
    private sealed class Lease(FakeRegistry owner) : IDisposable
    {
        private bool _disposed;
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            owner.Unlock();
        }
    }
}
