using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

AsyncCalls.SetMaxAsyncCallThreads(1);
using var blockerStarted = new ManualResetEventSlim();
using var unblockWorker = new ManualResetEventSlim();
IAsyncCall blocker = AsyncCalls.AsyncCall(() =>
{
    blockerStarted.Set();
    unblockWorker.Wait();
    return 1;
});
Check(blockerStarted.Wait(TimeSpan.FromSeconds(5)), "single worker starts blocker");

IAsyncCall canceled = AsyncCalls.AsyncCall(() => 2);
canceled.CancelInvocation();
Check(canceled.Finished, "Delphi exposes queued cancellation as finished immediately");
Check(!canceled.Canceled, "Delphi sets Canceled only when worker consumes cancellation request");
Check(canceled.Sync() == 0, "sync returns default result without waiting for worker to dequeue cancellation");

unblockWorker.Set();
Check(blocker.Sync() == 1, "blocker completes");
Check(SpinWait.SpinUntil(() => canceled.Canceled, TimeSpan.FromSeconds(5)),
    "worker eventually marks queued cancellation canceled");

Console.WriteLine("Client-HGE AsyncCalls cancellation timing checks passed.");
