using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var state = new DelphiThreadCpuUsageState();
var tickValues = new Queue<uint>([1000]);
var cpuValues = new Queue<long>([10_000]);
int idle = DelphiThreadCpuUsagePolicy.Sample(state, () => tickValues.Dequeue(), () => cpuValues.Dequeue());
Require(idle == 0 && state.StartTick == 1000 && state.PreviousCpuTime == 10_000,
    "First sample must only establish both baselines.");

tickValues = new Queue<uint>([1700, 1701]);
cpuValues = new Queue<long>([3_510_000, 3_600_000]);
int usage = DelphiThreadCpuUsagePolicy.Sample(state, () => tickValues.Dequeue(), () => cpuValues.Dequeue());
Require(usage == 25, "700 ms sample must preserve the Delphi CPU percentage formula and rounding.");
Require(state.StartTick == 1701 && state.PreviousCpuTime == 3_600_000,
    "A boundary sample must read tick, CPU delta, reset tick, then next CPU baseline.");
Require(tickValues.Count == 0 && cpuValues.Count == 0, "Boundary sampling call counts changed.");

state.StartTick = 2000;
state.PreviousCpuTime = 1000;
tickValues = new Queue<uint>([2699]);
cpuValues = new Queue<long>([1_000_000, 1_001_000]);
int early = DelphiThreadCpuUsagePolicy.Sample(state, () => tickValues.Dequeue(), () => cpuValues.Dequeue());
Require(early == 0 && state.StartTick == 2000 && state.PreviousCpuTime == 1_001_000,
    "A sub-700 ms sample must update CPU baseline without resetting the tick baseline.");
Require(tickValues.Count == 0 && cpuValues.Count == 0, "Early sampling call counts changed.");

state.StartTick = 3000;
state.PreviousCpuTime = 2000;
tickValues = new Queue<uint>([3700, 3702]);
int calls = 0;
int failedCpu = DelphiThreadCpuUsagePolicy.Sample(state, () => tickValues.Dequeue(), () =>
{
    if (++calls == 1)
        return 1_000_000;
    throw new InvalidOperationException("baseline read failed");
});
Require(failedCpu == 0 && state.StartTick == 3702 && state.PreviousCpuTime == 2000,
    "Caught baseline failure must preserve earlier tick write and prior CPU baseline.");
Require(tickValues.Count == 0 && calls == 2, "Exception path sampling order changed.");

Console.WriteLine("Wave8/079 Delphi CPU sampling policy checks passed.");

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
