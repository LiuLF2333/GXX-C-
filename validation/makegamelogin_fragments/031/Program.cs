using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new ResourceFlagHost(initial: false);
TfrmGUI_chkItemHintNoShowZeroValueClick.Execute(host);
Check(host.Value, "click sets the shared resources-changed flag");
Check(host.WriteCount == 1, "click performs one flag write");
Check(host.LastWrittenValue == true, "click writes true");

// The handler does not inspect checkbox state, persist configuration, or reset the flag.
TfrmGUI_chkItemHintNoShowZeroValueClick.Execute(host);
Check(host.Value && host.WriteCount == 2, "repeat click writes true and leaves the flag set");
Check(host.PersistenceCalls == 0 && host.RebuildCalls == 0, "click has no persistence or rebuild side effects");

var alreadyChangedHost = new ResourceFlagHost(initial: true);
TfrmGUI_chkItemHintNoShowZeroValueClick.Execute(alreadyChangedHost);
Check(alreadyChangedHost.Value && alreadyChangedHost.WriteCount == 1, "already-set state is written true again");

bool rejectedNullHost = false;
try { TfrmGUI_chkItemHintNoShowZeroValueClick.Execute(null!); }
catch (ArgumentNullException) { rejectedNullHost = true; }
Check(rejectedNullHost, "null host is rejected");

Console.WriteLine("chkItemHintNoShowZeroValueClick behavior passed: it only marks resources changed.");

sealed class ResourceFlagHost(bool initial) : ITfrmGUIChkItemHintNoShowZeroValueClickHost
{
    public bool Value { get; private set; } = initial;
    public int WriteCount { get; private set; }
    public bool? LastWrittenValue { get; private set; }
    public int PersistenceCalls { get; private set; }
    public int RebuildCalls { get; private set; }

    public void SetResourcesChanged(bool value)
    {
        WriteCount++;
        LastWrittenValue = value;
        Value = value;
    }
}
