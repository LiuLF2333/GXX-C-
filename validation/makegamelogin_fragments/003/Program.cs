using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var state = new[] { true };
var handler = new TFrmClientConfigDlg_cgpClientConfigExChange(state);

// A null Sender is ignored, as SyncCheckGroupStates does.
handler.Handle(null, index: 0, RzCheckBoxState.Unchecked);
Assert(state[0], "null Sender leaves current global state unchanged");

// Current ItemState is authoritative. The handler ignores both event arguments
// and writes only min(Items.Count, Length(gClientConfigEx)) entries.
handler.Handle(new Group(RzCheckBoxState.Unchecked, RzCheckBoxState.Checked),
    index: 999, newState: RzCheckBoxState.Grayed);
Assert(!state[0], "uses current group ItemState rather than NewState or Index");

var widerState = new[] { false, true, true };
var widerHandler = new TFrmClientConfigDlg_cgpClientConfigExChange(widerState);
widerHandler.Handle(new Group(RzCheckBoxState.Checked), index: -17, newState: RzCheckBoxState.Unchecked);
Assert(widerState.SequenceEqual(new[] { true, true, true }), "items shorter than array update prefix and preserve trailing values");

var shorterState = new[] { false };
var shorterHandler = new TFrmClientConfigDlg_cgpClientConfigExChange(shorterState);
shorterHandler.Handle(new Group(RzCheckBoxState.Grayed, RzCheckBoxState.Checked), index: 1, newState: RzCheckBoxState.Checked);
Assert(!shorterState[0], "Grayed is not cbChecked and group count is capped by array length");

Expect<InvalidCastException>(() => handler.Handle(new object(), 0, RzCheckBoxState.Checked));
Expect<ArgumentNullException>(() => new TFrmClientConfigDlg_cgpClientConfigExChange(null!));
Console.WriteLine("ClientConfigExChange behavior checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Failed: " + message);
}

static void Expect<TException>(Action action) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
}

sealed class Group(params RzCheckBoxState[] states) : IClientConfigExCheckGroup
{
    public int ItemCount => states.Length;
    public RzCheckBoxState GetItemState(int index) => states[index];
}
