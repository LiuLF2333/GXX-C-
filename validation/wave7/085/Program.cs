using GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}

// Socket scan always precedes the first timer read. A 10 minute reset takes its own
// fresh tick sample and skips record enumeration, then the normal-mode tail is skipped.
var reset = new TimerHost { TenMinuteBaseTick = 10, DisconnectedEligibleCount = 8, HighDefenseOnly = false };
reset.Ticks.Enqueue(600_010);
reset.Ticks.Enqueue(600_020);
ServerAllocationTimerPolicy.OnTimer(reset);
Check(reset.TenMinuteBaseTick == 600_020 && reset.DisconnectedEligibleCount == 0, "10 minute gate resets count and snapshots a fresh tick");
Check(reset.RecordsRead.Count == 0, "10 minute reset bypasses the record loop");
Sequence(["scan:False", "tick:600010", "tick:600020"], reset.Events, "10 minute call order");

// When two eligible disconnections have been recorded, enter high-defense mode.
// Tail check is a separate tick read, as in the Delphi expression.
var enter = new TimerHost { TenMinuteBaseTick = 5_000, DisconnectedEligibleCount = 2 };
enter.Ticks.Enqueue(5_100);
enter.Ticks.Enqueue(6_000);
enter.Ticks.Enqueue(6_001);
ServerAllocationTimerPolicy.OnTimer(enter);
Check(enter.HighDefenseOnly && enter.HighDefenseBaseTick == 6_000, "threshold enters high-defense mode");
Check(enter.Logs.SequenceEqual([ServerAllocationTimerPolicy.HighDefenseMessage]), "high-defense message is emitted");
Sequence(["scan:False", "tick:5100", "tick:6000", "log:" + ServerAllocationTimerPolicy.HighDefenseMessage, "tick:6001"], enter.Events,
    "mode-entry and tail order");

// In count mode, capture Count once and apply short-circuit gates before querying
// GetTickCount. A zero disconnect tick and tagged/live socket must not read a tick.
var count = new TimerHost { TenMinuteBaseTick = 100, DisconnectedEligibleCount = 0 };
count.Ticks.Enqueue(101); // 10 minute gate
count.Ticks.Enqueue(5_100); // record 2 is exactly 5 seconds disconnected
count.Records.Add(new ServerRecord(null, 100));
count.Records.Add(new ServerRecord(new ServerSocket(1), 100));
count.Records.Add(new ServerRecord(new ServerSocket(0), 0));
count.Records.Add(new ServerRecord(new ServerSocket(0), 100));
ServerAllocationTimerPolicy.OnTimer(count);
Check(count.DisconnectedEligibleCount == 1, "only untagged non-null sockets disconnected at least five seconds count");
Check(count.ReadCountCalls == 1 && count.RecordsRead.SequenceEqual([0, 1, 2, 3]), "captured loop bound and record order");
Sequence(["scan:False", "tick:101", "count", "record:0", "record:1", "record:2", "record:3", "tick:5100"], count.Events,
    "record checks short-circuit tick reads");

// DWORD subtraction wraps across UInt32 rollover.
var wrap = new TimerHost { TenMinuteBaseTick = 0, DisconnectedEligibleCount = 0 };
wrap.Ticks.Enqueue(1);
wrap.Ticks.Enqueue(1);
wrap.Records.Add(new ServerRecord(new ServerSocket(0), uint.MaxValue - 1));
ServerAllocationTimerPolicy.OnTimer(wrap);
Check(wrap.DisconnectedEligibleCount == 0, "wrapped elapsed 9 is under five-second gate");

// At exactly five minutes in high-defense mode, reset and log normal mode.
var leave = new TimerHost { TenMinuteBaseTick = 1, DisconnectedEligibleCount = 9,
    HighDefenseOnly = true, HighDefenseBaseTick = 100 };
leave.Ticks.Enqueue(100); // 10 minute gate is false because elapsed is under the threshold
leave.Ticks.Enqueue(300_100); // tail gate elapsed exactly 300,000
leave.Ticks.Enqueue(300_200); // new 10 minute base
ServerAllocationTimerPolicy.OnTimer(leave);
Check(!leave.HighDefenseOnly && leave.TenMinuteBaseTick == 300_200 && leave.DisconnectedEligibleCount == 0,
    "five minute gate returns to normal and resets count");
Check(leave.Logs.SequenceEqual([ServerAllocationTimerPolicy.NormalMessage]), "normal-mode message emitted once");

// Exceptions propagate at their source point and skip all later operations.
var scanFailure = new TimerHost { ScanException = new ApplicationException("scan") };
Expect<ApplicationException>(() => ServerAllocationTimerPolicy.OnTimer(scanFailure), "scan failure propagates");
Check(scanFailure.Ticks.Count == 0, "scan failure occurs before tick read");
var logFailure = new TimerHost { TenMinuteBaseTick = 0, DisconnectedEligibleCount = 2,
    LogException = new InvalidOperationException("log") };
logFailure.Ticks.Enqueue(1);
logFailure.Ticks.Enqueue(2);
Expect<InvalidOperationException>(() => ServerAllocationTimerPolicy.OnTimer(logFailure), "log failure propagates");
Check(logFailure.HighDefenseOnly && logFailure.HighDefenseBaseTick == 2,
    "mode state changes before logging failure");

Console.WriteLine("Wave7_085 server allocation timer checks passed.");

static void Expect<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException("Expected exception: " + message);
}

sealed class TimerHost : IServerAllocationTimerHost
{
    public Queue<uint> Ticks { get; } = new();
    public List<IServerAllocationRecord?> Records { get; } = [];
    public List<int> RecordsRead { get; } = [];
    public List<string> Events { get; } = [];
    public List<string> Logs { get; } = [];
    public int DisconnectedEligibleCount { get; set; }
    public uint TenMinuteBaseTick { get; set; }
    public bool HighDefenseOnly { get; set; }
    public uint HighDefenseBaseTick { get; set; }
    public int ReadCountCalls { get; private set; }
    public Exception? ScanException { get; init; }
    public Exception? LogException { get; init; }
    public int ServerRecordCount { get { ReadCountCalls++; Events.Add("count"); return Records.Count; } }

    public uint GetTickCount()
    {
        uint value = Ticks.Count > 0 ? Ticks.Dequeue() : 0;
        Events.Add("tick:" + value);
        return value;
    }
    public void ScanClientSockets(bool startupMode)
    {
        Events.Add("scan:" + startupMode);
        if (ScanException is not null) throw ScanException;
    }
    public IServerAllocationRecord? GetServerRecord(int index)
    {
        RecordsRead.Add(index);
        Events.Add("record:" + index);
        return Records[index];
    }
    public void WriteLog(string message)
    {
        Logs.Add(message);
        Events.Add("log:" + message);
        if (LogException is not null) throw LogException;
    }
}

sealed record ServerSocket(int Tag) : IServerAllocationSocket;
sealed record ServerRecord(IServerAllocationSocket? Socket, uint DisconnectTick) : IServerAllocationRecord;

