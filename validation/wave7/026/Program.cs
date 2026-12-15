using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var oneKiB = new RecordingHost([1]);
int result = RecommendedPreAllocationPolicy.Apply(oneKiB);
Check(result == 314_572_800 / 5_112, "one-KiB block threshold includes block 8 before exiting");
Check(oneKiB.ReadCount == 9, "the block size getter runs once per visited iteration");
Check(oneKiB.Writes.SequenceEqual([result]), "one final recommendation write follows all reads");
Check(oneKiB.Events.TakeLast(2).SequenceEqual(["read:8", $"write:{result}"]), "final read precedes final assignment");

var zero = new RecordingHost([0]);
Check(RecommendedPreAllocationPolicy.Apply(zero) == 314_572_800 / 56, "zero threshold still accounts for the first block overhead");
Check(zero.ReadCount == 1, "zero threshold exits on the first iteration");

var twoKiB = new RecordingHost([2]);
Check(RecommendedPreAllocationPolicy.Apply(twoKiB) == 314_572_800 / 18_360, "two-KiB threshold and cumulative header bytes");
Check(twoKiB.ReadCount == 17, "threshold compare occurs before increment and break");

var dynamic = new RecordingHost([2, 0]);
Check(RecommendedPreAllocationPolicy.Apply(dynamic) == 314_572_800 / 240, "changing getter is observed on the next loop condition");
Check(dynamic.ReadCount == 2, "dynamic property is re-read, not cached");

var capped = new RecordingHost([8_192]);
int cappedResult = RecommendedPreAllocationPolicy.Apply(capped);
int cappedSum = Enumerable.Range(0, 65).Sum(i => i * 128 + 56);
Check(capped.ReadCount == 65, "loop body is capped at 65 iterations");
Check(cappedResult == 314_572_800 / cappedSum, "capped sum includes iterations 0 through 64");

var wrappedProduct = new RecordingHost([4_194_304]);
Check(RecommendedPreAllocationPolicy.Apply(wrappedProduct) == 314_572_800 / 56,
    "KiB-to-byte multiplication retains signed 32-bit wraparound");
Check(wrappedProduct.ReadCount == 1, "wrapped zero threshold exits immediately");

var readFailure = new RecordingHost([1]) { ReadFailureAt = 0 };
Expect<InvalidOperationException>(() => RecommendedPreAllocationPolicy.Apply(readFailure), "getter exception propagates");
Check(readFailure.Writes.Count == 0, "getter failure prevents final assignment");

var writeFailure = new RecordingHost([0]) { WriteFailure = new InvalidOperationException("setter") };
Expect<InvalidOperationException>(() => RecommendedPreAllocationPolicy.Apply(writeFailure), "setter exception propagates");
Check(writeFailure.Events.SequenceEqual(["read:0", "write:5617371"]), "setter is called after the first-iteration result is computed");

bool nullRejected = false;
try { RecommendedPreAllocationPolicy.Apply(null!); }
catch (ArgumentNullException) { nullRejected = true; }
Check(nullRejected, "missing host is rejected explicitly");

Console.WriteLine("Wave7 026 recommended pre-allocation checks passed.");

static void Check(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException(detail);
}

static void Expect<T>(Action action, string detail) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException(detail);
}

sealed class RecordingHost(IReadOnlyList<int> values) : IRecommendedPreAllocationHost
{
    private int _readIndex;
    public List<string> Events { get; } = [];
    public List<int> Writes { get; } = [];
    public int ReadCount => _readIndex;
    public int? ReadFailureAt { get; init; }
    public Exception? WriteFailure { get; init; }

    public int ReadClientSendBlockSizeKiB()
    {
        int index = _readIndex++;
        Events.Add($"read:{index}");
        if (ReadFailureAt == index) throw new InvalidOperationException("getter");
        return values[Math.Min(index, values.Count - 1)];
    }

    public void WritePreAllocatedCount(int value)
    {
        Events.Add($"write:{value}");
        if (WriteFailure is not null) throw WriteFailure;
        Writes.Add(value);
    }
}


