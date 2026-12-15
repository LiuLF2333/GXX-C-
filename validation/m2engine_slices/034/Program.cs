using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

int[,] map =
{
    { 60, 62, 61 },
    { 62, 65, 64 },
    { 61, 64, 63 }
};

for (int master = 0; master < 3; master++)
for (int hero = 0; hero < 3; hero++)
    Check(HeroGroupMagicLookup.GetGroupMagicId(master, hero) == map[master, hero],
        $"job mapping ({master},{hero})");

Check(HeroGroupMagicLookup.GetGroupMagicId(null, 0) == 0, "missing master default id");
Check(HeroGroupMagicLookup.GetGroupMagicId(3, 0) == 0, "unsupported master default id");
Check(HeroGroupMagicLookup.GetGroupMagicId(0, 3) == 0, "unsupported hero default id");
Check(HeroGroupMagicLookup.GetGroupMagicId(-1, 1) == 0, "negative job default id");

var slots = Enumerable.Range(0, 66).Select(i => (object?)new Magic(i)).ToArray();
var table = new Table(slots);
var found = HeroGroupMagicLookup.FindGroupMagic(1, 2, table);
Check(found.MagicId == 64, "lookup emits selected group magic index");
Check(ReferenceEquals(found.UserMagic, slots[64]), "lookup returns the object at mapped index");
Check(table.Requested.SequenceEqual(new[] { 64 }), "find does one direct indexed lookup");

var missingTable = new Table(slots.Take(64).ToArray());
var missing = HeroGroupMagicLookup.FindGroupMagic(1, 2, missingTable);
Check(missing.MagicId == 64 && missing.UserMagic is null, "out-of-range index returns missing result");
Check(missingTable.Requested.Count == 0, "out-of-range lookup avoids array access");

var zeroSlot = new Magic(800);
var oneSlotTable = new Table(new object?[] { zeroSlot });
var noMaster = HeroGroupMagicLookup.FindGroupMagic(null, 2, oneSlotTable);
Check(noMaster.MagicId == 0 && ReferenceEquals(noMaster.UserMagic, zeroSlot), "no owner returns id zero then index-zero magic");
Check(oneSlotTable.Requested.SequenceEqual(new[] { 0 }), "no owner preserves FindMagic(0) step");
var emptyTable = new Table(Array.Empty<object?>());
var noMasterEmpty = HeroGroupMagicLookup.FindGroupMagic(null, 2, emptyTable);
Check(noMasterEmpty.MagicId == 0 && noMasterEmpty.UserMagic is null && emptyTable.Requested.Count == 0,
    "empty table makes no index-zero access");

// Several distinct job pairs intentionally share an ID. A duplicated magic
// object elsewhere in the table does not affect direct array-index selection.
Check(map[0, 1] == map[1, 0] && map[0, 2] == map[2, 0] && map[1, 2] == map[2, 1],
    "symmetric job pairs map to duplicate group IDs");
var duplicateMagic = new Magic(62);
var duplicateSlots = new object?[66];
duplicateSlots[1] = duplicateMagic;
duplicateSlots[62] = new Magic(999);
var duplicateLookup = HeroGroupMagicLookup.FindGroupMagic(0, 1, new Table(duplicateSlots));
Check(duplicateLookup.MagicId == 62 && ReferenceEquals(duplicateLookup.UserMagic, duplicateSlots[62]),
    "magic table identity comes from index 62, not another record with matching ID");

Console.WriteLine("Hero group magic lookup checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed record Magic(int Id);

sealed class Table(object?[] entries) : IHeroUserMagicTable
{
    private readonly object?[] _entries = entries;
    public List<int> Requested { get; } = new();
    public int Count => _entries.Length;
    public object? GetAt(int index)
    {
        Requested.Add(index);
        return _entries[index];
    }
}
