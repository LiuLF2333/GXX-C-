using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new RecordingMerchantHost();
host.Items[10] = new MerchantStandardItem(4, 100);
var prices = new List<MerchantItemPrice?> { null, new(11, 77) };

MerchantAuxPolicy.CheckItemPrice(10, prices, "merchant_script", "map_name", host);
Check(prices.SequenceEqual(new MerchantItemPrice?[] { null, new(11, 77), new(10, 110) }),
    "missing price appends standard price with 10 percent markup");
Check(host.LookupCalls.SequenceEqual(new[] { 10 }), "missing price performs exactly one standard item lookup");
Check(host.SaveCalls.SequenceEqual(new[] { "merchant_script-map_name" }), "new override persists after append using script-map key");
Check(host.Events.SequenceEqual(new[] { "lookup:10", "save:merchant_script-map_name" }), "lookup precedes append persistence");

// AddItemPrice is a separate source method: it always appends and its Word index narrows.
var directAddHost = new RecordingMerchantHost();
var directAdds = new List<MerchantItemPrice?> { new(1, 2) };
MerchantAuxPolicy.AddItemPrice(65_537, 12, directAdds, "script", "map", directAddHost);
Check(directAdds.SequenceEqual(new MerchantItemPrice?[] { new(1, 2), new(1, 12) }),
    "AddItemPrice keeps duplicates and narrows nIndex to Word");
Check(directAddHost.SaveCalls.SequenceEqual(new[] { "script-map" }), "AddItemPrice persists after append");
var wrapHost = new RecordingMerchantHost();
wrapHost.Items[int.MaxValue] = new MerchantStandardItem(0, int.MaxValue);
var wrappedPrice = new List<MerchantItemPrice?>();
MerchantAuxPolicy.CheckItemPrice(int.MaxValue, wrappedPrice, "s", "m", wrapHost);
Check(wrappedPrice.Single() == new MerchantItemPrice(unchecked((ushort)int.MaxValue),
    unchecked((int)(long)Math.Round(int.MaxValue * 1.1d, MidpointRounding.ToEven))),
    "CheckItemPrice preserves Delphi Word and Integer narrowing at large boundaries");

// A matching entry stops the scan even if it is negative; later matching entries are ignored.
host.Events.Clear();
host.LookupCalls.Clear();
host.SaveCalls.Clear();
prices = new List<MerchantItemPrice?> { null, new(10, -1), new(10, 500) };
MerchantAuxPolicy.CheckItemPrice(10, prices, "script", "map", host);
Check(prices.Count == 3, "existing matching price is not replaced or duplicated");
Check(host.LookupCalls.Count == 0 && host.SaveCalls.Count == 0 && host.Events.Count == 0,
    "existing match bypasses lookup and persistence regardless of price value");

// Missing standard data does nothing after lookup; null entries are skipped.
prices = new List<MerchantItemPrice?> { null };
host.Events.Clear();
host.LookupCalls.Clear();
host.SaveCalls.Clear();
MerchantAuxPolicy.CheckItemPrice(404, prices, "s", "m", host);
Check(prices.Count == 1 && host.LookupCalls.SequenceEqual(new[] { 404 }), "missing standard item leaves list untouched");
Check(host.SaveCalls.Count == 0 && host.Events.SequenceEqual(new[] { "lookup:404" }), "missing item is not persisted");

// Round follows the Delphi runtime's default ties-to-even mode for the projected 110% price.
host.Items[21] = new MerchantStandardItem(0, 15);
prices = new List<MerchantItemPrice?>();
MerchantAuxPolicy.CheckItemPrice(21, prices, null, null, host);
Check(prices.Single() == new MerchantItemPrice(21, 16), "110 percent uses ties-to-even rounding");
Check(host.SaveCalls.Last() == "-", "null script and map concatenate as empty strings around the separator");

host.Items[22] = new MerchantStandardItem(0, -5);
prices = new List<MerchantItemPrice?>();
MerchantAuxPolicy.CheckItemPrice(22, prices, "S", "M", host);
Check(prices.Single() == new MerchantItemPrice(22, -6), "negative standard price is not clamped");

var saveFailureHost = new RecordingMerchantHost { SaveException = new InvalidOperationException("save") };
saveFailureHost.Items[30] = new MerchantStandardItem(1, 50);
var appendedBeforeSaveFailure = new List<MerchantItemPrice?>();
Expect<InvalidOperationException>(() => MerchantAuxPolicy.CheckItemPrice(30, appendedBeforeSaveFailure, "S", "M", saveFailureHost),
    "save failure propagates");
Check(appendedBeforeSaveFailure.Single() == new MerchantItemPrice(30, 55), "record stays appended when persistence throws");
Check(saveFailureHost.Events.SequenceEqual(new[] { "lookup:30", "save:S-M" }), "save exception occurs after list mutation");

Check(MerchantAuxPolicy.GetSellItemPrice(0) == 0, "zero sell price");
Check(MerchantAuxPolicy.GetSellItemPrice(3) == 2, "1.5 rounds to even 2");
Check(MerchantAuxPolicy.GetSellItemPrice(5) == 2, "2.5 rounds to even 2");
Check(MerchantAuxPolicy.GetSellItemPrice(-3) == -2, "negative -1.5 rounds to even -2");
Check(MerchantAuxPolicy.GetSellItemPrice(int.MinValue) == int.MinValue / 2, "minimum integer halves without overflow");
Check(MerchantAuxPolicy.GetSellItemPrice(int.MaxValue) == 1_073_741_824, "maximum integer half uses ties-to-even");

Expect<ArgumentNullException>(() => MerchantAuxPolicy.CheckItemPrice(1, null!, "s", "m", host), "null price list rejected");
Expect<ArgumentNullException>(() => MerchantAuxPolicy.CheckItemPrice(1, [], "s", "m", null!), "null lookup/save host rejected");

Console.WriteLine("MerchantAuxPolicy checks passed.");

static void Expect<TException>(Action action, string message) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException($"Expected {typeof(TException).Name}: {message}");
}

sealed class RecordingMerchantHost : IMerchantAuxPolicyHost
{
    public Dictionary<int, MerchantStandardItem> Items { get; } = [];
    public List<int> LookupCalls { get; } = [];
    public List<string> SaveCalls { get; } = [];
    public List<string> Events { get; } = [];
    public Exception? SaveException { get; init; }

    public MerchantStandardItem? FindStandardItem(int itemIndex)
    {
        LookupCalls.Add(itemIndex);
        Events.Add($"lookup:{itemIndex}");
        return Items.TryGetValue(itemIndex, out MerchantStandardItem item) ? item : null;
    }

    public void SaveGoodPriceRecord(string merchantScriptMapKey)
    {
        SaveCalls.Add(merchantScriptMapKey);
        Events.Add($"save:{merchantScriptMapKey}");
        if (SaveException is not null) throw SaveException;
    }
}
