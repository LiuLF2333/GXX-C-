namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Update-message categories raised by TPlayObject currency callbacks.</summary>
public enum DealCurrencyUpdate
{
    GoldChanged,
    GameGoldChanged,
    GamePointChanged,
    GameGloryChanged
}

/// <summary>
/// State required by the recovered deal-cancellation transition. The game owns
/// item objects; this slice only transfers the same references between escrow
/// and inventory, as GetBackDealItems does.
/// </summary>
public sealed class DealCurrencyState
{
    public string CharacterName { get; set; } = string.Empty;
    public bool IsDealing { get; set; }
    public DealCurrencyState? DealPartner { get; set; }
    public List<object> InventoryItems { get; } = new();
    public List<object> EscrowItems { get; } = new();
    public uint Gold { get; set; }
    public int EscrowGold { get; set; }
    public bool DealAccepted { get; set; }
    public int CurrentHp { get; set; }
    public int MaximumHp { get; set; }
    public uint LastDealTick { get; set; }
}

/// <summary>
/// Host boundary for the two network/message effects that remain owned by the
/// game runtime. These callbacks are synchronous and must run on the serialized
/// player/game thread, matching ObjPlayer's original message-queue call order.
/// </summary>
public interface IDealCurrencyTransitionHost
{
    uint TickCount { get; }
    void SendDealCancel(DealCurrencyState player);
    void ShowDealCanceledHint(DealCurrencyState player);
    void QueueCurrencyUpdate(DealCurrencyState player, DealCurrencyUpdate update);
}

/// <summary>
/// Behavior recovered from TPlayObject.DealCancel, DealCancelA, and the four
/// currency-changed callbacks. Deal cancellation deliberately does not call
/// GoldChanged when returning escrow: the source sends SM_DEALCANCEL and returns
/// escrow, with no RM_GOLDCHANGED enqueue in this routine.
/// </summary>
public static class DealCurrencyTransitions
{
    /// <summary>
    /// Cancels an active deal. The boolean result indicates whether the source
    /// DealCancel body ran; an already inactive player is a strict no-op.
    /// </summary>
    public static bool DealCancel(DealCurrencyState player, IDealCurrencyTransitionHost host)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(host);
        if (!player.IsDealing) return false;

        // Preserve source order: clear active flag before notifying/reentering.
        player.IsDealing = false;
        host.SendDealCancel(player);

        // The partner may point back at this player. Clearing our active flag
        // first makes the recursive callback terminate at its first re-entry.
        if (player.DealPartner is { } partner)
            DealCancel(partner, host);

        player.DealPartner = null;
        ReturnDealEscrow(player);
        host.ShowDealCanceledHint(player);
        player.LastDealTick = host.TickCount;
        return true;
    }

    /// <summary>
    /// Restores current HP from the writable/max HP field before attempting to
    /// cancel. HP restoration happens even when DealCancel itself is a no-op.
    /// </summary>
    public static bool DealCancelA(DealCurrencyState player, IDealCurrencyTransitionHost host)
    {
        ArgumentNullException.ThrowIfNull(player);
        player.CurrentHp = player.MaximumHp;
        return DealCancel(player, host);
    }

    public static void GoldChanged(DealCurrencyState player, IDealCurrencyTransitionHost host) =>
        QueueUpdate(player, host, DealCurrencyUpdate.GoldChanged);

    public static void GameGoldChanged(DealCurrencyState player, IDealCurrencyTransitionHost host) =>
        QueueUpdate(player, host, DealCurrencyUpdate.GameGoldChanged);

    public static void NewGamePointChanged(DealCurrencyState player, IDealCurrencyTransitionHost host) =>
        QueueUpdate(player, host, DealCurrencyUpdate.GamePointChanged);

    public static void GameGloryChanged(DealCurrencyState player, IDealCurrencyTransitionHost host) =>
        QueueUpdate(player, host, DealCurrencyUpdate.GameGloryChanged);

    private static void QueueUpdate(DealCurrencyState player, IDealCurrencyTransitionHost host, DealCurrencyUpdate update)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(host);
        host.QueueCurrencyUpdate(player, update);
    }

    private static void ReturnDealEscrow(DealCurrencyState player)
    {
        if (player.EscrowItems.Count > 0)
            player.InventoryItems.AddRange(player.EscrowItems);

        player.EscrowItems.Clear();
        player.Gold = unchecked(player.Gold + (uint)player.EscrowGold);
        player.EscrowGold = 0;
        player.DealAccepted = false;
    }
}
