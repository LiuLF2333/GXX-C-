using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

var gate = new Gate();
var queue = new RecordingQueue();
queue.Seed(600, 10, 500, 117, 31, 801, 807, 600);
gate.Events = queue.Events;

// This is a self UpdateMsg: purge all action IDs (inclusive endpoints), struck, and
// matching IDs, while leaving unrelated messages. Deletes occur from high to low,
// then the queue unlocks and SendMsg appends the fresh replacement under a new lock.
var accepted = ActorMessageQueuePolicy.Update(
    queue, isSelfActor: true, requestedIdent: 600, x: 20, y: 21, directionOrMagicId: 3,
    feature: 0x1234, state: 0x1_0000_0002, text: "new", sound: 7,
    isScreenSync: false, updateGate: gate);
Check(accepted, "self update accepted");
Check(gate.Calls.SequenceEqual(new (ushort Ident, int Direction)[] { (600, 3) }), "self update consults gate before lock");
Check(queue.Messages.Select(x => x.Ident).SequenceEqual(new ushort[] { 500, 801, 807, 600 }), "self purge and append result");
Check(queue.Events.SequenceEqual(new[] {
    "gate", "lock", "delete:7", "delete:4", "delete:3", "delete:1", "delete:0", "unlock",
    "lock", "append:600", "unlock"
}), "reverse deletion, unlock, append ordering");
Check(queue.Messages[^1] == new ActorQueueMessage(600, 20, 21, 3, 0x1234, 0x1_0000_0002, "new", 7), "replacement payload");

// Non-self actors only coalesce the same identifier; action and struck messages remain.
queue = new RecordingQueue();
queue.Seed(10, 31, 200, 200);
gate = new Gate();
gate.Events = queue.Events;
accepted = ActorMessageQueuePolicy.Update(
    queue, isSelfActor: false, requestedIdent: 200, x: 4, y: 5, directionOrMagicId: 6,
    feature: 1, state: -1, text: "npc", sound: 0,
    isScreenSync: false, updateGate: gate);
Check(accepted && gate.Calls.Count == 0, "non-self actor skips local send gate");
Check(queue.Messages.Select(x => x.Ident).SequenceEqual(new ushort[] { 10, 31, 200 }), "non-self only replaces requested identifier");

// Gate rejection is a true no-op. Screen sync skips this local speed gate.
queue = new RecordingQueue();
queue.Seed(10, 44);
gate = new Gate { Allow = false };
gate.Events = queue.Events;
accepted = ActorMessageQueuePolicy.Update(
    queue, isSelfActor: true, requestedIdent: 20, x: 0, y: 0, directionOrMagicId: 8,
    feature: 2, state: 3, text: string.Empty, sound: 0,
    isScreenSync: false, updateGate: gate);
Check(!accepted && queue.Events.SequenceEqual(new[] { "gate" }) && queue.Messages.Select(x => x.Ident).SequenceEqual(new ushort[] { 10, 44 }), "rejected update leaves queue untouched");
queue.Events.Clear();
gate = new Gate { Allow = false };
gate.Events = queue.Events;
accepted = ActorMessageQueuePolicy.Update(
    queue, isSelfActor: true, requestedIdent: 20, x: 0, y: 0, directionOrMagicId: 8,
    feature: 2, state: 3, text: string.Empty, sound: 0,
    isScreenSync: true, updateGate: gate);
Check(accepted && gate.Calls.Count == 0, "screen sync bypasses send gate");

// Delphi Word IDs are unsigned and inclusive. Narrowing an integer call argument wraps
// exactly at 16 bits; the wrapped value participates in the same action-range predicate.
Check(ActorMessageQueuePolicy.IsActionIdentifier(10), "action minimum inclusive");
Check(ActorMessageQueuePolicy.IsActionIdentifier(117), "action maximum inclusive");
Check(!ActorMessageQueuePolicy.IsActionIdentifier(9) && !ActorMessageQueuePolicy.IsActionIdentifier(118), "action range outside bounds");
Check(ActorMessageQueuePolicy.ToWord(65_546) == 10, "Delphi Word identifier narrowing wraps");
Check(ActorMessageQueuePolicy.ToWord(65_535) == ushort.MaxValue, "Word maximum remains unsigned");
Check(ActorMessageQueuePolicy.ToWord(-1) == ushort.MaxValue, "negative integer narrowing wraps to Word max");

// SendMsg always appends duplicate IDs. CleanMsgs removes every other ID and keeps
// the two exceptional messages in their original queue order.
queue = new RecordingQueue();
ActorMessageQueuePolicy.Send(queue, new ActorQueueMessage(42, 1, 2, 3, 4, 5, "first", 6));
ActorMessageQueuePolicy.Send(queue, new ActorQueueMessage(42, 7, 8, 9, 10, 11, "second", 12));
Check(queue.Messages.Select(x => x.Text).SequenceEqual(new[] { "first", "second" }), "SendMsg appends rather than replaces");
queue = new RecordingQueue();
queue.Seed(801, 100, 807, 801, 200, 807);
ActorMessageQueuePolicy.CleanExceptSpaceMoveShows(queue);
Check(queue.Messages.Select(x => x.Ident).SequenceEqual(new ushort[] { 801, 807, 801, 807 }), "CleanMsgs preserves both space-move IDs and their order");
Check(queue.Events.SequenceEqual(new[] { "lock", "delete:4", "delete:1", "unlock" }), "clean deletes in descending index order");

Console.WriteLine("Client actor message queue policy checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class Gate : IActorMessageUpdateGate
{
    public bool Allow { get; init; } = true;
    public List<string>? Events { get; set; }
    public List<(ushort Ident, int Direction)> Calls { get; } = new();
    public bool IsSendAllowed(ushort ident, int directionOrMagicId)
    {
        Events?.Add("gate");
        Calls.Add((ident, directionOrMagicId));
        return Allow;
    }
}

sealed class RecordingQueue : IActorMessageQueue
{
    private readonly List<ActorQueueMessage> _messages = new();
    public IReadOnlyList<ActorQueueMessage> Messages => _messages;
    public List<string> Events { get; } = new();
    public int Count => _messages.Count;
    public ActorQueueMessage GetAt(int index) => _messages[index];
    public void Lock() => Events.Add("lock");
    public void Unlock() => Events.Add("unlock");
    public void DeleteAt(int index)
    {
        Events.Add($"delete:{index}");
        _messages.RemoveAt(index);
    }
    public void Append(ActorQueueMessage message)
    {
        Events.Add($"append:{message.Ident}");
        _messages.Add(message);
    }
    public void Seed(params ushort[] identifiers)
    {
        foreach (ushort identifier in identifiers)
            _messages.Add(new ActorQueueMessage(identifier, 0, 0, 0, 0, 0, identifier.ToString(), 0));
    }
}
