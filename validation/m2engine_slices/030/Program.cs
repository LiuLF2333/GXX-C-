using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

TestExactSourceQuickSortOrdering();
TestAddDuplicatesAndBinaryFind();
TestFindOnUnsortedListRetainsBinarySearchPrecondition();
TestExplicitReentrantLockAndNoImplicitLocking();
TestAllocatorReleaseAndClearOrder();
TestInt32SubtractionOverflowSemantics();
Console.WriteLine("M2Engine slice 030 TSortItemList checks passed.");

static void TestExactSourceQuickSortOrdering()
{
    var samples = new List<int[]>
    {
        Array.Empty<int>(), new[] { 1 }, new[] { 3, 1, 2 }, new[] { 2, 1, 2, 1, 2, 1 }, new[] { 1, 1, 1, 1 },
        new[] { 3, 2, 2, 3, 2, 3 }, new[] { 2, 1, 2, 1 }, new[] { 5, -1, 0, 5, -1, int.MaxValue, int.MinValue }
    };
    var random = new Random(0x5130);
    for (var sample = 0; sample < 250; sample++)
    {
        var length = random.Next(0, 32);
        var values = new int[length];
        for (var i = 0; i < length; i++) values[i] = random.Next(-4, 5);
        samples.Add(values);
    }

    foreach (var sample in samples)
    {
        var list = new SortItemListPolicy();
        for (var i = 0; i < sample.Length; i++) list.Add(sample[i], $"#{i}");
        list.Sort();
        var actual = Enumerable.Range(0, list.Count)
            .Select(i => $"{list[i].ItemName}:{list[i].ItemIdx}").ToArray();
        var expected = SourceQuickSort(sample)
            .Select(pair => $"#{pair.index}:{pair.value}").ToArray();
        Check(actual.SequenceEqual(expected), $"source quicksort order for [{string.Join(',', sample)}]");
        if (sample.All(value => value >= -100 && value <= 100))
            Check(actual.Select(value => int.Parse(value.AsSpan(value.LastIndexOf(':') + 1)))
                .SequenceEqual(sample.OrderBy(value => value)), "non-overflow sorted item indexes are ascending");
    }
}

static void TestAddDuplicatesAndBinaryFind()
{
    var list = new SortItemListPolicy();
    list.Add(2, "first duplicate");
    list.Add(1, "one");
    list.Add(2, "second duplicate");
    list.Add(2, "third duplicate");
    Check(list.Count == 4, "Add retains duplicates");
    Check(list.SelectNames().SequenceEqual(["first duplicate", "one", "second duplicate", "third duplicate"]), "Add appends in insertion order");

    list.Sort();
    Check(ReferenceEquals(list.FindItem(1), list[0]), "binary find one after sort");
    Check(ReferenceEquals(list.FindItem(2), list[1]), "duplicate find returns midpoint hit rather than first/last duplicate");
    Check(list.FindItem(99) is null, "missing item returns null");
    Check(list.FindItem(int.MinValue) is null, "empty comparison branch returns null");

    list.Clear();
    Check(list.Count == 0 && list.FindItem(2) is null, "clear releases logical list");
}

static void TestFindOnUnsortedListRetainsBinarySearchPrecondition()
{
    var list = new SortItemListPolicy();
    list.Add(9, "nine");
    list.Add(1, "one");
    list.Add(5, "five");
    Check(list.FindItem(9) is null, "unsorted lookup follows binary search and may miss an existing item");
    list.Sort();
    Check(list.FindItem(1)?.ItemName == "one", "sorting restores lookup precondition");
}

static void TestExplicitReentrantLockAndNoImplicitLocking()
{
    var lockAdapter = new RecordingReentrantLock();
    var list = new SortItemListPolicy(lockAdapter: lockAdapter);
    list.Add(3, "three");
    list.Add(1, "one");
    list.Sort();
    _ = list.FindItem(1);
    Check(lockAdapter.EnterCalls == 0 && lockAdapter.ExitCalls == 0, "collection operations do not auto-lock");

    list.Lock();
    list.Lock();
    list.Add(2, "two");
    list.Unlock();
    Check(lockAdapter.Depth == 1, "critical section is reentrant after one unlock");
    list.Unlock();
    Check(lockAdapter.Depth == 0 && lockAdapter.EnterCalls == 2 && lockAdapter.ExitCalls == 2, "explicit Lock/Unlock forwards to adapter");
}

static void TestAllocatorReleaseAndClearOrder()
{
    var allocator = new RecordingAllocator();
    var list = new SortItemListPolicy(allocator);
    list.Add(4, "a");
    list.Add(4, "b");
    list.Clear();
    Check(allocator.Allocated.SequenceEqual(["4:a", "4:b"]), "allocator receives item identity/value");
    Check(allocator.Released.SequenceEqual(["4:a", "4:b"]), "Clear releases every duplicate in list order");
    Check(list.Count == 0, "Clear empties list after release");
    list.Dispose();
    Check(allocator.Released.Count == 2, "Dispose after Clear does not release twice");
}

static void TestInt32SubtractionOverflowSemantics()
{
    var values = new[] { int.MaxValue, 0, int.MinValue };
    var list = new SortItemListPolicy();
    for (var i = 0; i < values.Length; i++) list.Add(values[i], $"#{i}");
    list.Sort();
    var actual = Enumerable.Range(0, list.Count).Select(i => $"{list[i].ItemName}:{list[i].ItemIdx}").ToArray();
    var expected = SourceQuickSort(values).Select(pair => $"#{pair.index}:{pair.value}").ToArray();
    Check(actual.SequenceEqual(expected), "sort comparator wraps signed 32-bit subtraction like unchecked Delphi Integer arithmetic");
}

static List<(int value, int index)> SourceQuickSort(IReadOnlyList<int> input)
{
    var items = input.Select((value, index) => (value, index)).ToList();
    int Compare(int first, int second) => unchecked(items[first].value - items[second].value);
    void QuickSort(int left, int right)
    {
        int i;
        do
        {
            i = left;
            var j = right;
            var pivot = (left + right) >> 1;
            do
            {
                while (Compare(i, pivot) < 0) i++;
                while (Compare(j, pivot) > 0) j--;
                if (i <= j)
                {
                    (items[i], items[j]) = (items[j], items[i]);
                    if (pivot == i) pivot = j;
                    else if (pivot == j) pivot = i;
                    i++;
                    j--;
                }
            } while (i <= j);
            if (left < j) QuickSort(left, j);
            left = i;
        } while (i < right);
    }
    if (items.Count > 0) QuickSort(0, items.Count - 1);
    return items;
}

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"FAILED: {name}");
}

static class SortItemListTestExtensions
{
    public static IEnumerable<string> SelectNames(this SortItemListPolicy list)
    {
        for (var i = 0; i < list.Count; i++) yield return list[i].ItemName;
    }
}

sealed class RecordingAllocator : ISortItemAllocator
{
    public List<string> Allocated { get; } = [];
    public List<string> Released { get; } = [];
    public SortItem Allocate(int itemIdx, string itemName)
    {
        Allocated.Add($"{itemIdx}:{itemName}");
        return new SortItem(itemIdx, itemName);
    }
    public void Release(SortItem item) => Released.Add($"{item.ItemIdx}:{item.ItemName}");
}

sealed class RecordingReentrantLock : ISortItemLock
{
    private readonly object _gate = new();
    public int EnterCalls { get; private set; }
    public int ExitCalls { get; private set; }
    public int Depth { get; private set; }
    public void Enter()
    {
        Monitor.Enter(_gate);
        EnterCalls++;
        Depth++;
    }
    public void Exit()
    {
        ExitCalls++;
        Depth--;
        Monitor.Exit(_gate);
    }
}
