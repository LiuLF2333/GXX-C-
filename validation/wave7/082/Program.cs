using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var values = new[] { 1000, 3000, 6_000_000, int.MinValue, int.MaxValue };
foreach (int value in values)
{
    var host = new RecordingHost(value);
    Wave7_082_CheckTimeChangePolicy.OnChange(host);
    Check(host.Events.SequenceEqual(new[] { "read", $"write:{value}" }),
        "the Value getter is read exactly once before assigning g_CheckTime");
    Check(host.GlobalValue == value, "the Integer value is assigned without narrowing");
}

var readFailure = new InvalidOperationException("spin value failed");
var failedRead = new RecordingHost(7) { ReadFailure = readFailure };
Check(ThrowsSame(() => Wave7_082_CheckTimeChangePolicy.OnChange(failedRead), readFailure),
    "a Value getter exception propagates unchanged");
Check(failedRead.Events.SequenceEqual(new[] { "read" }),
    "a failed Value read prevents the global assignment");

var writeFailure = new InvalidOperationException("global assignment failed");
var failedWrite = new RecordingHost(9) { WriteFailure = writeFailure };
Check(ThrowsSame(() => Wave7_082_CheckTimeChangePolicy.OnChange(failedWrite), writeFailure),
    "a global assignment exception propagates unchanged");
Check(failedWrite.Events.SequenceEqual(new[] { "read", "write:9" }),
    "the assignment is attempted after the Value read");

bool nullHostRejected = false;
try { Wave7_082_CheckTimeChangePolicy.OnChange(null!); }
catch (ArgumentNullException ex) { nullHostRejected = ex.ParamName == "host"; }
Check(nullHostRejected, "a missing host is rejected explicitly");

Console.WriteLine("TfrmMain.seCheckTimeChange checks passed.");

static bool ThrowsSame(Action action, Exception expected)
{
    try { action(); }
    catch (Exception actual) { return ReferenceEquals(actual, expected); }
    return false;
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingHost(int spinValue) : IUpdateGateCheckTimeChangeHost
{
    public List<string> Events { get; } = [];
    public int GlobalValue { get; private set; }
    public Exception? ReadFailure { get; init; }
    public Exception? WriteFailure { get; init; }

    public int ReadSpinEditValue()
    {
        Events.Add("read");
        if (ReadFailure is not null) throw ReadFailure;
        return spinValue;
    }

    public void WriteGlobalCheckTime(int value)
    {
        Events.Add($"write:{value}");
        if (WriteFailure is not null) throw WriteFailure;
        GlobalValue = value;
    }
}
