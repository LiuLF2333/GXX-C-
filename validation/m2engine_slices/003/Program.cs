using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static class Program
{
    private sealed class Host : IDealCurrencyTransitionHost
    {
        public uint TickCount { get; set; }
        public int? CheckHpAtCancel { get; set; }
        public List<string> Events { get; } = new();

        public void SendDealCancel(DealCurrencyState player)
        {
            if (CheckHpAtCancel is int expected && player.CurrentHp != expected)
                throw new InvalidOperationException("HP was not restored before the cancel message.");
            Events.Add($"cancel:{player.CharacterName}:dealing={player.IsDealing}");
        }

        public void ShowDealCanceledHint(DealCurrencyState player) => Events.Add(
            $"hint:{player.CharacterName}:gold={player.Gold}:escrow={player.EscrowGold}:items={player.EscrowItems.Count}:accepted={player.DealAccepted}:partner={(player.DealPartner is null ? "null" : "set")}:tick={player.LastDealTick}");

        public void QueueCurrencyUpdate(DealCurrencyState player, DealCurrencyUpdate update) =>
            Events.Add($"currency:{player.CharacterName}:{update}");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Failed: " + message);
    }

    public static void Main()
    {
        var host = new Host { TickCount = 0xFFFF_FFF0 };
        var first = new DealCurrencyState
        {
            CharacterName = "first", IsDealing = true, Gold = 100, EscrowGold = 25,
            DealAccepted = true, LastDealTick = 1
        };
        var second = new DealCurrencyState
        {
            CharacterName = "second", IsDealing = true, Gold = 7, EscrowGold = 3,
            DealAccepted = true, LastDealTick = 2
        };
        first.DealPartner = second;
        second.DealPartner = first;
        object itemA = new(), itemB = new();
        first.EscrowItems.Add(itemA);
        second.EscrowItems.Add(itemB);

        Check(DealCurrencyTransitions.DealCancel(first, host), "active deal enters cancel body");
        Check(host.Events.SequenceEqual(new[]
        {
            "cancel:first:dealing=False",
            "cancel:second:dealing=False",
            "hint:second:gold=10:escrow=0:items=0:accepted=False:partner=null:tick=2",
            "hint:first:gold=125:escrow=0:items=0:accepted=False:partner=null:tick=1"
        }), "recursive cancel/message/hint ordering");
        Check(first.DealPartner is null && second.DealPartner is null, "both partner references cleared");
        Check(!first.IsDealing && !second.IsDealing, "both deal flags cleared before callbacks");
        Check(first.Gold == 125 && second.Gold == 10, "escrow gold returned");
        Check(first.EscrowGold == 0 && second.EscrowGold == 0, "escrow gold cleared");
        Check(first.EscrowItems.Count == 0 && second.EscrowItems.Count == 0, "escrow item lists cleared");
        Check(first.InventoryItems.Single() == itemA && second.InventoryItems.Single() == itemB, "item references returned to inventory");
        Check(!first.DealAccepted && !second.DealAccepted, "acceptance flags reset");
        Check(first.LastDealTick == host.TickCount && second.LastDealTick == host.TickCount, "tick updated after each hint");
        Check(host.Events.All(e => !e.StartsWith("currency:", StringComparison.Ordinal)), "cancel does not enqueue currency-change callbacks");

        // Inactive cancellation returns immediately and leaves pending escrow untouched.
        host.Events.Clear();
        var inactive = new DealCurrencyState { CharacterName = "inactive", IsDealing = false, Gold = 4, EscrowGold = 9, DealAccepted = true };
        object untouchedItem = new();
        inactive.EscrowItems.Add(untouchedItem);
        Check(!DealCurrencyTransitions.DealCancel(inactive, host), "inactive deal is no-op");
        Check(host.Events.Count == 0 && inactive.EscrowGold == 9 && inactive.EscrowItems.Single() == untouchedItem && inactive.DealAccepted,
            "inactive cancel leaves state and notifications untouched");

        // DealCancelA restores HP before the no-op guard in DealCancel.
        inactive.CurrentHp = 5;
        inactive.MaximumHp = 80;
        Check(!DealCurrencyTransitions.DealCancelA(inactive, host), "DealCancelA inherits inactive return value");
        Check(inactive.CurrentHp == 80 && host.Events.Count == 0, "DealCancelA restores HP even when inactive");

        // Independently recovered currency callbacks enqueue exactly one update
        // of the corresponding category and in call order.
        DealCurrencyTransitions.GoldChanged(inactive, host);
        DealCurrencyTransitions.GameGoldChanged(inactive, host);
        DealCurrencyTransitions.NewGamePointChanged(inactive, host);
        DealCurrencyTransitions.GameGloryChanged(inactive, host);
        Check(host.Events.SequenceEqual(new[]
        {
            "currency:inactive:GoldChanged",
            "currency:inactive:GameGoldChanged",
            "currency:inactive:GamePointChanged",
            "currency:inactive:GameGloryChanged"
        }), "currency callbacks enqueue one matching update each");

        // DealCancelA performs its HP restoration before the first cancel message.
        host.Events.Clear();
        var a = new DealCurrencyState { CharacterName = "a", IsDealing = true, CurrentHp = 1, MaximumHp = 20 };
        host.CheckHpAtCancel = 20;
        Check(DealCurrencyTransitions.DealCancelA(a, host), "active DealCancelA cancels");
        Check(a.CurrentHp == 20 && host.Events[0] == "cancel:a:dealing=False", "HP is full before cancel notification");

        Console.WriteLine("Deal/currency transition checks passed.");
    }
}
