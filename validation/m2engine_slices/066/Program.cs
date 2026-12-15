using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

TestExactSourceQuickSortAndTies();
TestDoPushedPrefixAndOrder();
TestRangeBoundariesAndTimerSideEffects();
Console.WriteLine("OK: custom monster target ordering, ties, push order, and boundaries verified.");

static void TestExactSourceQuickSortAndTies()
{
    var original = new[]
    {
        new FakeTarget("A", 11, 10), // distance 1
        new FakeTarget("B", 14, 10), // distance 4
        new FakeTarget("C", 10, 13), // distance 3
        new FakeTarget("D", 12, 12), // distance 4 (tie)
        new FakeTarget("E", 10, 11)  // distance 1 (tie)
    };
    var expected = SourceQuickSort(original, 10, 10).Select(t => t.Id).ToArray();
    var actual = original.ToList<ICustomMonsterPushTarget>();
    CustomMonsterTargetOrdering.QuickSort(actual, 0, actual.Count - 1, 10, 10);
    Check(actual.Select(t => ((FakeTarget)t).Id).SequenceEqual(expected), "the tie partition must match Delphi's pivot/swap algorithm exactly");
    Check(actual.Select(t => Manhattan((FakeTarget)t, 10, 10)).SequenceEqual(new[] { 4, 4, 3, 1, 1 }), "targets sort by descending Manhattan distance");

    // This source sort is intentionally unstable: equal-distance pairs are swapped.
    var equal = new[] { new FakeTarget("left", 11, 10), new FakeTarget("right", 9, 10) }.ToList<ICustomMonsterPushTarget>();
    CustomMonsterTargetOrdering.QuickSort(equal, 0, 1, 10, 10);
    Check(((FakeTarget)equal[0]).Id == "right" && ((FakeTarget)equal[1]).Id == "left", "equal comparator values retain source quicksort swap behavior, not stable order");

    CustomMonsterTargetOrdering.QuickSort(new List<ICustomMonsterPushTarget>(), 0, -1, 0, 0);
    var singleton = new List<ICustomMonsterPushTarget> { new FakeTarget("only", int.MaxValue, int.MinValue) };
    CustomMonsterTargetOrdering.QuickSort(singleton, 0, 0, 0, 0);
    Check(((FakeTarget)singleton[0]).Id == "only", "empty and singleton boundaries");

    bool badRangeRejected = false;
    try { CustomMonsterTargetOrdering.QuickSort(singleton, 0, 1, 0, 0); }
    catch (ArgumentOutOfRangeException) { badRangeRejected = true; }
    Check(badRangeRejected, "invalid explicit range is rejected");
}

static void TestDoPushedPrefixAndOrder()
{
    var far = new FakeTarget("far", 14, 10);
    var near = new FakeTarget("near", 11, 10);
    var high = new FakeTarget("too-high", 13, 10) { Level = 11 };
    var afterHigh = new FakeTarget("after-high", 15, 10);
    var current = new FakeTarget("current", 12, 12);
    var host = new FakeHost
    {
        X = 10,
        Y = 10,
        Level = 10,
        Range = 2,
        PushHigherLevel = false,
        TargetList = new ICustomMonsterPushTarget?[] { near, null, far, high, afterHigh },
        CurrentTarget = current
    };

    CustomMonsterTargetOrdering.DoPushed(host);
    // null entries are skipped; high target ends the source prefix, so afterHigh
    // is excluded. Eligible CurrentTarget is appended even though it is absent
    // from the source TargetList.
    var firstPass = SourceQuickSort(new[] { near, far, current }, 10, 10).Select(t => t.Id).ToArray();
    var expectedCalls = firstPass.Concat(firstPass).ToArray();
    var allTargets = new[] { near, far, high, afterHigh, current };
    var coordsById = allTargets.ToDictionary(t => (t.X, t.Y), t => t.Id);
    Check(host.DirectionCalls.Select(call => coordsById[(call.ToX, call.ToY)]).SequenceEqual(expectedCalls), "push sequence follows exact descending-distance sort for each range pass");
    Check(host.DirectionCalls.All(call => call.FromX == 10 && call.FromY == 10), "direction is calculated from monster's current position for each push");
    Check(allTargets.Where(t => t.Id is "near" or "far" or "current").All(t => t.Pushes.Count == 2 && t.Pushes.All(p => p.Step == 1)), "each selected target receives CharPushed(direction, 1) once per pass");
    Check(current.Pushes.All(p => p.Direction == 3) && far.Pushes.All(p => p.Direction == 3) && near.Pushes.All(p => p.Direction == 3),
        "each push receives the map-direction result calculated from the target's live coordinates");
    Check(high.Pushes.Count == 0 && afterHigh.Pushes.Count == 0, "disallowed higher-level target terminates candidate prefix");
    Check(host.HitTicks.SequenceEqual(new uint[] { 100 }), "hit tick reset after pushing");
    Check(host.WalkTicks.SequenceEqual(new uint[] { 101 }), "walk tick uses a separate GetTickCount call");
    Check(host.WalkDelays.SequenceEqual(new[] { 0 }), "walk delay reset");

    // High-level override bypasses level rejection. An ineligible current target
    // is still not appended when its stick/death/ghost flag disallows it.
    host = new FakeHost
    {
        X = 0, Y = 0, Level = 1, Range = 1, PushHigherLevel = true,
        TargetList = new ICustomMonsterPushTarget?[] { high },
        CurrentTarget = new FakeTarget("ghost-current", 5, 5) { Ghost = true }
    };
    CustomMonsterTargetOrdering.DoPushed(host);
    Check(host.DirectionCalls.Select(call => (call.ToX, call.ToY)).SequenceEqual(new[] { (high.X, high.Y) }) && high.Pushes.Count == 1,
        "PushHigherLevel allows candidate; ghost CurrentTarget is rejected");
}

static void TestRangeBoundariesAndTimerSideEffects()
{
    var target = new FakeTarget("target", 1, 0);
    var host = new FakeHost
    {
        X = 0, Y = 0, Level = 1, Range = 0, PushHigherLevel = true,
        TargetList = new ICustomMonsterPushTarget?[] { target }
    };
    CustomMonsterTargetOrdering.DoPushed(host);
    Check(host.DirectionCalls.Count == 0 && host.HitTicks.Count == 0 && host.WalkTicks.Count == 0 && host.WalkDelays.Count == 0,
        "zero range exits before list processing and timer resets");

    host.Range = -1;
    CustomMonsterTargetOrdering.DoPushed(host);
    Check(host.DirectionCalls.Count == 0, "negative range executes no Pascal 1..Range loop body");
    Check(host.HitTicks.SequenceEqual(new uint[] { 100 }) && host.WalkTicks.SequenceEqual(new uint[] { 101 }) && host.WalkDelays.SequenceEqual(new[] { 0 }),
        "negative nonzero range still reaches source timer resets");

    host.Range = 1;
    host.TargetList = Array.Empty<ICustomMonsterPushTarget?>();
    host.CurrentTarget = null;
    CustomMonsterTargetOrdering.DoPushed(host);
    Check(host.DirectionCalls.Count == 0 && host.HitTicks.Count == 2 && host.WalkTicks.Count == 2,
        "an empty push list still resets source timers for a nonzero range");

    host = new FakeHost
    {
        X = 0, Y = 0, Level = 1, Range = 2, PushHigherLevel = true,
        TargetList = new ICustomMonsterPushTarget?[] { target }
    };
    target.OnPush = (_, _) => host.X++;
    CustomMonsterTargetOrdering.DoPushed(host);
    Check(host.DirectionCalls.Select(c => (c.FromX, c.FromY)).SequenceEqual(new[] { (0, 0), (1, 0) }),
        "direction reads the monster's live coordinates before every push after side effects");
}

static int Manhattan(FakeTarget target, int originX, int originY) => Math.Abs(target.X - originX) + Math.Abs(target.Y - originY);

static List<FakeTarget> SourceQuickSort(IReadOnlyList<FakeTarget> source, int originX, int originY)
{
    var items = source.ToList();
    int Compare(FakeTarget first, FakeTarget second) =>
        (Math.Abs(second.X - originX) + Math.Abs(second.Y - originY)) -
        (Math.Abs(first.X - originX) + Math.Abs(first.Y - originY));

    void QuickSort(int left, int right)
    {
        int i, j;
        do
        {
            i = left;
            j = right;
            FakeTarget pivot = items[(left + right) >> 1];
            do
            {
                while (Compare(items[i], pivot) < 0) i++;
                while (Compare(items[j], pivot) > 0) j--;
                if (i <= j) { (items[i], items[j]) = (items[j], items[i]); i++; j--; }
            } while (i <= j);
            if (left < j) QuickSort(left, j);
            left = i;
        } while (i < right);
    }

    if (items.Count > 1) QuickSort(0, items.Count - 1);
    return items;
}

sealed class FakeTarget(string id, int x, int y) : ICustomMonsterPushTarget
{
    public string Id { get; } = id;
    public int X { get; private set; } = x;
    public int Y { get; private set; } = y;
    public int Level { get; set; } = 1;
    public bool StickMode { get; set; }
    public bool Dead { get; set; }
    public bool Ghost { get; set; }
    public List<(byte Direction, int Step)> Pushes { get; } = [];
    public Action<byte, int>? OnPush { get; set; }
    public void CharPushed(byte direction, int step) { Pushes.Add((direction, step)); OnPush?.Invoke(direction, step); }
}

sealed class FakeHost : ICustomMonsterPushHost
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Level { get; set; }
    public int Range { get; set; }
    public bool PushHigherLevel { get; set; }
    public IReadOnlyList<ICustomMonsterPushTarget?> TargetList { get; set; } = Array.Empty<ICustomMonsterPushTarget?>();
    public ICustomMonsterPushTarget? CurrentTarget { get; set; }
    private uint _tick = 99;
    public List<(int FromX, int FromY, int ToX, int ToY)> DirectionCalls { get; } = [];
    public List<uint> HitTicks { get; } = [];
    public List<uint> WalkTicks { get; } = [];
    public List<int> WalkDelays { get; } = [];
    public byte GetNextDirection(int fromX, int fromY, int toX, int toY)
    {
        DirectionCalls.Add((fromX, fromY, toX, toY));
        return (byte)((fromX <= toX ? 1 : 0) + (fromY <= toY ? 2 : 0));
    }
    public uint GetTickCount() => ++_tick;
    public void SetHitTick(uint tick) => HitTicks.Add(tick);
    public void SetWalkTick(uint tick) => WalkTicks.Add(tick);
    public void SetWalkDelay(int delay) => WalkDelays.Add(delay);
}
