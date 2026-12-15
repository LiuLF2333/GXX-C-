using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var events = new List<string>();
var first = new FakeResource("first", events);
var duplicate = new FakeResource("duplicate", events);
var policy = new ImageListSlotPolicy([first, null, duplicate, duplicate]);

Check(policy.Count == 4, "backing array length is preserved");
Check(ReferenceEquals(policy.GetSlot(0), first) && ReferenceEquals(policy.GetSlot(2), duplicate), "slot identity is preserved");
Check(policy.GetSlot(-1) is null && policy.GetSlot(4) is null, "invalid slot reads return nil");

// Delphi's SetIndex guard ignores invalid indexes but accepts nil and duplicate pointers.
policy.SetSlot(-1, duplicate);
policy.SetSlot(4, first);
Check(ReferenceEquals(policy.GetSlot(0), first), "negative SetIndex is ignored");
Check(ReferenceEquals(policy.GetSlot(2), duplicate), "past-end SetIndex is ignored");
policy.SetSlot(1, duplicate);
policy.SetSlot(0, null);
Check(ReferenceEquals(policy.GetSlot(1), duplicate) && policy.GetSlot(0) is null, "valid nil and duplicate assignments are direct");

events.Clear();
var initFirst = new FakeResource("init-first", events);
var initPolicy = new ImageListSlotPolicy([initFirst, null, null]);
var factories = new List<int>();
initPolicy.InitializeMissingSlots(index =>
{
    factories.Add(index);
    return new FakeResource("created-" + index, events);
});
Check(ReferenceEquals(initPolicy.GetSlot(0), initFirst) && factories.SequenceEqual([1, 2]),
    "Initialize keeps existing references and fills only nil slots in increasing order.");
Check(events.SequenceEqual(["initialize:created-1", "initialize:created-2"]),
    "new resource is stored before and then initialized once per nil slot.");

events.Clear();
policy.ReleaseOwnedSlots();
Check(events.SequenceEqual([
        "finalize:duplicate", "free:duplicate",
        "finalize:duplicate", "free:duplicate",
        "finalize:duplicate", "free:duplicate"]),
    "destructor walks current initialized slots in order and does not deduplicate references");
Check(policy.GetSlot(0) is null && policy.GetSlot(1) is null && policy.GetSlot(2) is null && policy.GetSlot(3) is null,
    "FreeAndNil semantics clear every visited slot");

events.Clear();
var noOp = new ImageListSlotPolicy([null]);
noOp.ReleaseOwnedSlots();
Check(events.Count == 0, "nil slots are skipped");

var throwing = new FakeResource("throw", events) { ThrowOnFinalize = true };
var failurePolicy = new ImageListSlotPolicy([throwing, new FakeResource("after", events)]);
Throws<InvalidOperationException>(failurePolicy.ReleaseOwnedSlots, "Finalize exceptions propagate");
Check(events.SequenceEqual(["finalize:throw"]), "an exception stops later slots and does not call Free");
Check(ReferenceEquals(failurePolicy.GetSlot(0), throwing), "failed Finalize leaves the slot untouched");
Check(failurePolicy.GetSlot(1) is not null, "later slots remain untouched after failure");

Console.WriteLine("Client slice 074 ImageList slot policy checks passed.");

static void Throws<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException(message);
}

sealed class FakeResource(string name, List<string> events) : IImageListSlotResource
{
    public bool ThrowOnFinalize { get; init; }
    public void InitializeImages() => events.Add("initialize:" + name);
    public void FinalizeImages()
    {
        events.Add("finalize:" + name);
        if (ThrowOnFinalize) throw new InvalidOperationException("synthetic finalize failure");
    }

    public void Free() => events.Add("free:" + name);
}
