namespace GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

/// <summary>
/// The SelGate-specific fields touched by TSessionObj.ReCreate. This is kept
/// separate from LoginGate's richer session reset because the two Delphi units
/// do not reset the same state.
/// </summary>
public class SelGateSessionRecreateState
{
    public virtual bool KickFlag { get; set; }
    public virtual int ServerObject { get; set; }
    public virtual byte HandleLogin { get; set; }
    public virtual uint ClientTimeoutTick { get; set; }
    public virtual uint ClientConnectTick { get; set; }

    // Fields present on the shared LoginGate projection, but untouched by the
    // SelGate Delphi method. Callers may use these to ensure state is retained.
    public uint SessionId { get; set; }
    public ushort RandomKey { get; set; }
    public int ServerListIndex { get; set; }
}

/// <summary>Exact field reset and single GetTickCount sample from SelGate ClientSession.pas.</summary>
public static class Wave9_057_SelGateSessionRecreatePolicy
{
    public static void ReCreate(SelGateSessionRecreateState state, Func<uint> getTickCount)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(getTickCount);

        state.KickFlag = false;
        state.ServerObject = 0;
        state.HandleLogin = 0;
        state.ClientTimeoutTick = getTickCount();
        state.ClientConnectTick = state.ClientTimeoutTick;
    }
}
