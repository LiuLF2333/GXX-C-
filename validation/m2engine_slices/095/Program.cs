using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// Nil entries are skipped; the first matching non-nil price short-circuits.
var existingPrices = new List<MerchantStockPriceEntry?>
{
    null,
    new MerchantStockPriceEntry(7, 111),
    new MerchantStockPriceEntry(7, 999)
};
var unusedHost = new TestHost();
Check(MerchantStockPolicy.EnsureItemPrice(7, existingPrices, unusedHost) == MerchantStockPriceResult.ExistingOverride,
    "existing override returns without price lookup");
Check(existingPrices[1] == new MerchantStockPriceEntry(7, 111) && existingPrices[2] == new MerchantStockPriceEntry(7, 999),
    "existing list order and all matching values remain unchanged");
Check(unusedHost.LookupOrder.Count == 0 && unusedHost.SaveCount == 0, "existing entry performs no lookup or persistence");

// New price is appended after prior entries and persisted only after propagation into the list.
var newPrices = new List<MerchantStockPriceEntry?>
{
    new MerchantStockPriceEntry(12, 45), null
};
var source = new TestHost { StandardPrice = 101 };
source.OnSave = () => Check(newPrices[^1] == new MerchantStockPriceEntry(20, 111), "price is appended before persistence callback");
Check(MerchantStockPolicy.EnsureItemPrice(20, newPrices, source) == MerchantStockPriceResult.AddedMarkupPrice,
    "missing price is initialized from standard price");
Check(source.LookupOrder.SequenceEqual([20]), "standard price lookup uses requested item index");
Check(newPrices.Count == 3 && newPrices[0] == new MerchantStockPriceEntry(12, 45) && newPrices[1] is null &&
    newPrices[2] == new MerchantStockPriceEntry(20, 111), "new marked-up entry appends without disturbing order or nil slots");
Check(source.SaveCount == 1, "new entry persists exactly once");

// Delphi Round uses ties-to-even: 5 * 1.1 = 5.5 -> 6, 15 * 1.1 = 16.5 -> 16.
var roundingHost = new TestHost { StandardPrice = 5 };
var rounding = new List<MerchantStockPriceEntry?>();
MerchantStockPolicy.EnsureItemPrice(1, rounding, roundingHost);
Check(rounding.Single() == new MerchantStockPriceEntry(1, 6), "half value rounds to even when lower integer is odd");
roundingHost.StandardPrice = 15;
MerchantStockPolicy.EnsureItemPrice(2, rounding, roundingHost);
Check(rounding[^1] == new MerchantStockPriceEntry(2, 16), "half value rounds to even when lower integer is even");

// Missing/nil standard item leaves the list as-is and does not save.
var missingHost = new TestHost { StandardPrice = null };
var missingList = new List<MerchantStockPriceEntry?> { null, new MerchantStockPriceEntry(3, 88) };
var before = missingList.ToArray();
Check(MerchantStockPolicy.EnsureItemPrice(44, missingList, missingHost) == MerchantStockPriceResult.StandardItemMissing,
    "nil standard item reports missing");
Check(missingList.SequenceEqual(before) && missingHost.SaveCount == 0, "missing standard item leaves stock prices untouched and unsaved");

// EnsureItemPrice delegates to the shared CheckItemPrice algorithm while keeping
// its alternate host/list types. Check side effects against that single entry.
foreach (int index in new[] { 70, 71, 72 })
{
    var delegatedList = new List<MerchantStockPriceEntry?> { null, new(71, -1) };
    var commonList = new List<MerchantItemPrice?> { null, new(71, -1) };
    int? price = index == 72 ? null : 250;
    var delegatedHost = new TestHost { StandardPrice = price };
    var commonHost = new SharedHost { StandardPrice = price };
    MerchantStockPolicy.EnsureItemPrice(index, delegatedList, delegatedHost);
    MerchantAuxPolicy.CheckItemPrice(index, commonList, "", "", commonHost);
    Check(delegatedList.Select(p => p is null ? null : new MerchantItemPrice(p.ItemIndex, p.Price)).SequenceEqual(commonList),
        $"delegated and shared list states agree for item {index}");
    Check(delegatedHost.LookupOrder.SequenceEqual(commonHost.LookupOrder) && delegatedHost.SaveCount == commonHost.SaveCount,
        $"delegated and shared host effects agree for item {index}");
}

// The common algorithm appends before persistence, and an error is propagated
// through the facade without rolling back that source-side mutation.
var failureHost = new TestHost { StandardPrice = 50, OnSave = () => throw new InvalidOperationException("save failed") };
var failureList = new List<MerchantStockPriceEntry?>();
bool saveFailurePropagated = false;
try { MerchantStockPolicy.EnsureItemPrice(80, failureList, failureHost); }
catch (InvalidOperationException ex) { saveFailurePropagated = ex.Message == "save failed"; }
Check(saveFailurePropagated && failureList.Single() == new MerchantStockPriceEntry(80, 55),
    "save exception propagates with appended price left in the original list");

// Nil arguments are not silently replaced by invented engine state.
bool nullListRejected = false;
try { MerchantStockPolicy.EnsureItemPrice(1, null!, new TestHost()); }
catch (ArgumentNullException ex) { nullListRejected = ex.ParamName == "itemPrices"; }
Check(nullListRejected, "nil price-list boundary is explicit");
bool nullHostRejected = false;
try { MerchantStockPolicy.EnsureItemPrice(1, [], null!); }
catch (ArgumentNullException ex) { nullHostRejected = ex.ParamName == "host"; }
Check(nullHostRejected, "nil host boundary is explicit");

Console.WriteLine("MerchantStockPolicy CheckItemPrice checks passed.");

sealed class TestHost : IMerchantStockPriceHost
{
    public int? StandardPrice { get; set; }
    public int SaveCount { get; private set; }
    public List<int> LookupOrder { get; } = [];
    public Action? OnSave { get; set; }

    public int? GetStandardItemPrice(int itemIndex)
    {
        LookupOrder.Add(itemIndex);
        return StandardPrice;
    }

    public void SaveGoodPriceRecord()
    {
        SaveCount++;
        OnSave?.Invoke();
    }
}

sealed class SharedHost : IMerchantAuxPolicyHost
{
    public int? StandardPrice { get; set; }
    public int SaveCount { get; private set; }
    public List<int> LookupOrder { get; } = [];

    public MerchantStandardItem? FindStandardItem(int itemIndex)
    {
        LookupOrder.Add(itemIndex);
        return StandardPrice.HasValue ? new MerchantStandardItem(0, StandardPrice.Value) : null;
    }

    public void SaveGoodPriceRecord(string merchantScriptMapKey) => SaveCount++;
}
