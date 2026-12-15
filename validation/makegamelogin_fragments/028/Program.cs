using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new RecordingHost(resourcesChanged: false);
TfrmGUI_cbbUpdateStateDlgHorzAlignChange.Execute(host);
Check(host.ResourcesChanged, "handler marks shared resources dirty");
Check(host.WriteCount == 1 && host.LastWrittenValue, "one explicit true write");

// Delphi performs the assignment on every Change event, including repeated values;
// this slice does not add change detection or depend on the selected enum/index.
TfrmGUI_cbbUpdateStateDlgHorzAlignChange.Execute(host);
Check(host.ResourcesChanged && host.WriteCount == 2, "repeated event still writes the flag");

var alreadyDirty = new RecordingHost(resourcesChanged: true);
TfrmGUI_cbbUpdateStateDlgHorzAlignChange.Execute(alreadyDirty);
Check(alreadyDirty.ResourcesChanged && alreadyDirty.WriteCount == 1 && alreadyDirty.LastWrittenValue,
    "already-dirty state receives the same assignment");

try
{
    TfrmGUI_cbbUpdateStateDlgHorzAlignChange.Execute(null!);
    throw new InvalidOperationException("Expected null host rejection.");
}
catch (ArgumentNullException)
{
}

Console.WriteLine("GuiEdit horizontal-alignment change handler checks passed.");

sealed class RecordingHost(bool resourcesChanged) : ITfrmGUICbbUpdateStateDlgHorzAlignChangeHost
{
    public bool ResourcesChanged { get; private set; } = resourcesChanged;
    public bool LastWrittenValue { get; private set; }
    public int WriteCount { get; private set; }

    public void SetResourcesChanged(bool value)
    {
        LastWrittenValue = value;
        ResourcesChanged = value;
        WriteCount++;
    }
}
