using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static ActorStruckQueueRecord Message(int id, string text)
    => new(id, 1, 2, 3, new ActorStruckFeatureRecord(4, new byte[256]), 5, text, 6);

var sourceFeatureBytes = Enumerable.Range(0, 256).Select(index => (byte)index).ToArray();
var feature = new ActorStruckFeatureRecord(unchecked((int)0xF1234567), sourceFeatureBytes);
sourceFeatureBytes[255] = 0; // A TFeature parameter is a by-value record, not shared pointer storage.

var queue = new QueueAdapter(new[]
{
    Message(31, "first struck"), Message(10, "action"), Message(31, "second struck"),
    Message(65567, "same low word but different Integer ID"), Message(801, "space move")
});
long flags = unchecked((long)0xFEDCBA9876543210UL);
ActorStruckMessagePolicy.UpdateStruckMsg(queue, 31, -123, 456, 7, feature, flags, "受击消息", -1);
Check(queue.Items.Select(item => item.Ident).SequenceEqual(new[] { 10, 65567, 801, 31 }), "only exact integer IDs are coalesced, and other action IDs survive");
Check(queue.Events.SequenceEqual(new[]
{
    "lock", "release:second struck", "delete:2:second struck", "release:first struck", "delete:0:first struck", "unlock",
    "lock", "append:受击消息", "unlock"
}), "UpdateStruckMsg reverse iteration, Dispose-before-Delete, and two lock-region order");
var replacement = queue.Items[^1];
Check(replacement.X == -123 && replacement.Y == 456 && replacement.Direction == 7 && replacement.Sound == -1, "replacement payload copied exactly");
Check(replacement.State == flags, "all 64 state flag bits, including the sign bit, are preserved");
Check(replacement.Feature.Feature == unchecked((int)0xF1234567) && replacement.Feature.Buffer[255] == 255, "full TFeature integer and 256-byte buffer are copied");
Check(!ReferenceEquals(replacement.Feature, feature), "each appended queue record owns its TFeature value copy");

queue.Events.Clear();
ActorStruckMessagePolicy.CleanStruckMsg(queue);
Check(queue.Items.Select(item => item.Ident).SequenceEqual(new[] { 10, 65567, 801 }), "CleanStruckMsg removes ID 31 only and preserves relative order");
Check(queue.Events.SequenceEqual(new[] { "lock", "delete:3:受击消息", "release:受击消息", "unlock" }), "cleanup Delete-before-Dispose order");

var generalId = new QueueAdapter(new[] { Message(10, "turn"), Message(31, "struck"), Message(10, "new turn") });
ActorStruckMessagePolicy.UpdateStruckMsg(generalId, 10, 8, 9, 0, feature, 0, "replacement turn", 0);
Check(generalId.Items.Select(item => item.Ident).SequenceEqual(new[] { 31, 10 }), "UpdateStruckMsg coalesces its supplied Word ID, not just SM_STRUCK");

var several = new QueueAdapter(new[] { Message(31, "a"), Message(8, "keep"), Message(31, "b"), Message(31, "c") });
ActorStruckMessagePolicy.CleanStruckMsg(several);
Check(several.Items.Count == 1 && several.Items[0].Text == "keep", "all struck duplicates cleaned");
Check(several.Events.SequenceEqual(new[] { "lock", "delete:3:c", "release:c", "delete:2:b", "release:b", "delete:0:a", "release:a", "unlock" }), "multiple cleanup records visited backwards");

var failure = new QueueAdapter(new[] { Message(31, "will fail") }) { FailRelease = true };
try { ActorStruckMessagePolicy.UpdateStruckMsg(failure, 31, 0, 0, 0, feature, 0, "not appended", 0); throw new Exception("Expected release failure"); }
catch (ReleaseFailure) { }
Check(failure.Events.SequenceEqual(new[] { "lock", "release:will fail", "unlock" }) && failure.Items.Count == 1, "release exception unlocks, stops deletion, and prevents append");

var empty = new QueueAdapter(Array.Empty<ActorStruckQueueRecord>());
ActorStruckMessagePolicy.CleanStruckMsg(empty);
Check(empty.Events.SequenceEqual(new[] { "lock", "unlock" }), "empty cleanup retains lock/finally ordering");
Console.WriteLine("Actor struck-message coalescing, cleanup and state-flag checks passed.");

sealed class ReleaseFailure : Exception;

sealed class QueueAdapter(IEnumerable<ActorStruckQueueRecord> messages) : IActorStruckMessageQueue
{
    private bool locked;
    public List<ActorStruckQueueRecord> Items { get; } = messages.ToList();
    public List<string> Events { get; } = new();
    public bool FailRelease { get; init; }
    public int Count { get { CheckLocked(); return Items.Count; } }
    public ActorStruckQueueRecord GetAt(int index) { CheckLocked(); return Items[index]; }
    public void Lock() { if (locked) throw new InvalidOperationException("nested lock"); locked = true; Events.Add("lock"); }
    public void Unlock() { CheckLocked(); locked = false; Events.Add("unlock"); }
    public void ReleaseRecord(ActorStruckQueueRecord message) { CheckLocked(); Events.Add("release:" + message.Text); if (FailRelease) throw new ReleaseFailure(); }
    public void DeleteAt(int index) { CheckLocked(); Events.Add($"delete:{index}:{Items[index].Text}"); Items.RemoveAt(index); }
    public void Append(ActorStruckQueueRecord message) { CheckLocked(); Events.Add("append:" + message.Text); Items.Add(message); }
    private void CheckLocked() { if (!locked) throw new InvalidOperationException("queue accessed without Lock"); }
}
