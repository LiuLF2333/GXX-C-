using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

const ushort CmSoftClose = 0x1234;
const ushort CmWalk = 0x0020;

var events = new List<string>();
Assert(!MirClientLockPolicy.TryExpire(100, isLocked: false, unlockTick: 90,
    () => events.Add("unlock")), "unlocked context does not call UnLockUser");
Assert(!MirClientLockPolicy.TryExpire(99, isLocked: true, unlockTick: 100,
    () => events.Add("unlock")), "lock remains active before unlock tick");
Assert(events.Count == 0, "no callback before expiration");

Assert(MirClientLockPolicy.TryExpire(100, isLocked: true, unlockTick: 100,
    () => events.Add("clear-state/send-unlock/update-list")), "expiry uses inclusive >= boundary");
Assert(events.SequenceEqual(new[] { "clear-state/send-unlock/update-list" }), "expiry calls unlock path exactly once");

Assert(MirClientLockPolicy.ShouldDropClientPacket(isLocked: true, now: 99, unlockTick: 100,
    messageIdent: CmWalk, softCloseIdent: CmSoftClose), "locked packet before deadline is dropped");
Assert(MirClientLockPolicy.ShouldDropClientPacket(isLocked: true, now: 100, unlockTick: 100,
    messageIdent: CmWalk, softCloseIdent: CmSoftClose), "packet gate includes exact unlock tick");
Assert(!MirClientLockPolicy.ShouldDropClientPacket(isLocked: true, now: 100, unlockTick: 100,
    messageIdent: CmSoftClose, softCloseIdent: CmSoftClose), "soft-close packet is exempt at deadline");
Assert(!MirClientLockPolicy.ShouldDropClientPacket(isLocked: false, now: 99, unlockTick: 100,
    messageIdent: CmWalk, softCloseIdent: CmSoftClose), "unlocked context forwards packet");
Assert(!MirClientLockPolicy.ShouldDropClientPacket(isLocked: true, now: 101, unlockTick: 100,
    messageIdent: CmWalk, softCloseIdent: CmSoftClose), "packet after deadline is not dropped");

// The original code uses direct DWORD comparisons, not wrap-aware delta math.
Assert(!MirClientLockPolicy.TryExpire(3, isLocked: true, unlockTick: uint.MaxValue - 2,
    () => events.Add("wrapped-unlock")), "wrapped now remains numerically below a high unlock tick");
Assert(MirClientLockPolicy.TryExpire(uint.MaxValue - 1, isLocked: true, unlockTick: 2,
    () => events.Add("wrapped-unlock")), "high now expires against a low wrapped unlock tick");
Assert(events.Last() == "wrapped-unlock", "wrap edge invokes callback in expected branch");
Assert(MirClientLockPolicy.ShouldDropClientPacket(isLocked: true, now: 3, unlockTick: uint.MaxValue - 2,
    messageIdent: CmWalk, softCloseIdent: CmSoftClose), "direct <= comparison keeps lock through numeric wrap interval");

var callOrder = new List<string>();
bool locked = true;
bool expired = MirClientLockPolicy.TryExpire(500, locked, 500, () =>
{
    callOrder.Add("UnLockUser");
    locked = false;
});
bool packetDropped = MirClientLockPolicy.ShouldDropClientPacket(locked, 500, 500, CmWalk, CmSoftClose);
Assert(expired && !packetDropped, "expiry callback runs before later packet gating");
Assert(callOrder.SequenceEqual(new[] { "UnLockUser" }), "the expiry callback is the only expiry side effect");

var expectedException = new InvalidOperationException("unlock callback failed");
bool exceptionPropagated = false;
try
{
    MirClientLockPolicy.TryExpire(6, isLocked: true, unlockTick: 6, () => throw expectedException);
}
catch (InvalidOperationException error) when (ReferenceEquals(error, expectedException))
{
    exceptionPropagated = true;
}
Assert(exceptionPropagated, "UnLockUser callback exceptions propagate");

Console.WriteLine("RunGate lock policy checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
