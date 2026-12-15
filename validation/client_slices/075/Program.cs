using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var runtime = new FakeRuntime
{
    Actions = new Dictionary<ActorFrameActionKind, ActorFrameDescriptor>
    {
        [ActorFrameActionKind.Stand] = new(100, 4, 2, 80),
        [ActorFrameActionKind.Walk] = new(200, 6, 3, 70),
        [ActorFrameActionKind.Attack] = new(300, 5, 1, 60),
        [ActorFrameActionKind.Struck] = new(400, 3, 2, 999),
        [ActorFrameActionKind.Die] = new(500, 4, 1, 100),
        [ActorFrameActionKind.Death] = new(600, 8, 99, 110)
    },
    StruckFrameTime = 47
};

Check(Try(ActorFramePolicy.Turn, 2, new(112, 115, 80), ActorFrameActionKind.Stand), "turn selects directional stand");
Check(Try(ActorFramePolicy.Rush, 7, new(263, 268, 70), ActorFrameActionKind.Walk), "rush selects walk table");
Check(Try(ActorFramePolicy.Backstep, 1, new(209, 214, 70), ActorFrameActionKind.Walk), "backstep selects walk table");
Check(Try(ActorFramePolicy.LightingEx, 3, new(318, 322, 60), ActorFrameActionKind.Attack), "lighting selects attack table");
Check(Try(ActorFramePolicy.Struck, 4, new(420, 422, 47), ActorFrameActionKind.Struck), "struck uses actor struck interval, not table time");
Check(Try(ActorFramePolicy.Death, 2, new(513, 513, 100), ActorFrameActionKind.Die), "death holds the final directional die frame");
Check(Try(ActorFramePolicy.NowDeath, 2, new(510, 513, 100), ActorFrameActionKind.Die), "now-death plays the full directional die range");
Check(Try(ActorFramePolicy.Skeleton, 4, new(604, 611, 110), ActorFrameActionKind.Death), "skeleton uses start plus direction without stride");

int callsBeforeInvalid = runtime.RequestedKinds.Count;
Check(!ActorFramePolicy.TryResolve(9999, 3, runtime, out var invalid), "unknown action must be rejected");
Check(invalid == default && runtime.RequestedKinds.Count == callsBeforeInvalid, "unknown action must not query runtime or produce bounds");
Check(!ActorFramePolicy.TryResolve(0, 3, runtime, out _), "ordinary source switch leaves idle action unresolved");

Check(!ActorFramePolicy.IsFrameIntervalElapsed(110, 100, 10), "equal interval does not advance: source comparison is >");
Check(ActorFramePolicy.IsFrameIntervalElapsed(111, 100, 10), "one tick beyond interval advances");
Check(ActorFramePolicy.IsFrameIntervalElapsed(5, uint.MaxValue - 4, 9), "DWORD wraparound subtraction is preserved");
Check(!ActorFramePolicy.IsFrameIntervalElapsed(4, uint.MaxValue - 4, 9), "wraparound equality remains strict");
Check(new ActorFrameInterval(7, 9, 1).Contains(7) && new ActorFrameInterval(7, 9, 1).Contains(9), "bounds are inclusive");
Check(!new ActorFrameInterval(7, 9, 1).Contains(10), "frame beyond end is out of bounds");
var zeroFrameRuntime = new FakeRuntime
{
    Actions = new Dictionary<ActorFrameActionKind, ActorFrameDescriptor>
    {
        [ActorFrameActionKind.Stand] = new(77, 0, 2, 80)
    }
};
Check(ActorFramePolicy.TryResolve(ActorFramePolicy.Turn, 1, zeroFrameRuntime, out var zeroFrame),
    "zero-frame descriptor is still selected by CalcActorFrame");
Check(zeroFrame == new ActorFrameInterval(79, 78, 80), "zero-frame descriptor retains source empty interval bounds");

Console.WriteLine("Client actor slice 075 checks passed.");

bool Try(int actionId, int direction, ActorFrameInterval expected, ActorFrameActionKind expectedKind)
{
    Check(ActorFramePolicy.TryResolve(actionId, direction, runtime, out var actual), $"action {actionId} should resolve");
    Check(actual == expected, $"action {actionId}: expected {expected}, got {actual}");
    Check(runtime.RequestedKinds[^1] == expectedKind, $"action {actionId} requested wrong descriptor");
    return true;
}

sealed class FakeRuntime : IActorFrameActionRuntime
{
    public required IReadOnlyDictionary<ActorFrameActionKind, ActorFrameDescriptor> Actions { get; init; }
    public uint StruckFrameTime { get; init; }
    public List<ActorFrameActionKind> RequestedKinds { get; } = new();
    public ActorFrameDescriptor GetAction(ActorFrameActionKind kind)
    {
        RequestedKinds.Add(kind);
        return Actions[kind];
    }
}
