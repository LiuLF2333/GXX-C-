using GameOfGeeM2.CSharp.TcpListServer.RecoveredSlices;

static void Check(bool value, string detail) { if (!value) throw new InvalidOperationException(detail); }
static void Sequence(string[] expected, IReadOnlyList<string> actual, string detail)
{ Check(expected.SequenceEqual(actual), $"{detail}: [{string.Join(",", actual)}]"); }

var stop = new FakeHost { Running = true };
RunStopButtonPolicy.Click(stop);
Sequence(["read-running", "stop"], stop.Events, "running server takes stop branch only");
Check(stop.Running, "host owns stop-state mutation");

var startFailed = new FakeHost { Running = false, RunningAfterStart = false };
RunStopButtonPolicy.Click(startFailed);
Sequence(["read-running", "start", "read-running"], startFailed.Events, "failed start is checked once and does not trigger auto-read");

var startSucceeded = new FakeHost { Running = false, RunningAfterStart = true };
RunStopButtonPolicy.Click(startSucceeded);
Sequence(["read-running", "start", "read-running", "timer:null"], startSucceeded.Events,
    "successful start rereads running and invokes timer directly with nil sender");

var mutation = new FakeHost { Running = false, RunningAfterStart = true, OnStart = h => h.Running = false };
RunStopButtonPolicy.Click(mutation);
Sequence(["read-running", "start", "read-running"], mutation.Events,
    "running status is not cached across StartServer callback");

var startFailure = new FakeHost { Running = false, StartFailure = new IOException("open") };
try { RunStopButtonPolicy.Click(startFailure); throw new InvalidOperationException("start error was swallowed"); }
catch (IOException ex) when (ex.Message == "open") { }
Sequence(["read-running", "start"], startFailure.Events, "start exception short-circuits later read/timer");

var timerFailure = new FakeHost { Running = false, RunningAfterStart = true, TimerFailure = new ApplicationException("timer") };
try { RunStopButtonPolicy.Click(timerFailure); throw new InvalidOperationException("timer error was swallowed"); }
catch (ApplicationException ex) when (ex.Message == "timer") { }
Sequence(["read-running", "start", "read-running", "timer:null"], timerFailure.Events,
    "timer exception propagates after direct start path");

Console.WriteLine("RunStopButtonPolicy checks passed.");

sealed class FakeHost : ITcpListRunStopHost
{
    private bool _running;
    public bool Running { get => _running; set => _running = value; }
    public bool RunningAfterStart { get; init; }
    public Exception? StartFailure { get; init; }
    public Exception? TimerFailure { get; init; }
    public Action<FakeHost>? OnStart { get; init; }
    public List<string> Events { get; } = [];
    public bool IsRunning { get { Events.Add("read-running"); return _running; } }
    public void StartServer() { Events.Add("start"); if (StartFailure is not null) throw StartFailure; if (OnStart is not null) OnStart(this); else _running = RunningAfterStart; }
    public void StopServer() { Events.Add("stop"); }
    public void TriggerAutoReadTimer(object? sender) { Events.Add(sender is null ? "timer:null" : "timer:sender"); if (TimerFailure is not null) throw TimerFailure; }
}

