using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var sourcePayload = new byte[] { 1, 2, 3 };
var source = new M2OwnedRecordCell<ProbeRecord>(new ProbeRecord(1, "source", sourcePayload));
var list = new M2DataCommonOwnedRecordList<ProbeRecord>(value =>
    value with { Payload = (byte[])value.Payload.Clone() });

var first = list.AddCopy(source);
Check(first.Value.Number == source.Value.Number && first.Value.Text == source.Value.Text && first.Value.Payload.Length == source.Value.Payload.Length && first.Value.Payload[0] == source.Value.Payload[0] && first.Value.Payload[1] == source.Value.Payload[1] && first.Value.Payload[2] == source.Value.Payload[2], "Add copies every field from the source record");
Check(!ReferenceEquals(first, source), "Add returns an allocated copy, not the caller's cell");
Check(!ReferenceEquals(first.Value.Payload, source.Value.Payload), "inline-array record copy uses an explicit deep-copy adapter");
Check(ReferenceEquals(list.GetItem(0), first), "indexed access returns the stored mutable cell");

first.Value = first.Value with { Number = 2 };
Check(list.GetItem(0)!.Value.Number == 2, "mutating the returned pointer updates the list entry");
Check(source.Value.Number == 1, "mutating the stored copy leaves the caller's source untouched");
first.Value.Payload[0] = 99;
Check(source.Value.Payload[0] == 1, "mutating copied inline-array storage does not affect the input record");

var second = list.InsertCopyAtFront(new M2OwnedRecordCell<ProbeRecord>(new ProbeRecord(3, "front", [3])));
Check(list.Count == 2 && ReferenceEquals(list.GetItem(0), second) && ReferenceEquals(list.GetItem(1), first),
    "auction Insert allocates and inserts the copy at index zero");
Check(second.Value.Number == 3 && second.Value.Text == "front" && second.Value.Payload.Length == 1 && second.Value.Payload[0] == 3,
    "front insertion copies its input record");

Check(list.GetItem(-1) is null && list.GetItem(2) is null, "out-of-range indexed reads return nil");
list.DeleteIfInRange(-1);
list.DeleteIfInRange(list.Count);
Check(list.Count == 2, "out-of-range Delete is a no-op");
list.DeleteIfInRange(0);
Check(list.Count == 1 && ReferenceEquals(list.GetItem(0), first), "valid Delete removes only the requested cell");

list.Clear();
Check(list.Count == 0 && list.GetItem(0) is null, "Clear removes all owned cells");
Check(first.Value.Number == 2 && second.Value.Number == 3,
    "external cell references remain valid values after list ownership is cleared");

bool nullRejected = false;
try { list.AddCopy(null!); }
catch (ArgumentNullException) { nullRejected = true; }
Check(nullRejected, "Add through a nil pointer is rejected rather than inventing a record");

Console.WriteLine("M2DataCommon owning-record list checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

readonly record struct ProbeRecord(int Number, string Text, byte[] Payload);
