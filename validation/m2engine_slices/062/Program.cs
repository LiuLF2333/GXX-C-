using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Need(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var first = new InventoryItem("Potion", 8);
var strongest = new InventoryItem("POTION", 20);
var tie = new InventoryItem("Potion", 20);
var next = new InventoryItem("Potion", 17);
var inventory = new FakeInventory(
    null,
    new InventoryItem("Unresolved", 100, Resolve: false),
    new InventoryItem("Potion Extra", 500),
    first,
    strongest,
    tie,
    next);

var result = QuestCheckItemLookupPolicy.Find(inventory, "pOtIoN");
Need(ReferenceEquals(result.Item, strongest), "returns the first matching item with maximum Dura; equal maxima keep earlier entry");
Need(result.Count == 4, "each exact-name inventory item contributes one, independent of stackability");
Need(result.DurabilityParameter == 65, "nParam sums matching Dura");
Need(result.MaximumDurability == 20, "nDura is the greatest matching Dura");
Need(inventory.Enumerated == 7 && inventory.StandardLookups == 6, "traverses every slot in order and skips null slots before standard-item lookup");

// A later higher-Dura entry replaces the result. With all Dura values zero the fallback
// chooses the first matching item because the source's strict greater-than check never fires.
var weaker = new InventoryItem("Gem", 2);
var stronger = new InventoryItem("Gem", 11);
var later = new InventoryItem("Gem", 9);
var durabilityResult = QuestCheckItemLookupPolicy.Find(new FakeInventory(weaker, stronger, later), "gem");
Need(ReferenceEquals(durabilityResult.Item, stronger), "greater Dura replaces the current selected item");
Need(durabilityResult.Count == 3 && durabilityResult.DurabilityParameter == 22 && durabilityResult.MaximumDurability == 11,
    "quantity, sum, and max outputs are independent");

var zeroFirst = new InventoryItem("Token", 0);
var zeroSecond = new InventoryItem("Token", 0);
var zeroResult = QuestCheckItemLookupPolicy.Find(new FakeInventory(zeroFirst, zeroSecond), "TOKEN");
Need(ReferenceEquals(zeroResult.Item, zeroFirst) && zeroResult.Count == 2 && zeroResult.DurabilityParameter == 0 && zeroResult.MaximumDurability == 0,
    "first matching item is returned when maximum Dura remains zero");

var noMatch = QuestCheckItemLookupPolicy.Find(new FakeInventory(null, new InventoryItem("Other", 50),
    new InventoryItem("MissingStd", 70, Resolve: false)), "Absent");
Need(noMatch.Item is null && noMatch.Count == 0 && noMatch.DurabilityParameter == 0 && noMatch.MaximumDurability == 0,
    "no match retains initialized nil/zero outputs");

// QuestItemMatchPolicy models the distinct Ex helper: stackability changes per-item Count
// there, while QuestCheckItem counts every matching bag entry as exactly one.
var stackEx = QuestItemMatchPolicy.GetContribution(new QuestItemSnapshot(1, "Potion", "", 0, 8, IsOverlappable: true));
Need(stackEx.Count == 9 && QuestCheckItemLookupPolicy.Find(new FakeInventory(first), "Potion").Count == 1,
    "live QuestCheckItem contract remains distinct from Ex stack-count contribution");

Console.WriteLine("QuestCheckItem live inventory lookup and output-selection checks passed.");

sealed record InventoryItem(string Name, ushort Dura, bool Resolve = true);

sealed class FakeInventory(params InventoryItem?[] items) : IQuestCheckItemInventory<InventoryItem>
{
    public int Enumerated { get; private set; }
    public int StandardLookups { get; private set; }

    public IEnumerable<InventoryItem?> EnumerateItemsInInventoryOrder()
    {
        foreach (var item in items)
        {
            Enumerated++;
            yield return item;
        }
    }

    public bool TryGetStandardItemName(InventoryItem userItem, out string standardItemName)
    {
        StandardLookups++;
        standardItemName = userItem.Name;
        return userItem.Resolve;
    }

    public ushort GetDurability(InventoryItem userItem) => userItem.Dura;
}
