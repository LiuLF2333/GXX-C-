using GameOfGeeM2.CSharp.LoginGate;
using System.Reflection;

var expectedNativePriorities = new[] { -15, -2, -1, 0, 1, 2, 15 };
Type nativePriorityType = typeof(TBaseThread).GetNestedType("NativeThreadPriority", BindingFlags.NonPublic)
    ?? throw new Exception("Native priority mapping type not found");
MethodInfo fromNativePriority = nativePriorityType.GetMethod("From", BindingFlags.Static | BindingFlags.NonPublic)
    ?? throw new Exception("Native priority mapping method not found");
foreach (TBaseThreadPriority priority in Enum.GetValues<TBaseThreadPriority>())
{
    int actual = (int)(fromNativePriority.Invoke(null, [priority]) ?? throw new Exception("Missing native priority"));
    if (actual != expectedNativePriorities[(int)priority])
        throw new Exception($"{priority} mapped to {actual}, expected {expectedNativePriorities[(int)priority]}");
}

var callback = new WorkCallback();
using (var worker = new TBaseThread(callback, start: false))
{
    if (!worker.Suspended || worker.Exited) throw new Exception("initial suspended state");
    worker.Start();
    if (!ThreadPoolWait.WaitFor(worker, 3000)) throw new Exception("thread timeout");
    if (!callback.Ran || !worker.Exited) throw new Exception("interface callback not run");
}

var stopWorker = new BlockingWorker(start: false);
stopWorker.Start();
Thread.Sleep(30);
stopWorker.Stop();
if (!ThreadPoolWait.WaitFor(stopWorker, 3000) || !stopWorker.Exited)
    throw new Exception("stop did not terminate worker");
stopWorker.Dispose();

Console.WriteLine("ThreadPool smoke checks passed.");

using (var priorityWorker = new PriorityWorker())
{
    priorityWorker.Start();
    if (!priorityWorker.Entered.Wait(3000)) throw new Exception("priority worker did not enter Run");
    foreach (TBaseThreadPriority priority in Enum.GetValues<TBaseThreadPriority>())
    {
        priorityWorker.Priority = priority;
        if (priorityWorker.Priority != priority)
            throw new Exception($"Priority round-trip failed for {priority}: got {priorityWorker.Priority}");
    }
    priorityWorker.Stop();
    if (!ThreadPoolWait.WaitFor(priorityWorker, 3000)) throw new Exception("priority worker did not stop");
}

sealed class WorkCallback : IBaseThread
{
    public bool Ran { get; private set; }
    public void BaseThreadRun(ref bool terminated) { Ran = true; terminated = true; }
    public void CloseThread() { }
}

sealed class BlockingWorker : TBaseThread
{
    private readonly ManualResetEventSlim _closed = new();
    public BlockingWorker(bool start) : base(start) { }
    protected override void Run() { _closed.Wait(); }
    protected override void CloseThread() => _closed.Set();
}

sealed class PriorityWorker : TBaseThread
{
    private readonly ManualResetEventSlim _closed = new();
    public PriorityWorker() : base(start: false) { }
    public ManualResetEventSlim Entered { get; } = new();
    protected override void Run()
    {
        Entered.Set();
        _closed.Wait();
    }
    protected override void CloseThread() => _closed.Set();
}
