using GameOfGeeM2.CSharp.LoginGate;

using var sync = new TSyncObj();
var value = 0;
Parallel.For(0, 8, _ =>
{
    for (var i = 0; i < 2000; i++)
    {
        sync.Lock();
        try { value++; }
        finally { sync.Unlock(); }
    }
});

sync.Lock();
sync.Lock(); // TRTLCriticalSection is recursive for its owning thread.
sync.Unlock();
sync.Unlock();

if (value != 16000) throw new Exception($"Critical section lost updates: {value}");

var wrongOwnerRejected = false;
sync.Lock();
var task = Task.Run(() =>
{
    try { sync.Unlock(); }
    catch (InvalidOperationException) { wrongOwnerRejected = true; }
});
task.Wait();
sync.Unlock();
if (!wrongOwnerRejected) throw new Exception("Non-owner Unlock was not rejected");

Console.WriteLine("SyncObj concurrency smoke checks passed.");
