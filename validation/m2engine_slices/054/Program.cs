using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Need(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
}

IReadOnlyList<MerchantRefillItem?> firstMatch = new MerchantRefillItem?[]
{
    new MerchantRefillItem(42), new MerchantRefillItem(7)
};
IReadOnlyList<MerchantRefillItem?> laterMatch = new MerchantRefillItem?[]
{
    new MerchantRefillItem(42)
};
IReadOnlyList<MerchantRefillItem?>?[] goods =
[
    null,
    Array.Empty<MerchantRefillItem?>(),
    new MerchantRefillItem?[] { new MerchantRefillItem(9) },
    firstMatch,
    laterMatch
];

Need(MerchantGuardPolicy.GetRefillList(0, goods) is null, "zero item index returns nil before scanning");
Need(MerchantGuardPolicy.GetRefillList(-1, goods) is null, "negative item index returns nil before scanning");
Need(MerchantGuardPolicy.GetRefillList(42, null) is null, "nil goods list returns nil");
Need(MerchantGuardPolicy.GetRefillList(404, goods) is null, "no first-entry match returns nil");
Need(ReferenceEquals(MerchantGuardPolicy.GetRefillList(42, goods), firstMatch),
    "first non-empty matching refill-list instance is returned");
Need(ReferenceEquals(MerchantGuardPolicy.GetRefillList(9, goods), goods[2]),
    "matching first entry is returned even when later entries differ");

var nilFirstItemGoods = new IReadOnlyList<MerchantRefillItem?>?[]
{
    new MerchantRefillItem?[] { null }
};
try
{
    _ = MerchantGuardPolicy.GetRefillList(42, nilFirstItemGoods);
    throw new InvalidOperationException("A null first item should fault like the unchecked Delphi pointer dereference.");
}
catch (NullReferenceException)
{
    // Expected: source dereferences Items[0] without testing the pointer.
}

Console.WriteLine("Merchant GetRefillList compatibility checks passed.");
