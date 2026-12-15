using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var a = new object();
var b = new object();
var c = new object();
var host = new RecordingHost([a, b, c]);

Wave6ThreadManagerClearPolicy.Clear(host);

Sequence(["terminate:0", "terminate:1", "terminate:2", "wait:0", "free:0",
    "wait:1", "free:1", "wait:2", "free:2", "clear"], host.Events,
    "Clear signals every thread before wait/free and clears the list last");
Check(host.CountDuringCallbacks.All(count => count == 3),
    "Delphi keeps the manager list populated until all cleanup has finished");
Check(host.Items.Count == 0, "the final clear empties the list");

var waitFailure = new RecordingHost([new object(), new object()]) { ThrowOn = "wait:0" };
Expect<InvalidOperationException>(() => Wave6ThreadManagerClearPolicy.Clear(waitFailure),
    "wait exception propagates");
Sequence(["terminate:0", "terminate:1", "wait:0"], waitFailure.Events,
    "wait failure prevents frees, later waits, and list clear");
Check(waitFailure.Count == 2, "wait failure leaves list intact");

var freeFailure = new RecordingHost([new object(), new object()]) { ThrowOn = "free:0" };
Expect<InvalidOperationException>(() => Wave6ThreadManagerClearPolicy.Clear(freeFailure),
    "free exception propagates");
Sequence(["terminate:0", "terminate:1", "wait:0", "free:0"], freeFailure.Events,
    "free failure prevents later cleanup and final list clear");

var empty = new RecordingHost([]);
Wave6ThreadManagerClearPolicy.Clear(empty);
Sequence(["clear"], empty.Events, "empty manager still clears its list");

Console.WriteLine("ThreadManagerClearPolicy checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}

static void Expect<TException>(Action action, string message) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException($"Expected {typeof(TException).Name}: {message}");
}

sealed class RecordingHost(List<object> items) : IThreadManagerClearHost<object>
{
    public List<object> Items { get; } = items;
    public List<string> Events { get; } = [];
    public List<int> CountDuringCallbacks { get; } = [];
    public string? ThrowOn { get; init; }
    public int Count => Items.Count;

    public object GetAt(int index) => Items[index];

    public void Terminate(object thread) => Record($"terminate:{Items.IndexOf(thread)}");
    public void WaitFor(object thread) => Record($"wait:{Items.IndexOf(thread)}");
    public void Free(object thread) => Record($"free:{Items.IndexOf(thread)}");
    public void ClearList()
    {
        Record("clear");
        Items.Clear();
    }

    private void Record(string operation)
    {
        CountDuringCallbacks.Add(Count);
        Events.Add(operation);
        if (ThrowOn == operation)
            throw new InvalidOperationException(operation);
    }
}
