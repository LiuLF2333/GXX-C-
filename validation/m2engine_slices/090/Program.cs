using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new DealHost { TickCount = 456 };
var player = new DealCurrencyState
{
    CharacterName = "requester",
    IsDealing = true,
    Gold = 70,
    EscrowGold = 15,
    DealAccepted = true,
    CurrentHp = 7,
    MaximumHp = 88,
    LastDealTick = 3
};
object item = new();
player.EscrowItems.Add(item);

bool dispatchResult = true;
DealCancelAuxPolicy.ClientDealCancelRequest(new object(), ref dispatchResult, player, host);
Check(dispatchResult, "inbound handler leaves caller's dispatch result unchanged");
Check(host.Events.SequenceEqual(new[] { "cancel:requester", "hint:requester" }),
    "active inbound request delegates only the source cancellation message and hint");
Check(!player.IsDealing && player.DealPartner is null && !player.DealAccepted,
    "active deal state is canceled and acceptance cleared");
Check(player.InventoryItems.Single() == item && player.EscrowItems.Count == 0,
    "escrow item reference returned through existing cancellation transition");
Check(player.Gold == 85 && player.EscrowGold == 0 && player.LastDealTick == 456,
    "escrow gold and cancel tick are handled by existing transition");
Check(player.CurrentHp == 7 && player.MaximumHp == 88,
    "client cancel request does not perform DealCancelA HP restoration");

// The ProcessMsg parameter is ignored and the dispatch flag remains unchanged for both
// initial values. An inactive player's request is a strict no-op, including escrow.
host.Events.Clear();
var inactive = new DealCurrencyState
{
    CharacterName = "inactive",
    IsDealing = false,
    Gold = 4,
    EscrowGold = 9,
    CurrentHp = 2,
    MaximumHp = 100
};
object pendingEscrowItem = new();
inactive.EscrowItems.Add(pendingEscrowItem);
dispatchResult = false;
DealCancelAuxPolicy.ClientDealCancelRequest(null, ref dispatchResult, inactive, host);
Check(!dispatchResult && host.Events.Count == 0,
    "inactive inbound request sends no notifications and leaves false dispatch result unchanged");
Check(inactive.EscrowGold == 9 && inactive.EscrowItems.Single() == pendingEscrowItem && inactive.Gold == 4,
    "inactive request leaves existing escrow untouched");
Check(inactive.CurrentHp == 2, "client cancel request does not heal inactive player");

Console.WriteLine("Deal cancel auxiliary policy checks passed.");

sealed class DealHost : IDealCurrencyTransitionHost
{
    public uint TickCount { get; init; }
    public List<string> Events { get; } = [];
    public void SendDealCancel(DealCurrencyState player) => Events.Add($"cancel:{player.CharacterName}");
    public void ShowDealCanceledHint(DealCurrencyState player) => Events.Add($"hint:{player.CharacterName}");
    public void QueueCurrencyUpdate(DealCurrencyState player, DealCurrencyUpdate update) =>
        Events.Add($"currency:{player.CharacterName}:{update}");
}
