using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

// General equipped items always omit hands (1/2) unless nWhere=-1 requests total weight.
var lookup = new TableLookup(new Dictionary<int, int?> { [10] = 2, [11] = 100, [12] = 200, [13] = 5, [14] = 7, [15] = 11 });
int result = HeroEquippedWeightPolicy.GetUserItemWeight(0,
    [10, 11, 12], [13, 14], [15], 20, 25, 30, 41, lookup);
Check(result == 23, "general slots omit hand slots while jewelry and bless slots remain included");
Check(lookup.Calls.SequenceEqual([13, 14, 15]), "hand slots are omitted and remaining arrays preserve order");

lookup = new TableLookup(new Dictionary<int, int?> { [1] = 3, [2] = 9, [3] = 20, [4] = 30, [5] = 40 });
result = HeroEquippedWeightPolicy.GetUserItemWeight(20,
    [1, 2, 3], [4, 5], [], 20, 21, 30, 41, lookup);
Check(result == 73, "jewelry bounds are checked against array indexes exactly as in Delphi");
Check(lookup.Calls.SequenceEqual([1, 4, 5]), "hand-slot exclusions occur first while jewelry lookup order stays intact");

lookup = new TableLookup(new Dictionary<int, int?> { [1] = 1, [2] = 1, [3] = 4, [4] = 65530, [5] = 12 });
result = HeroEquippedWeightPolicy.GetUserItemWeight(-1, [1, 2, 3], [4], [5], 20, 25, 30, 41, lookup);
Check(result == 65535, "all-items query includes hand slots and caps accumulated jewelry and bless weight to Word max");
Check(lookup.Calls.SequenceEqual([1, 2, 3, 4, 5]), "all-items query preserves array order");

lookup = new TableLookup(new Dictionary<int, int?> { [1] = 8, [2] = null, [3] = 6, [4] = 4 });
result = HeroEquippedWeightPolicy.GetUserItemWeight(2, [1, 2, 3], [4], [], 20, 25, 30, 41, lookup);
Check(result == 12, "missing standard item contributes nothing and excluded use slot is skipped");
Check(lookup.Calls.SequenceEqual([1, 2, 4]), "nil standard result does not interrupt later lookup");

Console.WriteLine("Hero equipped weight checks passed.");

sealed class TableLookup(Dictionary<int, int?> weights) : IHeroEquippedItemWeightLookup
{
    public List<int> Calls { get; } = [];
    public int? GetStandardItemWeight(int itemIndex)
    {
        Calls.Add(itemIndex);
        return weights.TryGetValue(itemIndex, out int? weight) ? weight : null;
    }
}








