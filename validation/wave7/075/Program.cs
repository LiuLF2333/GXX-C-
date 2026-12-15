using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new RecordingHost(checkedValue: true);
Wave7ShowLogTogglePolicy.OnClick(host);
Assert(host.Events.SequenceEqual(new[] { "read", "write:True" }), "single checked read precedes global assignment");
Assert(host.ShowLog, "checked value is copied to ShowLog");

host = new RecordingHost(checkedValue: false);
Wave7ShowLogTogglePolicy.OnClick(host);
Assert(host.Events.SequenceEqual(new[] { "read", "write:False" }), "unchecked value is also copied exactly");
Assert(!host.ShowLog, "false checkbox state clears ShowLog");

host = new RecordingHost(checkedValue: false) { OnRead = h => h.Checked = true };
Wave7ShowLogTogglePolicy.OnClick(host);
Assert(host.Events.SequenceEqual(new[] { "read", "write:False" }), "the handler snapshots Checked once before writing");
Assert(!host.ShowLog, "later control mutation does not replace the captured value");

var readFailure = new RecordingHost(true) { ReadFailure = new InvalidOperationException("read") };
ExpectSame(readFailure.ReadFailure!, () => Wave7ShowLogTogglePolicy.OnClick(readFailure), "read exception propagates");
Assert(readFailure.Events.SequenceEqual(new[] { "read" }), "read failure prevents assignment");

var writeFailure = new RecordingHost(true) { WriteFailure = new InvalidOperationException("write") };
ExpectSame(writeFailure.WriteFailure!, () => Wave7ShowLogTogglePolicy.OnClick(writeFailure), "write exception propagates");
Assert(writeFailure.Events.SequenceEqual(new[] { "read", "write:True" }), "assignment failure follows the one read");

bool nullRejected = false;
try { Wave7ShowLogTogglePolicy.OnClick(null!); }
catch (ArgumentNullException) { nullRejected = true; }
Assert(nullRejected, "missing host is explicit rather than silently ignored");
Console.WriteLine("Wave7 show-log toggle checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
static void ExpectSame(Exception expected, Action action, string message)
{
    try { action(); }
    catch (Exception actual) when (ReferenceEquals(actual, expected)) { return; }
    throw new InvalidOperationException(message);
}
sealed class RecordingHost(bool checkedValue) : IShowLogToggleHost
{
    public bool Checked { get; set; } = checkedValue;
    public bool ShowLog { get; private set; }
    public List<string> Events { get; } = [];
    public Exception? ReadFailure { get; init; }
    public Exception? WriteFailure { get; init; }
    public Action<RecordingHost>? OnRead { get; init; }
    public bool ReadChecked()
    {
        Events.Add("read");
        if (ReadFailure is not null) throw ReadFailure;
        bool value = Checked;
        OnRead?.Invoke(this);
        return value;
    }
    public void WriteShowLog(bool value)
    {
        Events.Add($"write:{value}");
        if (WriteFailure is not null) throw WriteFailure;
        ShowLog = value;
    }
}
