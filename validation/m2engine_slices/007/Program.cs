using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool value, string label)
{
    if (!value) throw new InvalidOperationException($"Validation failed: {label}");
}

var data = new FakePermissionData(
    new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        ["Potion"] = 40,
        ["Armor"] = 12,
        ["BagGem"] = 91,
        ["BadItem"] = -1
    },
    new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase)
    {
        ["FireWall"] = 17,
        ["Heal"] = 3
    });

var policy = EnvironmentPermissionPolicy.FromMapRules(new EnvironmentPermissionRules(
    RestrictStdItems: true,
    RestrictedStdItemsText: "  Potion|Armor\\Missing/BadItem,,Armor  ",
    DropToBagItemsText: " BagGem,Missing | Potion ",
    RestrictMagics: true,
    RestrictedMagicsText: "FireWall|Missing\\Heal,FireWall"), data);

Check(policy.BlockedStandardItemIds.SequenceEqual(new[] { 12, 12, 40 }), "resolve only valid item IDs, preserve duplicates, then sort");
Check(policy.DropToBagItemIds.SequenceEqual(new[] { 40, 91 }), "bag allow list resolves independently and sorts");
Check(policy.BlockedMagicIds.SequenceEqual(new[] { 3, 17, 17 }), "magic IDs resolve, preserve duplicates, and sort");

Check(!policy.AllowStdItems(12) && !policy.AllowStdItems(40), "listed standard items denied by binary search");
Check(policy.AllowStdItems(13) && policy.AllowStdItems(-1) && policy.AllowStdItems(int.MaxValue), "unlisted and missing IDs remain allowed");
Check(policy.AllowDropToBagItem(40) && policy.AllowDropToBagItem(91), "explicitly listed bag items allowed");
Check(!policy.AllowDropToBagItem(12) && !policy.AllowDropToBagItem(-1), "unlisted and missing bag item denied");
Check(!policy.AllowMagics(3) && !policy.AllowMagics(17), "listed magics denied");
Check(policy.AllowMagics(4) && policy.AllowMagics(-1) && policy.AllowMagics(ushort.MaxValue), "unlisted and missing magic IDs remain allowed");

var noRestrictions = EnvironmentPermissionPolicy.FromMapRules(new EnvironmentPermissionRules(
    RestrictStdItems: false,
    RestrictedStdItemsText: "Potion|Armor",
    DropToBagItemsText: "",
    RestrictMagics: false,
    RestrictedMagicsText: "FireWall"), data);
Check(noRestrictions.BlockedStandardItemIds.Count == 0 && noRestrictions.BlockedMagicIds.Count == 0,
    "disabled deny policies skip name lookup and do not materialize lists");
Check(noRestrictions.AllowStdItems(12) && noRestrictions.AllowMagics(17), "disabled deny policies override listed text");
Check(!noRestrictions.AllowDropToBagItem(40), "empty bag list still denies");
Check(data.ItemLookupCalls == 8 && data.MagicLookupCalls == 4, "lookup order and conditional resolution count");

Console.WriteLine("Environment permission policy checks passed.");

sealed class FakePermissionData(
    IReadOnlyDictionary<string, int> items,
    IReadOnlyDictionary<string, ushort> magics) : IEnvironmentPermissionData
{
    public int ItemLookupCalls { get; private set; }
    public int MagicLookupCalls { get; private set; }

    public bool TryResolveStandardItemIndex(string name, out int itemIndex)
    {
        ItemLookupCalls++;
        return items.TryGetValue(name, out itemIndex);
    }

    public bool TryResolveMagicId(string name, out ushort magicId)
    {
        MagicLookupCalls++;
        return magics.TryGetValue(name, out magicId);
    }
}
