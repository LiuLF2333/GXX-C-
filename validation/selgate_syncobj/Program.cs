using GameOfGeeM2.CSharp.SelGate;

var sync = new TSyncObj();
int counter = 0;
var workers = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
{
    for (int i = 0; i < 25_000; i++)
    {
        sync.Lock();
        sync.Lock(); // TRTLCriticalSection/Monitor are recursive for the owner.
        counter++;
        sync.Unlock();
        sync.Unlock();
    }
})).ToArray();
Task.WaitAll(workers);
if (counter != 200_000) throw new Exception($"Lost update: {counter}");

bool foreignUnlockRejected = false;
sync.Lock();
var nonOwner = Task.Run(() =>
{
    try { sync.Unlock(); }
    catch (InvalidOperationException) { foreignUnlockRejected = true; }
});
nonOwner.GetAwaiter().GetResult();
sync.Unlock();
if (!foreignUnlockRejected) throw new Exception("A non-owner Unlock was not rejected.");

sync.Lock();
bool lockedDisposeRejected = false;
try { sync.Dispose(); }
catch (InvalidOperationException) { lockedDisposeRejected = true; }
finally { sync.Unlock(); }
if (!lockedDisposeRejected) throw new Exception("Dispose while held was not rejected.");
sync.Dispose();
sync.Dispose();
bool useAfterDisposeRejected = false;
try { sync.Lock(); }
catch (ObjectDisposedException) { useAfterDisposeRejected = true; }
if (!useAfterDisposeRejected) throw new Exception("Lock after dispose was not rejected.");
Console.WriteLine("SyncObj concurrency and lifetime checks passed.");
