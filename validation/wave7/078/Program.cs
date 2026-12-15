using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var activeEvents = new List<string>();
var active = new RecordingHost(true, new RecordingManager(activeEvents), activeEvents);
int action = 17;
Wave7_078_FormClosePolicy.OnFormClose(active, ref action);
Check(active.Events.SequenceEqual(new[] { "read-active", "set-active:False", "free-manager" }),
    "active listener stops before manager release");
Check(action == 17, "Delphi close action remains unchanged");

var inactiveEvents = new List<string>();
var inactive = new RecordingHost(false, null, inactiveEvents);
action = -2;
Wave7_078_FormClosePolicy.OnFormClose(inactive, ref action);
Check(inactive.Events.SequenceEqual(new[] { "read-active" }), "inactive listener and nil manager are safe");
Check(action == -2, "close action remains unchanged on the nil-manager path");

var failingEvents = new List<string>();
var failing = new RecordingHost(true,
    new RecordingManager(failingEvents) { Failure = new InvalidOperationException("free") }, failingEvents);
try { Wave7_078_FormClosePolicy.OnFormClose(failing, ref action); throw new Exception("expected manager failure"); }
catch (InvalidOperationException ex) when (ex.Message == "free") { }
Check(failing.Events.SequenceEqual(new[] { "read-active", "set-active:False", "free-manager" }),
    "manager exception propagates after stopping the listener");

Console.WriteLine("Wave7/078 FormClose checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingHost(bool active, IUpdateGateServerManager? manager, List<string> events) : IUpdateGateFormCloseHost
{
    public List<string> Events => events;
    public bool IsServerSocketActive { get { Events.Add("read-active"); return active; } }
    public IUpdateGateServerManager? ServerManager => manager;
    public void SetServerSocketActive(bool value) => Events.Add($"set-active:{value}");
}

sealed class RecordingManager(List<string> events) : IUpdateGateServerManager
{
    public Exception? Failure { get; init; }
    public void Free()
    {
        events.Add("free-manager");
        if (Failure is not null) throw Failure;
    }
}
