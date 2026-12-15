using GameOfGeeM2.CSharp.M2Engine;

var runtime = new FakeRuntime();
using var manager = new TM2RunThreadMgr(runtime);

if (manager.Count != 0 || manager[-1] is not null || manager[0] is not null)
    throw new InvalidOperationException("Empty manager/index behavior failed.");

using var entered = new ManualResetEventSlim(false);
using var release = new ManualResetEventSlim(false);
int calls = 0;
TM2RunThread worker = manager.AddThread("worker-one", () =>
{
    Interlocked.Increment(ref calls);
    entered.Set();
    release.Wait();
});

if (!entered.Wait(TimeSpan.FromSeconds(5)))
    throw new InvalidOperationException("Worker did not start.");
if (manager.Count != 1 || !ReferenceEquals(manager[0], worker) || manager[1] is not null || worker.ThreadDesc != "worker-one")
    throw new InvalidOperationException("Manager add/index behavior failed.");

release.Set();
SpinWait.SpinUntil(() => worker.RunTick > 0, TimeSpan.FromSeconds(5));
if (worker.RunTick == 0 || worker.MinRunTick == uint.MaxValue || worker.MaxRunTick < worker.MinRunTick)
    throw new InvalidOperationException("Run timing statistics failed.");

manager.Clear();
if (manager.Count != 0 || !worker.IsTerminated)
    throw new InvalidOperationException("Clear must terminate, join and remove workers.");
int completedCalls = Volatile.Read(ref calls);
Thread.Sleep(30);
if (Volatile.Read(ref calls) != completedCalls)
    throw new InvalidOperationException("Worker kept invoking callback after Clear.");

M2ThreadGlobals.MultiThreadRun = true;
if (!M2ThreadGlobals.MultiThreadRun)
    throw new InvalidOperationException("Global multi-thread flag set failed.");
M2ThreadGlobals.MultiThreadRun = false;

long cpuBeforeRollover = WindowsM2ThreadRuntime.GetSourceCompatibleThreadCpuTime(
    0x00000001_FFFF0000UL, 0x00000000_00000000UL);
long cpuAfterRollover = WindowsM2ThreadRuntime.GetSourceCompatibleThreadCpuTime(
    0x00000002_00001000UL, 0x00000000_00000000UL);
if (cpuBeforeRollover != 0xFFFF0000L || cpuAfterRollover != 0x1000L)
    throw new InvalidOperationException("Thread CPU samples must match Delphi's low-word FILETIME arithmetic.");

using (var usageProbe = new TM2RunThread(createSuspended: true,
    new CpuSampleRuntime(cpuBeforeRollover, cpuBeforeRollover,
        cpuAfterRollover, cpuAfterRollover)))
{
    if (usageProbe.ThreadCPUUsage() != 0)
        throw new InvalidOperationException("Initial thread CPU sample should establish a baseline only.");
    Thread.Sleep(720);
    if (usageProbe.ThreadCPUUsage() != 0)
        throw new InvalidOperationException("A low-word FILETIME rollover should produce no positive CPU delta.");
}

Console.WriteLine("M2Threads lifecycle and timing checks passed.");

sealed class FakeRuntime : IM2ThreadRuntime
{
    private int _ticks = unchecked((int)(uint.MaxValue - 3));

    public uint CurrentNativeThreadId => 7;
    public uint GetTickCount32() => unchecked((uint)Interlocked.Add(ref _ticks, 5));
    public void BeginTimerPeriod(int milliseconds) { }
    public void Sleep(int milliseconds) => Thread.Sleep(milliseconds);
    public long GetThreadCpuTime100Nanoseconds(uint nativeThreadId) => nativeThreadId == 7 ? 1000 : 0;
}

sealed class CpuSampleRuntime(params long[] samples) : IM2ThreadRuntime
{
    private readonly Queue<long> _samples = new(samples);
    private long _last = samples.Length == 0 ? 0 : samples[^1];

    public uint CurrentNativeThreadId => 0;
    public uint GetTickCount32() => 0;
    public void BeginTimerPeriod(int milliseconds) { }
    public void Sleep(int milliseconds) => Thread.Sleep(milliseconds);
    public long GetThreadCpuTime100Nanoseconds(uint nativeThreadId)
    {
        if (_samples.TryDequeue(out long sample))
            _last = sample;
        return _last;
    }
}
