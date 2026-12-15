using GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

const int workers = 64;
int wouldBlockErrorCount = 4;
using var sleepGate = new Barrier(workers);
var tasks = new Task[workers];

for (int i = 0; i < workers; i++)
{
    tasks[i] = Task.Factory.StartNew(() =>
    {
        var result = IocpUtils.PostSendWithSourceRetryPolicy(
            () => IocpUtils.WsaWouldBlock,
            _ => sleepGate.SignalAndWait(),
            ref wouldBlockErrorCount);
        if (result.AttemptCount != 2 || result.DelayCount != 2)
            throw new InvalidOperationException("Each worker must exhaust both source retries.");
    }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
}

await Task.WhenAll(tasks);
if (wouldBlockErrorCount != 4 + workers)
    throw new InvalidOperationException($"Expected atomic count {4 + workers}, got {wouldBlockErrorCount}.");

Console.WriteLine("IocpUtils atomic WSAEWOULDBLOCK count vector passed.");
