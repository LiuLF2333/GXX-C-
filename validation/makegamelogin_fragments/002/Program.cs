using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var initial = new[] { false, false, true, true, true };
var group = new FakeCheckGroup(TRzCheckBoxState.Checked, TRzCheckBoxState.Unchecked, TRzCheckBoxState.Grayed);
var host = new FakeHost(group, initial);
var handler = new TFrmClientConfigDlgCgpClientConfigChange(host);

// The source body ignores these event arguments and syncs the complete current group.
handler.CgpClientConfigChange(new object(), index: 99, newState: TRzCheckBoxState.Unchecked);
Assert(initial.SequenceEqual(new[] { true, false, false, true, true }), "full group sync; checked only; trailing globals unchanged");
Assert(group.ReadCount == 3, "sync clamps to group count");

// If the UI exposes more entries than the state array, only the array-sized prefix is read.
var shortState = new[] { false, false };
var longGroup = new FakeCheckGroup(TRzCheckBoxState.Unchecked, TRzCheckBoxState.Checked,
    TRzCheckBoxState.Checked, TRzCheckBoxState.Checked);
TFrmClientConfigDlgCgpClientConfigChange.SyncCheckGroupStates(longGroup, shortState);
Assert(shortState.SequenceEqual(new[] { false, true }) && longGroup.ReadCount == 2, "sync clamps to state-array length");

// The helper exits on nil; the current global array must remain unchanged.
var noGroupStates = new[] { true, false };
TFrmClientConfigDlgCgpClientConfigChange.SyncCheckGroupStates(null, noGroupStates);
Assert(noGroupStates.SequenceEqual(new[] { true, false }), "null group no-op");

Console.WriteLine("ClientConfig Change fallback handler checks passed.");

sealed class FakeCheckGroup(params TRzCheckBoxState[] values) : ITRzCheckGroupState
{
    public int ItemCount => values.Length;
    public int ReadCount { get; private set; }
    public TRzCheckBoxState GetItemState(int index)
    {
        ReadCount++;
        return values[index];
    }
}

sealed class FakeHost(ITRzCheckGroupState? group, bool[] states) : IClientConfigChangeHost
{
    public ITRzCheckGroupState? ResolveCheckGroup(object? sender) => group;
    public bool[] ClientConfigStates => states;
}
