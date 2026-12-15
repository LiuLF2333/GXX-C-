using GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var state = new SelGateSessionRecreateState
{
    KickFlag = true,
    ServerObject = 17,
    HandleLogin = 2,
    ClientTimeoutTick = 111,
    ClientConnectTick = 222,
    SessionId = 0x12345678,
    RandomKey = 0xA55A,
    ServerListIndex = 9
};

int tickReads = 0;
Wave9_057_SelGateSessionRecreatePolicy.ReCreate(state, () =>
{
    tickReads++;
    return 0xFFFF_FFF0;
});

Check(tickReads == 1, "Delphi reads GetTickCount once for the reset");
Check(!state.KickFlag && state.ServerObject == 0 && state.HandleLogin == 0,
    "SelGate clears only the three session flags/values in the first assignments");
Check(state.ClientTimeoutTick == 0xFFFF_FFF0 && state.ClientConnectTick == 0xFFFF_FFF0,
    "both timeout and connect ticks receive the same tick sample");
Check(state.SessionId == 0x12345678 && state.RandomKey == 0xA55A && state.ServerListIndex == 9,
    "SelGate ReCreate preserves unrelated session identity fields");

var order = new List<string>();
var orderedState = new OrderedState(order);
Wave9_057_SelGateSessionRecreatePolicy.ReCreate(orderedState, () =>
{
    order.Add("tick");
    return 42;
});
Check(order.SequenceEqual(new[] { "kick", "server-object", "handle-login", "tick", "timeout", "connect" }),
    "field update order follows Delphi source");

Console.WriteLine("Wave9/057 SelGate session recreate checks passed.");

sealed class OrderedState(List<string> order) : SelGateSessionRecreateState
{
    public override bool KickFlag { get => base.KickFlag; set { order.Add("kick"); base.KickFlag = value; } }
    public override int ServerObject { get => base.ServerObject; set { order.Add("server-object"); base.ServerObject = value; } }
    public override byte HandleLogin { get => base.HandleLogin; set { order.Add("handle-login"); base.HandleLogin = value; } }
    public override uint ClientTimeoutTick { get => base.ClientTimeoutTick; set { order.Add("timeout"); base.ClientTimeoutTick = value; } }
    public override uint ClientConnectTick { get => base.ClientConnectTick; set { order.Add("connect"); base.ClientConnectTick = value; } }
}
