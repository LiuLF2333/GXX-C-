using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var lookup = new RecordingLookup();
Check(!MerchantItemPolicy.CheckItemType(null, 0), "null mode list rejects");
Check(!MerchantItemPolicy.CheckItemType(Array.Empty<int>(), 0), "empty mode list rejects");
Check(MerchantItemPolicy.CheckItemType([2, 4, 9], 4), "exact mode match");
Check(!MerchantItemPolicy.CheckItemType([2, 4, 9], 5), "nearby mode does not match");
Check(!MerchantItemPolicy.CheckItemType([2, 4, 9], -1), "negative mode does not match absent entry");

lookup.Items[10] = new MerchantStandardItem(4, 250);
var explicitPrices = new MerchantItemPrice?[] { null, new(10, 80), new(10, 99) };
MerchantPriceDecision explicitPrice = MerchantItemPolicy.ResolvePrice(10, explicitPrices, [4], lookup);
Check(explicitPrice == new MerchantPriceDecision(80, MerchantPriceSource.MerchantOverride), "first exact explicit override wins");
Check(lookup.Calls.Count == 0, "successful override avoids standard item lookup");

var negativeOverrideThenDuplicate = new MerchantItemPrice?[] { new(10, -5), new(10, 80) };
MerchantPriceDecision fallback = MerchantItemPolicy.ResolvePrice(10, negativeOverrideThenDuplicate, [4], lookup);
Check(fallback == new MerchantPriceDecision(250, MerchantPriceSource.StandardItem), "negative first match falls back, does not search later overrides");
Check(lookup.Calls.SequenceEqual([10]), "fallback lookup called once");

lookup.Calls.Clear();
MerchantPriceDecision ineligible = MerchantItemPolicy.ResolvePrice(10, null, [3, 5], lookup);
Check(ineligible == new MerchantPriceDecision(-1, MerchantPriceSource.Unavailable), "mode mismatch is unavailable");
Check(lookup.Calls.SequenceEqual([10]), "item facts are still looked up before mode filtering");

lookup.Calls.Clear();
MerchantPriceDecision missingItem = MerchantItemPolicy.ResolvePrice(404, null, [4], lookup);
Check(missingItem == new MerchantPriceDecision(-1, MerchantPriceSource.Unavailable), "missing standard item is unavailable");
Check(lookup.Calls.SequenceEqual([404]), "missing item lookup");

lookup.Calls.Clear();
lookup.Items[11] = new MerchantStandardItem(4, -7);
MerchantPriceDecision negativeStandard = MerchantItemPolicy.ResolvePrice(11, null, [4], lookup);
Check(negativeStandard == new MerchantPriceDecision(-7, MerchantPriceSource.StandardItem) && !negativeStandard.IsAvailable,
    "eligible standard item's negative price is returned verbatim");

lookup.Calls.Clear();
MerchantPriceDecision zeroOverride = MerchantItemPolicy.ResolvePrice(10, [new(10, 0)], null, lookup);
Check(zeroOverride == new MerchantPriceDecision(0, MerchantPriceSource.MerchantOverride), "zero override is valid and bypasses eligibility");

Console.WriteLine("MerchantItemPolicy checks passed.");

sealed class RecordingLookup : IMerchantStandardItemLookup
{
    public Dictionary<int, MerchantStandardItem> Items { get; } = [];
    public List<int> Calls { get; } = [];
    public MerchantStandardItem? FindStandardItem(int itemIndex)
    {
        Calls.Add(itemIndex);
        return Items.TryGetValue(itemIndex, out MerchantStandardItem value) ? value : null;
    }
}
