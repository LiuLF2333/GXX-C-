using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

using var first = new AutoResetEvent(false);
using var second = new AutoResetEvent(false);
first.Set();

uint result = AsyncCalls.AsyncMultiSyncEx(
    Array.Empty<IAsyncCall>(),
    new WaitHandle[] { first, second },
    waitAll: true,
    milliseconds: 40);

Check(result == AsyncCalls.WaitTimeout, "wait-all times out while the second handle is unsignaled");
Check(first.WaitOne(0), "wait-all preserves an early auto-reset signal until every handle is signaled");

first.Set();
second.Set();
result = AsyncCalls.AsyncMultiSyncEx(
    Array.Empty<IAsyncCall>(),
    new WaitHandle[] { first, second },
    waitAll: true,
    milliseconds: 100);
Check(result == AsyncCalls.WaitObject0, "wait-all succeeds when every handle is signaled");
Check(!first.WaitOne(0) && !second.WaitOne(0), "successful wait-all consumes both auto-reset signals");

Console.WriteLine("Client-HGE AsyncCalls wait-all checks passed.");
