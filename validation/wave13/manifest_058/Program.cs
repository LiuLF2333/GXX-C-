using System.Text.Json;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

ValidateManifestAndSourceAnchors();
ValidateMagicPushRandomOrder();
ValidateMagicIntervalSearch();
ValidateAuctionFilters();
ValidateMemoryModuleSafeFailures();
ValidateThreadManagerLifecycle();
Console.WriteLine("Wave13 manifest_058 source-backed candidate checks passed.");

static void ValidateManifestAndSourceAnchors()
{
    string output = AppContext.BaseDirectory;
    using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(output, "audit-assignments.json")));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(entry => entry.GetProperty("id").GetString() == "058");
    var expected = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["M2Engine\\M2Threads.pas"] = "CSharpPort\\staged\\M2Engine\\M2Threads.cs",
        ["M2Engine\\Magic.pas"] = "CSharpPort\\staged\\M2Engine\\Magic.cs",
        ["M2Engine\\MagicIntervalUtils.pas"] = "CSharpPort\\staged\\M2Engine\\MagicIntervalUtils.cs",
        ["M2Engine\\MemoryModuleEx.pas"] = "CSharpPort\\staged\\M2Engine\\MemoryModuleEx.cs",
        ["M2Engine\\MySqlAuctionDB.pas"] = "CSharpPort\\staged\\M2Engine\\MySqlAuctionDB.cs"
    };
    JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "manifest 058 has five source files");
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        Check(expected.TryGetValue(source, out string? candidate), $"manifest maps expected source {source}");
        string[] mappings = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(item => item.GetString()!).ToArray();
        Check(mappings.SequenceEqual([candidate]), $"manifest candidate mapping is exact for {source}");
        Check(File.Exists(Path.Combine(output, Path.GetFileName(source))), $"Pascal source is copied for {source}");
        Check(File.Exists(Path.Combine(output, Path.GetFileName(candidate!))), $"staged candidate is copied for {source}");
    }

    string magicSource = Read("Magic.pas");
    string magicPort = Read("Magic.cs");
    Check(magicSource.Contains("if (nValue < 6 + nPushLevel * 3 + levelgap)", StringComparison.Ordinal) &&
          magicSource.Contains("if PlayObject.IsProperTarget(BaseObject) then", StringComparison.Ordinal) &&
          magicSource.IndexOf("if (nValue < 6 + nPushLevel * 3 + levelgap)", StringComparison.Ordinal) <
          magicSource.IndexOf("if PlayObject.IsProperTarget(BaseObject) then", StringComparison.Ordinal) &&
          magicPort.Contains("if (roll >= 6 + pushLevel * 3 + levelGap) continue;", StringComparison.Ordinal) &&
          magicPort.IndexOf("if (roll >= 6 + pushLevel * 3 + levelGap) continue;", StringComparison.Ordinal) <
          magicPort.IndexOf("if (!target.IsProperTarget) continue;", StringComparison.Ordinal),
        "MagPushArround rolls before filtering an improper target in the same source order");

    string intervalSource = Read("MagicIntervalUtils.pas");
    string intervalPort = Read("MagicIntervalUtils.cs");
    Check(intervalSource.Contains("if not FDuplicates then L := I", StringComparison.Ordinal) &&
          intervalPort.Contains("if (!Duplicates)\n                        low = middle;", StringComparison.Ordinal),
        "duplicate-disabled interval search retains Delphi's first matching midpoint rule");

    string threadSource = Read("M2Threads.pas");
    string threadPort = Read("M2Threads.cs");
    Check(threadSource.Contains("Thread.Terminate;", StringComparison.Ordinal) &&
          threadSource.Contains("Thread.WaitFor;", StringComparison.Ordinal) &&
          threadPort.Contains("foreach (TM2RunThread worker in snapshot)\n            worker.Terminate();", StringComparison.Ordinal) &&
          threadPort.Contains("foreach (TM2RunThread worker in snapshot)\n            worker.Dispose();", StringComparison.Ordinal),
        "thread manager clears by signaling then joining each worker");

    string memorySource = Read("MemoryModuleEx.pas");
    string memoryPort = Read("MemoryModuleEx.cs");
    Check(memorySource.Contains("function MemoryLoadLibrary(Data: Pointer)", StringComparison.Ordinal) &&
          memoryPort.Contains("MemoryLoadLibrary(ReadOnlyMemory<byte> image)", StringComparison.Ordinal) &&
          memoryPort.Contains("private const int ErrorBadExeFormat = 193;", StringComparison.Ordinal),
        "memory-module candidate exposes bounded loading and a malformed-image error path");

    string auctionSource = Read("MySqlAuctionDB.pas");
    string auctionPort = Read("MySqlAuctionDB.cs");
    Check(auctionSource.Contains("and (ItemGroup = ", StringComparison.Ordinal) &&
          auctionSource.Contains("and A.SellingPrice >= ", StringComparison.Ordinal) &&
          auctionPort.Contains("where.Add(\"ItemGroup = @itemGroup\")", StringComparison.Ordinal) &&
          auctionPort.Contains("where.Add(\"SellingPrice >= @minPrice\")", StringComparison.Ordinal),
        "auction search retains parameterized category and minimum-price filters");

    static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));
}

static void ValidateMagicPushRandomOrder()
{
    var random = new SequenceRandom(0, 0, 1);
    var rejected = new PushTarget(1, 0, proper: false);
    var accepted = new PushTarget(0, 1, proper: true);
    int pushed = MagicManager.MagPushArround(0, 0, 10, skillIndex: 8, pushLevel: 1,
        fireWindCanPushSameLevel: true, qigongCanPushSameLevel: false,
        [rejected, accepted], random);
    Check(pushed == 1 && accepted.PushCount == 1 && rejected.PushCount == 0,
        "push filters improper targets after their source-order success roll");
    Check(random.Calls == 3 && accepted.LastDistance == 2,
        "filtered targets consume their success roll without shifting subsequent roll and distance draws");
}

static void ValidateMagicIntervalSearch()
{
    using var intervals = new MagicIntervalList { Duplicates = true };
    intervals.Add(7);
    for (int i = 0; i < 7; i++) intervals.Add(10, (uint)i);
    intervals.Add(20);
    Check(intervals.Search(10, out int first) && first == 1 && ReferenceEquals(intervals.Find(10), intervals[1]),
        "duplicate-enabled interval search and Find select the first equal entry");
    intervals.Duplicates = false;
    Check(intervals.Search(10, out int midpoint) && midpoint == 4 && ReferenceEquals(intervals.Find(10), intervals[4]),
        "duplicate-disabled interval search selects Delphi's first matching midpoint");
    Check(!intervals.Search(9, out int insertion) && insertion == 1,
        "missing interval keys return their sorted insertion point");
}

static void ValidateAuctionFilters()
{
    Check(MySqlAuctionDB.ClassifyItem(19, 4, 0) == TItemGroup.Special &&
          MySqlAuctionDB.ClassifyItem(78, 4, 0) == TItemGroup.Helmet &&
          MySqlAuctionDB.ClassifyItem(3, 0, 12) == TItemGroup.Drug,
        "auction item grouping handles overlap and shape exceptions");
    var search = new MySqlAuctionSearch("%' OR 1=1 --", TItemGroup.Weapon, 0b001011,
        [2, 3, 4, 5, 6, 7], 2, 100, 500, SortField: 2, SortAscending: true,
        TopmostAuctionId: 44, Page: 3, PageSize: 7, AttentionHumanName: "Hero");
    MySqlAuctionQueryPlan listing = MySqlAuctionDB.BuildListingQuery(search);
    Check(listing.CommandText.Contains("ItemGroup = @itemGroup", StringComparison.Ordinal) &&
          listing.CommandText.Contains("SellingPrice >= @minPrice", StringComparison.Ordinal) &&
          listing.CommandText.Contains("order by A.SellingPrice limit @limit offset @offset", StringComparison.Ordinal) &&
          !listing.CommandText.Contains("%' OR 1=1", StringComparison.Ordinal),
        "listing SQL uses the source filters and keeps user text out of SQL syntax");
    Check(Equals(Parameter(listing, "@attentionHumanName"), "Hero") &&
          Equals(Parameter(listing, "@itemName"), "%%' OR 1=1 --%") &&
          Equals(Parameter(listing, "@offset"), 14),
        "auction text, attention, and page-offset parameters preserve their values");
}

static object Parameter(MySqlAuctionQueryPlan plan, string name) =>
    plan.Parameters.Single(parameter => parameter.Name == name).Value;

static void ValidateMemoryModuleSafeFailures()
{
    Check(MemoryModuleEx.LoadedModuleCount == 0, "module registry starts empty");
    Check(MemoryModuleEx.MemoryLoadLibrary((byte[]?)null) == IntPtr.Zero && MemoryModuleEx.GetLastError() == 193,
        "null input returns the bad-image error");
    Check(MemoryModuleEx.MemoryLoadLibrary(ReadOnlyMemory<byte>.Empty) == IntPtr.Zero && MemoryModuleEx.GetLastError() == 193,
        "empty input returns the bad-image error");
    Check(MemoryModuleEx.MemoryLoadLibrary(new byte[10]) == IntPtr.Zero && MemoryModuleEx.GetLastError() == 193 &&
          MemoryModuleEx.LoadedModuleCount == 0,
        "truncated image is rejected without registering a module");
    MemoryModuleEx.MemoryFreeLibrary(IntPtr.Zero);
    MemoryModuleEx.MemoryFreeLibrary(new IntPtr(42));
    Check(MemoryModuleEx.LoadedModuleCount == 0, "freeing zero and unknown handles leaves the registry empty");
}

static void ValidateThreadManagerLifecycle()
{
    var runtime = new FakeThreadRuntime();
    using var manager = new TM2RunThreadMgr(runtime);
    using var entered = new ManualResetEventSlim(false);
    using var release = new ManualResetEventSlim(false);
    int calls = 0;
    TM2RunThread worker = manager.AddThread("manifest-058-worker", () =>
    {
        Interlocked.Increment(ref calls);
        entered.Set();
        release.Wait();
    });
    Check(entered.Wait(TimeSpan.FromSeconds(5)), "worker starts after manager publication");
    Check(manager.Count == 1 && ReferenceEquals(manager[0], worker) && manager[-1] is null && manager[1] is null,
        "manager exposes indexed workers and returns null out of range");
    release.Set();
    Check(SpinWait.SpinUntil(() => worker.RunTick > 0, TimeSpan.FromSeconds(5)), "worker records elapsed tick statistics");
    manager.Clear();
    int completedCalls = Volatile.Read(ref calls);
    Thread.Sleep(20);
    Check(manager.Count == 0 && worker.IsTerminated && Volatile.Read(ref calls) == completedCalls,
        "Clear signals, joins, and removes workers before returning");
}

sealed class SequenceRandom(params int[] values) : MagicMath.IRandomSource
{
    private readonly Queue<int> _values = new(values);
    public int Calls { get; private set; }
    public int Next(int exclusiveUpperBound)
    {
        Calls++;
        int value = _values.Dequeue();
        if (value < 0 || value >= exclusiveUpperBound)
            throw new InvalidOperationException("Scripted random value is outside its requested range.");
        return value;
    }
}

sealed class PushTarget(int x, int y, bool proper) : IMagicPushTarget
{
    public int X => x;
    public int Y => y;
    public int Level => 9;
    public bool IsDead => false;
    public bool IsStickMode => false;
    public bool IsProperTarget => proper;
    public int PushCount { get; private set; }
    public int LastDistance { get; private set; }
    public void Push(byte direction, int distance) { PushCount++; LastDistance = distance; }
}

sealed class FakeThreadRuntime : IM2ThreadRuntime
{
    private int _ticks = unchecked((int)(uint.MaxValue - 5));
    public uint CurrentNativeThreadId => 1;
    public uint GetTickCount32() => unchecked((uint)Interlocked.Add(ref _ticks, 2));
    public void Sleep(int milliseconds) => Thread.Sleep(milliseconds);
    public void BeginTimerPeriod(int milliseconds) { }
    public long GetThreadCpuTime100Nanoseconds(uint nativeThreadId) => 0;
}
