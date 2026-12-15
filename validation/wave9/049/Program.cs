using GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var entries = new List<Wave9_049_NewIdCounter>();
var samples = new Queue<uint>([100u]);
Check(!Wave9_049_NewIdTickSamplingPolicy.Check(entries, 7, enabled: false, threshold: 0,
    () => throw new Exception("disabled path sampled the clock")), "disabled setting exits before sampling");
Check(Wave9_049_NewIdTickSamplingPolicy.Check(entries, 7, true, 2, () => samples.Dequeue()) == false,
    "first attempt initializes a counter");
Check(entries.Single().Count == 1 && entries.Single().Tick == 100 && samples.Count == 0,
    "new entry uses one clock sample");

samples = new Queue<uint>([4_099u]);
Check(!Wave9_049_NewIdTickSamplingPolicy.Check(entries, 7, true, 2, () => samples.Dequeue()),
    "in-window attempt remains below threshold");
Check(entries.Single().Count == 2 && samples.Count == 0, "in-window attempt samples once and increments");

samples = new Queue<uint>([4_100u, 4_105u]);
Check(!Wave9_049_NewIdTickSamplingPolicy.Check(entries, 7, true, 2, () => samples.Dequeue()),
    "expired window decays rather than counting this attempt");
Check(entries.Single().Count == 1 && entries.Single().Tick == 4_105 && samples.Count == 0,
    "expired branch uses a second, fresh baseline sample");

samples = new Queue<uint>([4_106u]);
Check(Wave9_049_NewIdTickSamplingPolicy.Check(entries, 7, true, 1, () => samples.Dequeue()),
    "in-window threshold crossing is reported");
Check(entries.Single().Count == 2, "threshold branch increments once");

var removeEntries = new List<Wave9_049_NewIdCounter> { new(9, 1, 1) };
var disposed = new List<Wave9_049_NewIdCounter>();
samples = new Queue<uint>([4_001u, 4_010u]);
Check(!Wave9_049_NewIdTickSamplingPolicy.Check(removeEntries, 9, true, 3,
    () => samples.Dequeue(), disposed.Add), "expired last attempt is not counted");
Check(removeEntries.Count == 0 && disposed.Count == 1 && samples.Count == 0,
    "expired zero counter is disposed and removed after the fresh sample");

Console.WriteLine("Wave9/049 Delphi new-ID tick sampling checks passed.");
