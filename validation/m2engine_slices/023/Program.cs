using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var metadataSource = new TestMetadataSource(
[
    new("Bat", 1, 10, 100),
    new("Bird", 2, 156, 200),
    new("BIRD", 3, 156, 300),
    new("Dragon", 4, 156, 400),
    new("Wolf", 5, 155, 500),
    new("Xeno", 6, 156, 600)
]);
var configs = new TestAppearanceSource([300, 200, 200, 400]);
var policy = new MonsterMetadataLookup(metadataSource);
var lookup = new MonsterAppearanceLookup(policy, configs);

byte untouchedRaceImage = 71;
ushort untouchedAppearance = 913;
byte untouchedRace = 41;
Check(!policy.GetMonRaceImgAndAppr("not-in-catalog", ref untouchedRaceImage,
        ref untouchedAppearance, ref untouchedRace), "source metadata policy reports a miss");
Check((untouchedRaceImage, untouchedAppearance, untouchedRace) == ((byte)71, (ushort)913, (byte)41),
    "source metadata miss preserves caller-provided outputs");
Check(metadataSource.Trace[^1] == "lock-metadata", "metadata miss releases its lock");
metadataSource.ResetTrace();

// Existing source policy lower-bounds the duplicate name and returns the earlier Bird row.
// Configs are not searched by sorting; their source order selects the first matching index.
MonsterAppearanceMatch? found = lookup.FindCustomAppearance("bird", 156);
Check(found is { MonsterName: "bird", BaseRaceCode: 156, RaceImage: 156, Appearance: 200,
    MonsterRace: 2, ConfigIndex: 1, IsAnimal: false }, "metadata and appearance resolution");
Check(metadataSource.Trace.SequenceEqual(["lock+metadata", "count", "get:2", "compare:BIRD", "get:0", "compare:Bat", "get:1", "compare:Bird", "get:1", "lock-metadata"]),
    "source metadata lookup order is delegated unchanged");
Check(configs.Trace.SequenceEqual(["lock+config", "count", "get:0", "count", "get:1", "lock-config"]),
    "configuration list scans in source order and releases before return");

metadataSource.ResetTrace();
configs.ResetTrace();
MonsterAppearanceMatch? animal = lookup.FindCustomAppearance("dragon", 157);
Check(animal is { ConfigIndex: 3, IsAnimal: true, Appearance: 400 },
    "race 157 carries the harvestable-animal specialization");

metadataSource.ResetTrace();
configs.ResetTrace();
Check(lookup.FindCustomAppearance("dragon", 158) is null, "unsupported base race skips custom branch");
Check(metadataSource.Trace.Count == 0 && configs.Trace.Count == 0, "unsupported race performs no lookups");

metadataSource.ResetTrace();
configs.ResetTrace();
Check(lookup.FindCustomAppearance("bat", 154) is null, "non-custom race-image skips config scan");
Check(configs.Trace.Count == 0, "race image gate precedes custom-list lock");

metadataSource.ResetTrace();
configs.ResetTrace();
Check(lookup.FindCustomAppearance("missing", 155) is null, "metadata miss returns no appearance match");
Check(configs.Trace.Count == 0, "metadata miss preserves config list untouched");

metadataSource.ResetTrace();
configs.ResetTrace();
Check(lookup.FindCustomAppearance("xeno", 159) is null, "missing appearance config returns no match");
Check(configs.Trace.SequenceEqual(["lock+config", "count", "get:0", "count", "get:1", "count", "get:2", "count", "get:3", "count", "lock-config"]),
    "appearance miss scans all configs then releases lock");

Console.WriteLine("Monster appearance branch checks passed.");

sealed class TestMetadataSource(IReadOnlyList<MonsterMetadataRecord> rows) : IMonsterMetadataSource
{
    private int _depth;
    public List<string> Trace { get; } = [];
    public int Count { get { Locked(); Trace.Add("count"); return rows.Count; } }
    public IDisposable AcquireReadLock()
    {
        Trace.Add("lock+metadata"); _depth++;
        return new Lease(() => { _depth--; Trace.Add("lock-metadata"); });
    }
    public MonsterMetadataRecord GetAt(int index) { Locked(); Trace.Add("get:" + index); return rows[index]; }
    public int CompareAnsiText(string left, string right)
    {
        Locked(); Trace.Add("compare:" + left);
        return StringComparer.OrdinalIgnoreCase.Compare(left, right);
    }
    public void ResetTrace() => Trace.Clear();
    private void Locked() { if (_depth == 0) throw new InvalidOperationException("metadata accessed outside lock"); }
}

sealed class TestAppearanceSource(IReadOnlyList<ushort> appearances) : ICustomMonsterAppearanceSource
{
    private int _depth;
    public List<string> Trace { get; } = [];
    public int Count { get { Locked(); Trace.Add("count"); return appearances.Count; } }
    public IDisposable AcquireReadLock()
    {
        Trace.Add("lock+config"); _depth++;
        return new Lease(() => { _depth--; Trace.Add("lock-config"); });
    }
    public ushort GetAppearanceAt(int index) { Locked(); Trace.Add("get:" + index); return appearances[index]; }
    public void ResetTrace() => Trace.Clear();
    private void Locked() { if (_depth == 0) throw new InvalidOperationException("config accessed outside lock"); }
}

sealed class Lease(Action release) : IDisposable
{
    private bool _disposed;
    public void Dispose() { if (!_disposed) { _disposed = true; release(); } }
}
