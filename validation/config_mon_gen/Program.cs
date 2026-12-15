using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

Application.SetHighDpiMode(HighDpiMode.SystemAware);
var host = new FakeHost
{
    Rows = [new("比奇", 12, 34, "祖玛卫士"), new("盟重", -2, 0, "骷髅")],
    LockEnabled = true
};
using var form = new TFrmConfigMonGen(host);
form.Open();
Assert(host.LockReason == 14 && host.UnlockCalls == 1, "read lock reason and unlock");
Assert(host.LockWasHeldDuringSnapshot, "snapshot occurs under lock");
Assert(host.LockWasReleasedBeforeModal, "modal starts after the read lock is released");
Assert(form.ListBoxMonGen.Items.Count == 2, "rows appended");
Assert(form.ListBoxMonGen.Items[0]!.ToString() == "比奇(12:34) - 祖玛卫士", "first display text");
Assert(form.ListBoxMonGen.Items[0] is MonGenDisplayInfo, "source object association is retained");
Assert(form.ListBoxMonGen.Items[1]!.ToString() == "盟重(-2:0) - 骷髅", "signed coordinates");

form.ListBoxMonGen.SelectedIndex = 1;
typeof(TFrmConfigMonGen).GetMethod("ListBoxMonGenDblClick", BindingFlags.Instance | BindingFlags.NonPublic)!
    .Invoke(form, [form.ListBoxMonGen, EventArgs.Empty]);
Assert(host.Clipboard == "盟重(-2:0) - 骷髅", "double-click copies selected display row");

form.Open();
Assert(form.ListBoxMonGen.Items.Count == 4, "Open appends and does not clear existing rows");
Assert(host.UnlockCalls == 2 && host.ModalCalls == 2, "repeated modal opens");

var noLockHost = new FakeHost { Rows = [new("X", 1, 2, "Y")], LockEnabled = false };
using var noLockForm = new TFrmConfigMonGen(noLockHost);
noLockForm.Open();
Assert(noLockHost.LockCalls == 0 && noLockHost.UnlockCalls == 0, "single-threaded path avoids lock calls");

var throwingHost = new FakeHost { LockEnabled = true, ThrowOnSnapshot = true };
using var throwingForm = new TFrmConfigMonGen(throwingHost);
try { throwingForm.Open(); throw new Exception("expected snapshot exception"); }
catch (InvalidOperationException) { }
Assert(throwingHost.UnlockCalls == 1 && throwingHost.ModalCalls == 0, "exception still unlocks and skips modal");

// The Delphi form samples g_MultiThreadRun independently before LockR and in
// finally. Exercise the production form with a changing scripted host flag.
var turnedOffHost = new FakeHost { Rows = [new("A", 1, 2, "B")] };
turnedOffHost.MultiThreadRunReads.Enqueue(true);
turnedOffHost.MultiThreadRunReads.Enqueue(false);
using var turnedOffForm = new TFrmConfigMonGen(turnedOffHost);
turnedOffForm.Open();
Assert(turnedOffHost.MultiThreadRunReadCount == 2, "flag is sampled before lock and again in finally");
Assert(turnedOffHost.LockCalls == 1 && turnedOffHost.UnlockCalls == 0,
    "finally uses the changed flag and skips unlock");

var turnedOnHost = new FakeHost { Rows = [new("A", 1, 2, "B")] };
turnedOnHost.MultiThreadRunReads.Enqueue(false);
turnedOnHost.MultiThreadRunReads.Enqueue(true);
using var turnedOnForm = new TFrmConfigMonGen(turnedOnHost);
turnedOnForm.Open();
Assert(turnedOnHost.MultiThreadRunReadCount == 2, "flag is sampled on both sides of the scan");
Assert(turnedOnHost.LockCalls == 0 && turnedOnHost.UnlockCalls == 1,
    "finally uses the changed flag and unlocks");

Console.WriteLine("ConfigMonGen locking, row formatting, append, clipboard, and modal-order checks passed.");

static void Assert(bool condition, string name)
{
    if (!condition) throw new Exception("Failed: " + name);
}

sealed class FakeHost : IConfigMonGenHost
{
    public Queue<bool> MultiThreadRunReads { get; } = new();
    public int MultiThreadRunReadCount { get; private set; }
    public bool MultiThreadRun
    {
        get
        {
            MultiThreadRunReadCount++;
            return MultiThreadRunReads.Count > 0 ? MultiThreadRunReads.Dequeue() : LockEnabled;
        }
    }
    public bool LockEnabled { get; set; }
    public IReadOnlyList<MonGenDisplayInfo> Rows { get; set; } = [];
    public bool ThrowOnSnapshot { get; set; }
    public bool LockWasHeldDuringSnapshot { get; private set; }
    public bool LockWasReleasedBeforeModal { get; private set; }
    public bool IsLocked { get; private set; }
    public int LockReason { get; private set; }
    public int LockCalls { get; private set; }
    public int UnlockCalls { get; private set; }
    public int ModalCalls { get; private set; }
    public string? Clipboard { get; private set; }
    public void LockRead(int reason) { LockCalls++; LockReason = reason; IsLocked = true; }
    public IReadOnlyList<MonGenDisplayInfo> GetMonGenItems()
    {
        LockWasHeldDuringSnapshot = IsLocked;
        if (ThrowOnSnapshot) throw new InvalidOperationException("snapshot failure");
        return Rows;
    }
    public void UnlockRead() { UnlockCalls++; IsLocked = false; }
    public void SetClipboardText(string text) => Clipboard = text;
    public DialogResult ShowModal(Form form) { ModalCalls++; LockWasReleasedBeforeModal = !IsLocked; return DialogResult.OK; }
}
