using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var state = new ResourceChangeState(false);
TfrmGUI_chkCustomConfigDlgClick.Execute(state);
Check(state.ResourcesChanged, "event sets shared resource-changed flag");
Check(state.WriteCount == 1 && state.LastWrittenValue, "event writes true once");

TfrmGUI_chkCustomConfigDlgClick.Execute(state);
Check(state.ResourcesChanged && state.WriteCount == 2, "repeated click writes true again without toggling");
Check(state.LastWrittenValue, "already-true state remains true");

var alreadyDirty = new ResourceChangeState(true);
TfrmGUI_chkCustomConfigDlgClick.Execute(alreadyDirty);
Check(alreadyDirty.ResourcesChanged && alreadyDirty.WriteCount == 1, "already-dirty resource state receives the same assignment");

bool nullHostRejected = false;
try { TfrmGUI_chkCustomConfigDlgClick.Execute(null!); }
catch (ArgumentNullException) { nullHostRejected = true; }
Check(nullHostRejected, "missing shared-config adapter rejected");

Console.WriteLine("Fragment 030 behavior checks passed.");

sealed class ResourceChangeState(bool initialValue) : ITfrmGUICustomConfigDlgClickHost
{
    public bool ResourcesChanged { get; private set; } = initialValue;
    public int WriteCount { get; private set; }
    public bool LastWrittenValue { get; private set; }

    public void SetResourcesChanged(bool value)
    {
        ResourcesChanged = value;
        LastWrittenValue = value;
        WriteCount++;
    }
}
