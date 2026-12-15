using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var catalog = new TestMonsterMetadataSource(
[
    new("Alpha", 4, 10, 100),
    new("Bravo", 2, 20, 200),
    new("Charlie", 3, 30, 300),
    new("CHARLIE", 4, 40, 400),
    new("Delta", 5, 50, 500),
    new("Echo", 6, 60, 600),
    new("Foxtrot", 7, 70, 700)
]);
var lookup = new MonsterMetadataLookup(catalog);

// The mixed-case duplicate resolves to the first row in the source table.
Check(lookup.FindMonster("cHaRlIe", out int index) && index == 2,
    "FindMonster must return the first equal row/lower bound");
Check(catalog.ComparisonNames.SequenceEqual(["CHARLIE", "Bravo", "Charlie"]),
    "binary-search lookup order must match Delphi lower-bound search");
Check(catalog.LockAcquires == catalog.LockReleases, "each lookup releases its read lock");

Check(lookup.GetMonRace("charlie") == 3, "known race lookup uses first equal row");
Check(lookup.GetMonRaceImg("CHARLIE") == 30, "known race-image lookup");
Check(lookup.GetMonRace("missing") == -1, "unknown race sentinel");
Check(lookup.GetMonRaceImg("missing") == -1, "unknown race-image sentinel");

byte raceImage = 99;
ushort appearance = 999;
byte race = 88;
Check(lookup.GetMonRaceImgAndAppr("Charlie", ref raceImage, ref appearance, ref race),
    "known combined metadata succeeds");
Check((raceImage, appearance, race) == ((byte)30, (ushort)300, (byte)3),
    "known combined metadata outputs");

raceImage = 19;
appearance = 1234;
race = 29;
Check(!lookup.GetMonRaceImgAndAppr("unknown", ref raceImage, ref appearance, ref race),
    "unknown combined lookup fails");
Check((raceImage, appearance, race) == ((byte)19, (ushort)1234, (byte)29),
    "Delphi var outputs remain unchanged on a miss");

Check(lookup.GetMonName(4) == "Alpha", "race-name lookup returns first physical catalog row for duplicate race");
Check(lookup.GetMonName(250) == string.Empty, "unknown race name is empty");

catalog.ResetTrace();
Check(!lookup.FindMonster("Cobalt", out index) && index == 4,
    "unknown lookup returns insertion/lower-bound index");
Check(catalog.ComparisonNames.SequenceEqual(["CHARLIE", "Echo", "Delta"]),
    "unknown lookup preserves midpoint comparison order");
Check(catalog.LockAcquires == catalog.LockReleases, "all lookup paths release source lock");

Console.WriteLine("Monster metadata lookup checks passed.");

sealed class TestMonsterMetadataSource(IReadOnlyList<MonsterMetadataRecord> rows) : IMonsterMetadataSource
{
    private int _lockDepth;
    public List<string> ComparisonNames { get; } = [];
    public int LockAcquires { get; private set; }
    public int LockReleases { get; private set; }
    public int Count
    {
        get
        {
            CheckLocked();
            return rows.Count;
        }
    }

    public IDisposable AcquireReadLock()
    {
        LockAcquires++;
        _lockDepth++;
        return new LockLease(this);
    }

    public MonsterMetadataRecord GetAt(int index)
    {
        CheckLocked();
        return rows[index];
    }

    public int CompareAnsiText(string left, string right)
    {
        CheckLocked();
        ComparisonNames.Add(left);
        return StringComparer.OrdinalIgnoreCase.Compare(left, right);
    }

    public void ResetTrace()
    {
        ComparisonNames.Clear();
        LockAcquires = 0;
        LockReleases = 0;
    }

    private void CheckLocked()
    {
        if (_lockDepth <= 0) throw new InvalidOperationException("catalog access requires its read lock");
    }

    private sealed class LockLease(TestMonsterMetadataSource owner) : IDisposable
    {
        private bool _disposed;
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            owner._lockDepth--;
            owner.LockReleases++;
        }
    }
}
