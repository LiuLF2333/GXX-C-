using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

// The Delphi event itself forwards to the no-argument form helper once. That helper
// reads the current ItemIndex and sets Add=True, Delete/Clear=(ItemIndex >= 0).
var form = new FakeProtectFileForm { ItemIndex = -1 };
ProtectFileIndexClickPolicy.Handle(form.RefreshButtons);
Check(form.RefreshCount == 1, "click forwards exactly once to Method_7F06E0");
Check(form.AddEnabled && !form.DeleteEnabled && !form.ClearEnabled,
    "no selection enables Add only");

form.ItemIndex = 0;
ProtectFileIndexClickPolicy.Handle(form.RefreshButtons);
Check(form.RefreshCount == 2, "each click performs one refresh, with no hidden caching");
Check(form.AddEnabled && form.DeleteEnabled && form.ClearEnabled,
    "a selected protection record enables Add, Delete and Clear");

form.ItemIndex = -2;
ProtectFileIndexClickPolicy.Handle(form.RefreshButtons);
Check(form.RefreshCount == 3 && form.AddEnabled && !form.DeleteEnabled && !form.ClearEnabled,
    "all negative ItemIndex values disable Delete and Clear");

var failure = new InvalidOperationException("refresh failed");
try
{
    ProtectFileIndexClickPolicy.Handle(() => throw failure);
    throw new InvalidOperationException("expected helper failure");
}
catch (InvalidOperationException ex) when (ReferenceEquals(ex, failure)) { }

Console.WriteLine("ProtectFileIndexClick differential checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeProtectFileForm
{
    public int ItemIndex { get; set; }
    public int RefreshCount { get; private set; }
    public bool AddEnabled { get; private set; }
    public bool DeleteEnabled { get; private set; }
    public bool ClearEnabled { get; private set; }

    public void RefreshButtons()
    {
        RefreshCount++;
        AddEnabled = true;
        bool hasSelection = ItemIndex >= 0;
        DeleteEnabled = hasSelection;
        ClearEnabled = hasSelection;
    }
}
