using GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

var host = new RecordingHost();
MainLogClearPolicy.OnDoubleClick(host);
Check(host.Calls.SequenceEqual(["clear-log"]), "double click invokes one log Clear operation");

var failure = new InvalidOperationException("clear failed");
var failingHost = new RecordingHost { ClearFailure = failure };
Exception? propagated = null;
try { MainLogClearPolicy.OnDoubleClick(failingHost); }
catch (Exception ex) { propagated = ex; }
Check(ReferenceEquals(propagated, failure), "Clear exception propagates unchanged");
Check(failingHost.Calls.SequenceEqual(["clear-log"]), "no follow-up operation occurs after Clear failure");

bool nullHostRejected = false;
try { MainLogClearPolicy.OnDoubleClick(null!); }
catch (ArgumentNullException ex) when (ex.ParamName == "host") { nullHostRejected = true; }
Check(nullHostRejected, "missing host is rejected explicitly");

Console.WriteLine("Wave7 mmoMainLogDblClick checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed class RecordingHost : IMainLogClearHost
{
    public List<string> Calls { get; } = [];
    public Exception? ClearFailure { get; init; }
    public void ClearMainLog()
    {
        Calls.Add("clear-log");
        if (ClearFailure is not null) throw ClearFailure;
    }
}
