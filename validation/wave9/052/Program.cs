using GameOfGeeM2.CSharp.LogDataServer.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

Check(Wave9_052_ThreadPoolLifecyclePolicy.IsSleeping(false, false), "idle resumed worker is sleeping");
Check(!Wave9_052_ThreadPoolLifecyclePolicy.IsSleeping(true, false), "executing worker is not sleeping");
Check(!Wave9_052_ThreadPoolLifecyclePolicy.IsSleeping(false, true), "suspended worker is not sleeping");

var trace = new List<string>();
var terminationChecks = 0;
var loopStates = new List<bool>();
Wave9_052_ThreadPoolLifecyclePolicy.Execute(
    () => trace.Add("initialize"),
    () => { trace.Add("terminated?"); return ++terminationChecks > 1; },
    () => trace.Add("wait"),
    () => trace.Add("loop"),
    () => trace.Add("finalize"),
    value => { loopStates.Add(value); trace.Add($"loop-state:{value}"); });
Check(trace.SequenceEqual(new[] { "initialize", "terminated?", "wait", "loop-state:True", "loop", "loop-state:False", "terminated?", "finalize" }),
    "worker wait, loop-state, and finalization order");
Check(loopStates.SequenceEqual(new[] { true, false }), "in-execute flag is reset after callback");

trace.Clear();
try
{
    Wave9_052_ThreadPoolLifecyclePolicy.Execute(
        () => throw new InvalidOperationException("init"),
        () => false, () => { }, () => { }, () => trace.Add("finalize"), _ => { });
    throw new Exception("expected initialization exception");
}
catch (InvalidOperationException ex) when (ex.Message == "init") { }
Check(trace.Count == 0, "initialize exception occurs before the finalize try/finally");

trace.Clear();
Wave9_052_ThreadPoolLifecyclePolicy.Terminate(
    () => trace.Add("cancel"), () => trace.Add("terminate"), () => trace.Add("signal"));
Check(trace.SequenceEqual(new[] { "cancel", "terminate", "signal" }), "terminate side-effect order");

var active = new NamedTask("active");
var queued = new[] { new NamedTask("queued") };
trace.Clear();
var found = Wave9_052_ThreadPoolLifecyclePolicy.FindTask(
    new NamedTask?[] { active }, queued, new NamedTask("target"),
    (candidate, _) => { trace.Add("compare:" + candidate.Name); return true; },
    () => trace.Add("lock"), () => trace.Add("unlock"));
Check(ReferenceEquals(found, active) && trace.SequenceEqual(new[] { "compare:active" }),
    "active worker context lookup precedes lock and queue lookup");

trace.Clear();
found = Wave9_052_ThreadPoolLifecyclePolicy.FindTask(
    new NamedTask?[] { null }, queued, new NamedTask("target"),
    (candidate, _) => { trace.Add("compare:" + candidate.Name); return true; },
    () => trace.Add("lock"), () => trace.Add("unlock"));
Check(ReferenceEquals(found, queued[0]) && trace.SequenceEqual(new[] { "lock", "compare:queued", "unlock" }),
    "queued lookup is protected by lock and unlock");

trace.Clear();
var pending = new List<string>();
var workerSignals = 0;
Wave9_052_ThreadPoolLifecyclePolicy.AddTask(
    "task", () => trace.Add("lock"), value => { pending.Add(value); trace.Add("append"); },
    () => trace.Add("unlock"), new (bool, Action)[]
    {
        (false, () => workerSignals += 10),
        (true, () => { workerSignals++; trace.Add("wake"); }),
        (true, () => workerSignals += 100)
    });
Check(pending.SequenceEqual(new[] { "task" }) && workerSignals == 1,
    "only first idle worker receives the wake signal");
Check(trace.SequenceEqual(new[] { "lock", "append", "unlock", "wake" }),
    "task is appended and lock released before worker wake");

Console.WriteLine("Wave9/052 ThreadPool lifecycle checks passed.");

sealed record NamedTask(string Name);
