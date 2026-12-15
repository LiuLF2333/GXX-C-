using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

ushort[] slots = [0, 12, 0, 9, 0, 0, 44, 0];
Check(ItemFluteCountPolicy.GetNoFluteCount(0, slots) == 0, "zero count reads no slots");
Check(ItemFluteCountPolicy.GetItemStoneCount(0, slots) == 0, "zero count has no stones");
Check(ItemFluteCountPolicy.GetNoFluteCount(1, slots) == 1, "first empty slot counted");
Check(ItemFluteCountPolicy.GetItemStoneCount(1, slots) == 0, "first empty slot is not occupied");
Check(ItemFluteCountPolicy.GetNoFluteCount(4, slots) == 2, "count only active empty slots");
Check(ItemFluteCountPolicy.GetItemStoneCount(4, slots) == 2, "positive gem indexes count as occupied");
Check(ItemFluteCountPolicy.GetNoFluteCount(8, slots) == 5, "all eight fixed slots include five empty slots");
Check(ItemFluteCountPolicy.GetItemStoneCount(8, slots) == 3, "all eight fixed slots include three occupied slots");
Check(ItemFluteCountPolicy.GetNoFluteCount(255, slots) == 5, "byte count above fixed array bound inspects only eight slots");
Check(ItemFluteCountPolicy.GetItemStoneCount(255, slots) == 3, "oversized count cannot count nonexistent slots");
Check(ItemFluteCountPolicy.GetNoFluteCount(0, ReadOnlySpan<ushort>.Empty) == 0, "zero active prefix does not access backing span");

bool shortArrayThrowsAtFirstRead = false;
try
{
    _ = ItemFluteCountPolicy.GetItemStoneCount(1, ReadOnlySpan<ushort>.Empty);
}
catch (IndexOutOfRangeException)
{
    shortArrayThrowsAtFirstRead = true;
}
Check(shortArrayThrowsAtFirstRead, "truncated host data fails when source logic indexes the first active slot");

Console.WriteLine("M2Share item flute count checks passed.");

