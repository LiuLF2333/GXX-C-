using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.M2Engine;

var tests = new (string Name, Action Run)[]
{
    ("source anchors and runtime clock", ValidateSourceAnchorsAndRuntimeClock),
    ("Execute tick sampling and wrap arithmetic", ValidateExecuteTickParity),
    ("repeated callback loop, sleep, and min/max statistics", ValidateRepeatedLoopAndStatistics),
    ("rejected second Start has no side effects", ValidateRejectedSecondStart),
    ("callback and runtime exception capture", ValidateExceptionCapture),
    ("WaitFor and Dispose return when called by the worker", ValidateSelfWaitAndDispose),
    ("Clear is reentrant from a worker callback", ValidateReentrantClear),
    ("Clear keeps workers listed until joining completes", ValidateClearListOrder),
    ("CPU sampling thresholds, rollover, and reset order", ValidateCpuSamplingBoundaries),
    ("manager lifecycle, pre-termination, and nil callback", ValidateManagerLifecycle)
};

foreach ((string name, Action run) in tests)
{
    run();
    Console.WriteLine($"PASS  {name}");
}

Console.WriteLine($"M2Threads lifecycle, reentrancy, and tick checks passed ({tests.Length} groups).");

static void ValidateSourceAnchorsAndRuntimeClock()
{
    string output = AppContext.BaseDirectory;
    string pascal = File.ReadAllText(Path.Combine(output, "M2Threads.pas"));
    string managed = File.ReadAllText(Path.Combine(output, "M2Threads.cs"));

    Check(pascal.Contains("StartRunTick := MyGetTickCount;", StringComparison.Ordinal),
        "Delphi samples the tick before the callback");
    Check(pascal.Contains("if MyGetTickCount >= StartRunTick then", StringComparison.Ordinal) &&
          pascal.Contains("FRunTick := High(Cardinal) - StartRunTick + MyGetTickCount;", StringComparison.Ordinal),
        "Delphi compares a fresh tick and uses its DWORD wrap expression");
    Check(pascal.Contains("timespan := timeGetTime() - FStartByThread;", StringComparison.Ordinal) &&
          pascal.Contains("FStartByThread := timeGetTime();", StringComparison.Ordinal),
        "Delphi CPU sampling uses the 32-bit multimedia tick");
    Check(pascal.Contains("Thread.Terminate;", StringComparison.Ordinal) &&
          pascal.Contains("Thread.WaitFor;", StringComparison.Ordinal) &&
          pascal.IndexOf("FThreads.Clear;", StringComparison.Ordinal) >
          pascal.IndexOf("Thread.WaitFor;", StringComparison.Ordinal),
        "Delphi Clear waits for every worker before clearing its list");
    Check(pascal.Contains("if Assigned(FRunProc) then", StringComparison.Ordinal),
        "Delphi permits an added worker without a callback");

    Check(managed.Contains("private static extern uint TimeGetTime();", StringComparison.Ordinal) &&
          managed.Contains("EntryPoint = \"timeGetTime\"", StringComparison.Ordinal) &&
          managed.Contains("OperatingSystem.IsWindows() ? TimeGetTime()", StringComparison.Ordinal),
        "the managed Windows runtime delegates its tick to winmm timeGetTime");

    if (OperatingSystem.IsWindows())
    {
        uint before = NativeMethods.TimeGetTime();
        uint observed = WindowsM2ThreadRuntime.Instance.GetTickCount32();
        uint after = NativeMethods.TimeGetTime();
        Check(unchecked((int)(observed - before)) >= 0 &&
              unchecked((int)(after - observed)) >= 0,
            "WindowsM2ThreadRuntime returns a value observed in the native timeGetTime bracket");
    }
}

static void ValidateExecuteTickParity()
{
    TickScenarioResult normal = RunTickScenario([100, 120, 125]);
    Check(normal.UnhandledException is null, "normal tick scenario must not throw");
    Check(normal.RunTick == 25 && normal.MinRunTick == 25 && normal.MaxRunTick == 25,
        "normal run tick uses the second post-callback tick sample");
    Check(normal.TickCalls == 3, "one loop iteration makes one pre- and two post-callback tick calls");
    Check(normal.SleepCalls == 1 && normal.SleepMilliseconds.SequenceEqual([1]),
        "one loop iteration sleeps for the source's 1 ms delay");

    TickScenarioResult wrapAtComparison = RunTickScenario([0xFFFF_FFF0, 5, 5]);
    Check(wrapAtComparison.UnhandledException is null, "wrap scenario must not throw");
    Check(wrapAtComparison.RunTick == 20,
        "Delphi's High(Cardinal) - Start + Tick expression yields 20 for the post-wrap sample 5");
    Check(wrapAtComparison.TickCalls == 3, "wrap path also samples the tick three times");

    TickScenarioResult wrapAfterComparison = RunTickScenario([0xFFFF_FFF0, 0xFFFF_FFFF, 1]);
    Check(wrapAfterComparison.UnhandledException is null, "second wrap scenario must not throw");
    Check(wrapAfterComparison.RunTick == 17,
        "a wrap between the comparison and subtraction uses unchecked DWORD subtraction");

    TickScenarioResult zero = RunTickScenario([0, 0, 0]);
    Check(zero.UnhandledException is null && zero.RunTick == 0 &&
          zero.MinRunTick == 0 && zero.MaxRunTick == 0,
        "zero elapsed time replaces the initial MinRunTick with zero");
}

static TickScenarioResult RunTickScenario(uint[] ticks)
{
    var runtime = new TickRuntime(ticks);
    using var worker = new TM2RunThread(createSuspended: true, runtime);
    worker.Start("tick-scenario", () => worker.Terminate());
    worker.WaitFor();
    return new TickScenarioResult(
        worker.RunTick,
        worker.MinRunTick,
        worker.MaxRunTick,
        runtime.TickCalls,
        runtime.SleepCalls,
        runtime.SleepMilliseconds,
        runtime.TimerPeriods,
        worker.UnhandledException);
}

static void ValidateRepeatedLoopAndStatistics()
{
    var runtime = new TickRuntime(
    [
        100, 101, 103,
        110, 110, 110,
        120, 130, 135
    ]);
    using var worker = new TM2RunThread(createSuspended: true, runtime);
    int callbackCalls = 0;
    worker.Start("repeat-loop", () =>
    {
        if (Interlocked.Increment(ref callbackCalls) == 3)
            worker.Terminate();
    });
    worker.WaitFor();

    Check(worker.UnhandledException is null, "repeated loop must not throw");
    Check(callbackCalls == 3 && runtime.TickCalls == 9 && runtime.SleepCalls == 3,
        "three callback iterations use three tick samples and one sleep each");
    Check(runtime.SleepMilliseconds.SequenceEqual([1, 1, 1]),
        "every loop iteration sleeps for exactly 1 ms");
    Check(worker.RunTick == 15 && worker.MinRunTick == 0 && worker.MaxRunTick == 15,
        "RunTick/MinRunTick/MaxRunTick track the final, minimum, and maximum elapsed ticks");
}

static void ValidateRejectedSecondStart()
{
    var runtime = new TickRuntime([0, 0, 0, 0, 0, 0, 0, 0]);
    using var entered = new ManualResetEventSlim(false);
    using var release = new ManualResetEventSlim(false);
    using var secondCallback = new ManualResetEventSlim(false);
    int originalCalls = 0;
    int replacementCalls = 0;
    using var worker = new TM2RunThread(createSuspended: true, runtime);
    worker.Start("original", () =>
    {
        if (Interlocked.Increment(ref originalCalls) == 1)
        {
            entered.Set();
            release.Wait();
            return;
        }

        worker.Terminate();
        secondCallback.Set();
    });

    bool rejected = false;
    string descriptionAfterRejection = string.Empty;
    bool secondCallbackRan = false;
    try
    {
        Check(entered.Wait(TimeSpan.FromSeconds(2)), "first callback did not start");
        try
        {
            worker.Start("replacement", () =>
            {
                Interlocked.Increment(ref replacementCalls);
                worker.Terminate();
                secondCallback.Set();
            });
        }
        catch (InvalidOperationException)
        {
            rejected = true;
        }

        descriptionAfterRejection = worker.ThreadDesc;
        release.Set();
        secondCallbackRan = secondCallback.Wait(TimeSpan.FromSeconds(2));
    }
    finally
    {
        release.Set();
        if (!secondCallback.IsSet)
            worker.Terminate();
        worker.WaitFor();
    }

    Check(rejected, "starting an already-started worker must throw InvalidOperationException");
    Check(descriptionAfterRejection == "original",
        "a rejected second Start must not overwrite ThreadDesc");
    Check(secondCallbackRan && worker.UnhandledException is null,
        "the second iteration must complete cleanly");
    Check(originalCalls == 2 && replacementCalls == 0,
        "a rejected second Start must not replace the active callback");
}

static void ValidateExceptionCapture()
{
    var callbackFailure = new InvalidOperationException("callback failure");
    var callbackRuntime = new TickRuntime([100]);
    using var callbackWorker = new TM2RunThread(createSuspended: true, callbackRuntime);
    int callbackCalls = 0;
    callbackWorker.Start("callback-failure", () =>
    {
        Interlocked.Increment(ref callbackCalls);
        throw callbackFailure;
    });
    callbackWorker.WaitFor();
    Check(callbackCalls == 1, "a throwing callback is invoked once");
    Check(ReferenceEquals(callbackWorker.UnhandledException, callbackFailure),
        "the callback exception is retained without escaping the worker thread");
    Check(callbackWorker.IsTerminated, "a failing worker records its terminated state");
    Check(callbackRuntime.TickCalls == 1 && callbackRuntime.SleepCalls == 0,
        "a throwing callback exits before post-callback tick sampling or sleep");

    var runtimeFailure = new InvalidOperationException("post-callback tick failure");
    var failingRuntime = new TickRuntime([100], throwAtTickCall: 2, tickFailure: runtimeFailure);
    using var runtimeWorker = new TM2RunThread(createSuspended: true, failingRuntime);
    int runtimeCallbackCalls = 0;
    runtimeWorker.Start("runtime-failure", () => Interlocked.Increment(ref runtimeCallbackCalls));
    runtimeWorker.WaitFor();
    Check(runtimeCallbackCalls == 1, "runtime failure occurs after one callback invocation");
    Check(ReferenceEquals(runtimeWorker.UnhandledException, runtimeFailure),
        "a failure from runtime tick sampling is captured by the worker boundary");
    Check(runtimeWorker.IsTerminated && failingRuntime.TickCalls == 2 && failingRuntime.SleepCalls == 0,
        "runtime failure stops the worker before statistics or sleep");
}

static void ValidateSelfWaitAndDispose()
{
    var runtime = new TickRuntime([0, 0, 0]);
    using var manager = new TM2RunThreadMgr(runtime);
    using var finished = new ManualResetEventSlim(false);

    TM2RunThread worker = manager.AddThread("self-wait", () =>
    {
        TM2RunThread self = manager[0]
            ?? throw new InvalidOperationException("worker was not published before its callback");
        self.WaitFor();
        self.Dispose();
        finished.Set();
    });

    WaitOrExit(finished, "WaitFor/Dispose deadlocked when called from the worker itself");
    worker.WaitFor();
    Check(worker.UnhandledException is null && worker.IsTerminated,
        "self WaitFor/Dispose returns and leaves the worker terminated");
    Check(manager.Count == 1 && ReferenceEquals(manager[0], worker),
        "worker-level WaitFor/Dispose does not mutate the manager list");
    manager.Clear();
    Check(manager.Count == 0, "Clear removes the self-disposed worker");
}

static void ValidateReentrantClear()
{
    var runtime = new TickRuntime([0, 0, 0]);
    using var manager = new TM2RunThreadMgr(runtime);
    using var finished = new ManualResetEventSlim(false);

    TM2RunThread worker = manager.AddThread("self-clear", () =>
    {
        manager.Clear();
        finished.Set();
    });

    WaitOrExit(finished, "manager.Clear deadlocked when called from a worker callback");
    worker.WaitFor();
    Check(worker.UnhandledException is null && worker.IsTerminated,
        "reentrant Clear returns without faulting the worker");
    Check(manager.Count == 0 && manager[0] is null,
        "reentrant Clear removes the worker from the manager");
}

static void ValidateClearListOrder()
{
    var runtime = new TickRuntime([0, 0, 0, 0, 0, 0]);
    using var manager = new TM2RunThreadMgr(runtime);
    using var enteredFirst = new ManualResetEventSlim(false);
    using var enteredSecond = new ManualResetEventSlim(false);
    using var releaseFirst = new ManualResetEventSlim(false);
    using var releaseSecond = new ManualResetEventSlim(false);
    TM2RunThread first = manager.AddThread("clear-order-first", () =>
    {
        enteredFirst.Set();
        releaseFirst.Wait();
    });
    TM2RunThread second = manager.AddThread("clear-order-second", () =>
    {
        enteredSecond.Set();
        releaseSecond.Wait();
    });

    Thread? clearThread = null;
    bool bothTerminationsObserved = false;
    bool listedWhileStopped = false;
    try
    {
        Check(enteredFirst.Wait(TimeSpan.FromSeconds(2)) &&
              enteredSecond.Wait(TimeSpan.FromSeconds(2)),
            "clear-order workers did not enter their callbacks");
        clearThread = new Thread(() => manager.Clear())
        {
            IsBackground = true,
            Name = "m2-clear-order"
        };
        clearThread.Start();
        bothTerminationsObserved = SpinWait.SpinUntil(
            () => first.IsTerminated && second.IsTerminated,
            TimeSpan.FromSeconds(2));
        if (bothTerminationsObserved)
        {
            listedWhileStopped = manager.Count == 2 &&
                ReferenceEquals(manager[0], first) &&
                ReferenceEquals(manager[1], second);
        }
    }
    finally
    {
        releaseFirst.Set();
        releaseSecond.Set();
        first.Terminate();
        second.Terminate();
        if (clearThread is not null)
            JoinOrExit(clearThread, "manager.Clear did not finish after releasing both workers");
    }

    Check(bothTerminationsObserved,
        "Clear must signal every worker before it starts waiting for any worker");
    Check(listedWhileStopped,
        "Clear must keep Count/Items populated while it is waiting for workers to finish");
    Check(first.UnhandledException is null && second.UnhandledException is null &&
          first.IsTerminated && second.IsTerminated,
        "both workers exit cleanly after Clear");
    Check(manager.Count == 0 && manager[0] is null && manager[1] is null,
        "Clear removes workers only after joining completes");
}

static void ValidateCpuSamplingBoundaries()
{
    var runtime = new ScriptedCpuRuntime(
        ticks: [1000, 1699, 1700, 1701],
        cpuSamples: [10_000_000, 11_000_000, 12_000_000, 15_500_000, 16_000_000]);
    using (var worker = new TM2RunThread(createSuspended: true, runtime))
    {
        Check(worker.ThreadCPUUsage() == 0, "first CPU call establishes both baselines");
        Check(worker.ThreadCPUUsage() == 0,
            "699 ms is below the 700 ms threshold and returns zero");
        Check(worker.ThreadCPUUsage() == 25,
            "700 ms with 3.5M CPU ticks yields the source formula result 25");
        Check(runtime.TickCalls == 4 && runtime.CpuCalls == 5,
            "threshold sampling reads one tick for early intervals and two on reset");
    }

    var rollover = new ScriptedCpuRuntime(
        ticks: [0xFFFF_FFF0, 5, 6],
        cpuSamples: [10_000_000, 11_000_000, 12_000_000]);
    using (var worker = new TM2RunThread(createSuspended: true, rollover))
    {
        Check(worker.ThreadCPUUsage() == 0, "rollover first sample establishes its baseline");
        Check(worker.ThreadCPUUsage() == 0,
            "DWORD rollover produces a non-positive widened interval and no usage");
        Check(rollover.TickCalls == 3 && rollover.CpuCalls == 3,
            "rollover reset samples a fresh tick and a fresh CPU baseline");
    }

    var decreasingCpu = new ScriptedCpuRuntime(
        ticks: [1000, 1700, 1701],
        cpuSamples: [10_000_000, 9_000_000, 8_000_000]);
    using (var worker = new TM2RunThread(createSuspended: true, decreasingCpu))
    {
        Check(worker.ThreadCPUUsage() == 0, "baseline sample");
        Check(worker.ThreadCPUUsage() == 0,
            "a non-positive CPU delta returns zero at the 700 ms boundary");
        Check(decreasingCpu.TickCalls == 3 && decreasingCpu.CpuCalls == 3,
            "the boundary still resets the tick and CPU baselines after a non-positive delta");
    }

    var roundDownTie = new ScriptedCpuRuntime(
        ticks: [1000, 1700, 1701],
        cpuSamples: [10_000_000, 10_070_000, 10_080_000]);
    using (var worker = new TM2RunThread(createSuspended: true, roundDownTie))
    {
        Check(worker.ThreadCPUUsage() == 0, "tie baseline");
        Check(worker.ThreadCPUUsage() == 0,
            "Delphi Round and managed Math.Round both round 0.5 to even zero");
    }

    var roundUpTie = new ScriptedCpuRuntime(
        ticks: [1000, 1700, 1701],
        cpuSamples: [10_000_000, 10_210_000, 10_220_000]);
    using (var worker = new TM2RunThread(createSuspended: true, roundUpTie))
    {
        Check(worker.ThreadCPUUsage() == 0, "tie baseline");
        Check(worker.ThreadCPUUsage() == 2,
            "Delphi Round and managed Math.Round both round 1.5 to even two");
    }
}

static void ValidateManagerLifecycle()
{
    var suspendedRuntime = new TickRuntime([]);
    using var manager = new TM2RunThreadMgr(suspendedRuntime);
    Check(manager.Count == 0 && manager[-1] is null && manager[0] is null,
        "empty manager exposes no workers for valid or invalid indexes");

    using var suspended = new TM2RunThread(createSuspended: true, suspendedRuntime);
    suspended.WaitFor();
    suspended.MaxThreadCPUUsage = 17;
    Check(suspended.MaxThreadCPUUsage == 17, "MaxThreadCPUUsage is read/write");
    suspended.Terminate();
    suspended.Start("pre-terminated", () => throw new InvalidOperationException("callback must not run"));
    suspended.WaitFor();
    Check(suspended.UnhandledException is null && suspended.IsTerminated &&
          suspendedRuntime.TickCalls == 0,
        "a worker terminated before Start exits without sampling or invoking its callback");
    Check(suspendedRuntime.TimerPeriods.SequenceEqual([1]),
        "construction calls TimeBeginPeriod(1) exactly once");

    suspended.Dispose();
    bool startAfterDisposeRejected = false;
    try
    {
        suspended.Start("after-dispose");
    }
    catch (ObjectDisposedException)
    {
        startAfterDisposeRejected = true;
    }
    Check(startAfterDisposeRejected, "Start after Dispose throws ObjectDisposedException");

    using var sleepEntered = new ManualResetEventSlim(false);
    using var releaseSleep = new ManualResetEventSlim(false);
    var blockingRuntime = new BlockingSleepRuntime(sleepEntered, releaseSleep);
    using var idleManager = new TM2RunThreadMgr(blockingRuntime);
    TM2RunThread idle = idleManager.AddThread("idle", null);
    bool reachedSleep = sleepEntered.Wait(TimeSpan.FromSeconds(2));
    idle.Terminate();
    releaseSleep.Set();
    idle.WaitFor();
    Check(reachedSleep && idle.UnhandledException is null,
        "Delphi's optional nil callback produces a live idle worker");
    Check(blockingRuntime.TickCalls == 3 && blockingRuntime.SleepCalls == 1 &&
          blockingRuntime.LastSleepMilliseconds == 1,
        "the nil-callback worker still performs tick sampling and the 1 ms sleep");
    Check(idleManager.Count == 1 && ReferenceEquals(idleManager[0], idle),
        "a naturally stopped worker remains in the manager until Clear");
    idleManager.Clear();
    Check(idleManager.Count == 0, "Clear removes an already stopped worker");

    idleManager.Dispose();
    bool addAfterDisposeRejected = false;
    try
    {
        idleManager.AddThread("late", null);
    }
    catch (ObjectDisposedException)
    {
        addAfterDisposeRejected = true;
    }
    Check(addAfterDisposeRejected, "AddThread after Dispose throws ObjectDisposedException");
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static void WaitOrExit(ManualResetEventSlim signal, string failureMessage)
{
    if (!signal.Wait(TimeSpan.FromSeconds(2)))
        FailAndExit(failureMessage);
}

static void JoinOrExit(Thread thread, string failureMessage)
{
    if (!thread.Join(TimeSpan.FromSeconds(2)))
        FailAndExit(failureMessage);
}

static void FailAndExit(string message)
{
    Console.Error.WriteLine("FAIL  " + message);
    Console.Error.Flush();
    Environment.Exit(1);
    throw new InvalidOperationException(message);
}

sealed record TickScenarioResult(
    uint RunTick,
    uint MinRunTick,
    uint MaxRunTick,
    int TickCalls,
    int SleepCalls,
    int[] SleepMilliseconds,
    int[] TimerPeriods,
    Exception? UnhandledException);

sealed class TickRuntime : IM2ThreadRuntime
{
    private readonly Queue<uint> _ticks;
    private readonly List<int> _sleepMilliseconds = [];
    private readonly List<int> _timerPeriods = [];
    private readonly int _throwAtTickCall;
    private readonly Exception? _tickFailure;
    private int _tickCalls;

    public TickRuntime(
        IEnumerable<uint> ticks,
        int throwAtTickCall = 0,
        Exception? tickFailure = null)
    {
        _ticks = new Queue<uint>(ticks);
        _throwAtTickCall = throwAtTickCall;
        _tickFailure = tickFailure;
    }

    public int TickCalls => Volatile.Read(ref _tickCalls);
    public int SleepCalls
    {
        get { lock (_sleepMilliseconds) return _sleepMilliseconds.Count; }
    }
    public int[] SleepMilliseconds
    {
        get { lock (_sleepMilliseconds) return [.. _sleepMilliseconds]; }
    }
    public int[] TimerPeriods
    {
        get { lock (_timerPeriods) return [.. _timerPeriods]; }
    }

    public uint CurrentNativeThreadId => 7;

    public uint GetTickCount32()
    {
        int call = Interlocked.Increment(ref _tickCalls);
        if (call == _throwAtTickCall)
            throw _tickFailure ?? new InvalidOperationException("Configured tick failure.");
        lock (_ticks)
        {
            if (_ticks.Count == 0)
                throw new InvalidOperationException("Unexpected tick sample.");
            return _ticks.Dequeue();
        }
    }

    public void Sleep(int milliseconds)
    {
        lock (_sleepMilliseconds)
            _sleepMilliseconds.Add(milliseconds);
    }

    public void BeginTimerPeriod(int milliseconds)
    {
        lock (_timerPeriods)
            _timerPeriods.Add(milliseconds);
    }

    public long GetThreadCpuTime100Nanoseconds(uint nativeThreadId) => 0;
}

sealed class BlockingSleepRuntime(
    ManualResetEventSlim sleepEntered,
    ManualResetEventSlim releaseSleep) : IM2ThreadRuntime
{
    private int _tickCalls;
    private int _sleepCalls;
    private int _lastSleepMilliseconds;

    public int TickCalls => Volatile.Read(ref _tickCalls);
    public int SleepCalls => Volatile.Read(ref _sleepCalls);
    public int LastSleepMilliseconds => Volatile.Read(ref _lastSleepMilliseconds);
    public uint CurrentNativeThreadId => 11;

    public uint GetTickCount32()
    {
        Interlocked.Increment(ref _tickCalls);
        return 0;
    }

    public void Sleep(int milliseconds)
    {
        Interlocked.Increment(ref _sleepCalls);
        Volatile.Write(ref _lastSleepMilliseconds, milliseconds);
        sleepEntered.Set();
        releaseSleep.Wait();
    }

    public void BeginTimerPeriod(int milliseconds) { }
    public long GetThreadCpuTime100Nanoseconds(uint nativeThreadId) => 0;
}

sealed class ScriptedCpuRuntime(IEnumerable<uint> ticks, IEnumerable<long> cpuSamples) : IM2ThreadRuntime
{
    private readonly Queue<uint> _ticks = new(ticks);
    private readonly Queue<long> _cpuSamples = new(cpuSamples);
    private int _tickCalls;
    private int _cpuCalls;

    public int TickCalls => _tickCalls;
    public int CpuCalls => _cpuCalls;
    public uint CurrentNativeThreadId => 42;

    public uint GetTickCount32()
    {
        _tickCalls++;
        return _ticks.Count > 0
            ? _ticks.Dequeue()
            : throw new InvalidOperationException("Unexpected CPU tick sample.");
    }

    public long GetThreadCpuTime100Nanoseconds(uint nativeThreadId)
    {
        _cpuCalls++;
        return _cpuSamples.Count > 0
            ? _cpuSamples.Dequeue()
            : throw new InvalidOperationException("Unexpected CPU time sample.");
    }

    public void Sleep(int milliseconds) { }
    public void BeginTimerPeriod(int milliseconds) { }
}

static class NativeMethods
{
    [DllImport("winmm.dll", EntryPoint = "timeGetTime")]
    internal static extern uint TimeGetTime();
}
