using GameOfGeeM2.CSharp.M2Engine;
using System.Reflection;

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Threads.pas"));
Check(source.Contains("timespan := timeGetTime() - FStartByThread", StringComparison.Ordinal),
    "Delphi measures CPU interval from the 32-bit multimedia tick counter");
Check(source.Contains("FStartByThread := timeGetTime()", StringComparison.Ordinal),
    "Delphi resets the CPU baseline with a fresh 32-bit multimedia tick sample");
Check(source.Contains("FCPUPrevByThread := GetThreadCPUUsage", StringComparison.Ordinal),
    "Delphi samples CPU time again after deciding whether to reset the baseline");

var runtime = new SequencedRuntime(
    ticks: [uint.MaxValue - 100, 100, 100, 800, 800],
    cpuSamples: [10_000_000, 11_000_000, 12_000_000, 19_000_000, 26_000_000]);
using var worker = new TM2RunThread(createSuspended: true, runtime);
typeof(TM2RunThread).GetField("_nativeThreadId", BindingFlags.Instance | BindingFlags.NonPublic)!
    .SetValue(worker, runtime.CurrentNativeThreadId);

Check(worker.ThreadCPUUsage() == 0, "first CPU sample establishes a baseline");
Check(runtime.TickCalls == 1 && runtime.CpuCalls == 1,
    $"initial CPU baseline uses one fresh tick and CPU sample (ticks={runtime.TickCalls}, cpu={runtime.CpuCalls})");

Check(worker.ThreadCPUUsage() == 0, "32-bit tick rollover resets the CPU measurement window");
Check(runtime.TickCalls == 3 && runtime.CpuCalls == 3,
    "rollover path takes separate current and replacement baseline samples");

Check(worker.ThreadCPUUsage() == 50,
    "the next 700 ms interval measures CPU usage from the post-rollover baseline");
Check(runtime.TickCalls == 5 && runtime.CpuCalls == 5,
    "elapsed-window path samples both the delta and next baseline");

Console.WriteLine("M2Threads Delphi CPU tick-wrap parity checks passed.");

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

sealed class SequencedRuntime(IEnumerable<uint> ticks, IEnumerable<long> cpuSamples) : IM2ThreadRuntime
{
    private readonly Queue<uint> _ticks = new(ticks);
    private readonly Queue<long> _cpuSamples = new(cpuSamples);

    public int TickCalls { get; private set; }
    public int CpuCalls { get; private set; }
    public uint CurrentNativeThreadId => 42;
    public uint GetTickCount32()
    {
        TickCalls++;
        return _ticks.Count > 0 ? _ticks.Dequeue() : throw new InvalidOperationException("Unexpected tick sample.");
    }
    public long GetThreadCpuTime100Nanoseconds(uint nativeThreadId)
    {
        if (nativeThreadId != 42)
            throw new InvalidOperationException("Unexpected native thread ID.");
        CpuCalls++;
        return _cpuSamples.Count > 0 ? _cpuSamples.Dequeue() : throw new InvalidOperationException("Unexpected CPU sample.");
    }
    public void BeginTimerPeriod(int milliseconds) { }
    public void Sleep(int milliseconds) { }
}
