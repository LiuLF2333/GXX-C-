using GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static Func<uint> Clock(params uint[] samples)
{
    int index = 0;
    return () => index < samples.Length
        ? samples[index++]
        : throw new InvalidOperationException("Unexpected GetTickCount read.");
}

static void Noop() { }

// A not-yet-due delayed close consumes a tick, then the timeout test and its
// timestamp assignment each obtain a fresh tick, preserving source order.
uint timestamp = 0;
var events = new List<string>();
Wave8_097_ProcMsgClockPolicy.RunSession(
    hasGameServer: true,
    hasUser: true,
    kickFlag: false,
    handleLogin: 1,
    delayClose: true,
    delayCloseTick: 100,
    clientTimeoutTick: ref timestamp,
    timeoutMilliseconds: 500,
    getTickCount: Clock(99, 601, 602),
    freeDelayedSocket: () => events.Add("free-delay"),
    sendTimeoutMessage: () => events.Add("send"),
    markKick: () => events.Add("kick"),
    blockUser: () => events.Add("block"),
    freeTimedOutSocket: () => events.Add("free-timeout"));
Check(timestamp == 602, "timeout assignment uses a fresh GetTickCount sample");
Check(events.SequenceEqual(["send", "kick", "block"]), "timeout callback order");

// The delay-close branch short-circuits the regular timeout check.
timestamp = 0;
events.Clear();
Wave8_097_ProcMsgClockPolicy.RunSession(
    true, true, false, 0, true, 100, ref timestamp, 0,
    Clock(100),
    () => events.Add("free-delay"),
    () => events.Add("send"),
    () => events.Add("kick"),
    () => events.Add("block"),
    () => events.Add("free-timeout"));
Check(events.SequenceEqual(["kick", "free-delay"]), "due delayed-close branch order and short circuit");

// Timeout checks are strict (>), and the kicked branch also reads again when
// storing the new tick before freeing the socket.
timestamp = 0;
events.Clear();
Wave8_097_ProcMsgClockPolicy.RunSession(
    true, true, true, 0, false, 0, ref timestamp, 500,
    Clock(500), Noop, Noop, Noop, Noop, () => events.Add("free-timeout"));
Check(events.Count == 0 && timestamp == 0, "timeout boundary is strict");

Wave8_097_ProcMsgClockPolicy.RunSession(
    true, true, true, 0, false, 0, ref timestamp, 500,
    Clock(501, 502), Noop, Noop, Noop, Noop, () => events.Add("free-timeout"));
Check(timestamp == 502 && events.SequenceEqual(["free-timeout"]), "kicked timeout fresh timestamp");

// A completed login handshake does not read the clock.
timestamp = 0;
Wave8_097_ProcMsgClockPolicy.RunSession(
    true, true, false, 3, true, 0, ref timestamp, 1,
    () => throw new InvalidOperationException("Clock must not be read."),
    Noop, Noop, Noop, Noop, Noop);

Console.WriteLine("PASS per-branch tick samples, callback order, strict timeout boundary, and early exits");
