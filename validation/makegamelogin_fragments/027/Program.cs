using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new ResourceFlagHost(initial: false);
TfrmGUI_cbbOtherHintAlignmentClick.Execute(host);
Check(host.Value, "click sets the shared resources-changed flag");
Check(host.WriteCount == 1, "click performs one flag write");
Check(host.LastWrittenValue == true, "click writes true");

// The flag write is idempotent; clicking again must not reset unrelated state.
TfrmGUI_cbbOtherHintAlignmentClick.Execute(host);
Check(host.Value && host.WriteCount == 2, "repeat click leaves the flag set and writes true again");

var alreadyChangedHost = new ResourceFlagHost(initial: true);
TfrmGUI_cbbOtherHintAlignmentClick.Execute(alreadyChangedHost);
Check(alreadyChangedHost.Value && alreadyChangedHost.WriteCount == 1, "already-set state remains set");

bool rejectedNullHost = false;
try { TfrmGUI_cbbOtherHintAlignmentClick.Execute(null!); }
catch (ArgumentNullException) { rejectedNullHost = true; }
Check(rejectedNullHost, "null host is rejected");

Console.WriteLine("cbbOtherHintAlignmentClick behavior passed: it only marks resources changed.");

sealed class ResourceFlagHost(bool initial) : ITfrmGUICbbOtherHintAlignmentClickHost
{
    public bool Value { get; private set; } = initial;
    public int WriteCount { get; private set; }
    public bool? LastWrittenValue { get; private set; }

    public void SetResourcesChanged(bool value)
    {
        WriteCount++;
        LastWrittenValue = value;
        Value = value;
    }
}
