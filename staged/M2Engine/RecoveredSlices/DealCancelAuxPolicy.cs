namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// The exact adjacent client request handler from ObjPlayer.ClientDealCancel.
/// DealCancelA's HP restoration and the escrow/message lifecycle are implemented by
/// DealCurrencyTransitions; this slice preserves the request boundary semantics:
/// ignore the process-message payload, call DealCancel, and leave the caller-owned
/// dispatch result untouched. Client cancellation does not restore HP.
/// </summary>
public static class DealCancelAuxPolicy
{
    /// <summary>
    /// Equivalent to <c>ClientDealCancel(ProcessMsg, var boResult); begin DealCancel; end;</c>.
    /// Escrow return, partner cancellation, and cancel/hint callbacks are delegated to
    /// the existing DealCurrencyTransitions policy without duplicating those rules.
    /// </summary>
    public static void ClientDealCancelRequest(
        object? processMessage,
        ref bool dispatchResult,
        DealCurrencyState player,
        IDealCurrencyTransitionHost host)
    {
        _ = processMessage; // The Delphi handler does not inspect the message payload.
        DealCurrencyTransitions.DealCancel(player, host);
    }
}
