using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

var host = new FakeHost();
host.Add("C:\\Data\\*.*", new DataBackupSearchEntry(".", 0x10), new DataBackupSearchEntry("..", 0x10), new DataBackupSearchEntry("top.db", 0x80), new DataBackupSearchEntry("sub", 0x10), new DataBackupSearchEntry("after.db", 0x80));
host.Add("C:\\Data\\sub\\*.*", new DataBackupSearchEntry("nested.db", 0x20), new DataBackupSearchEntry("other", 0x10 | 0x20));
host.Add("C:\\Data\\sub\\other\\*.*", new DataBackupSearchEntry("deep.db", 0x80));
var files = new List<string>();
DataBackupTaskFileSearchPolicy.SearchFiles("C:\\Data\\", recursive: true, files, host);
Check(files.SequenceEqual(["C:\\Data\\top.db", "C:\\Data\\sub\\nested.db", "C:\\Data\\sub\\other\\deep.db", "C:\\Data\\after.db"]), "recursive depth-first paths, parent enumeration resumes, dot suppression, attribute mask");
Check(host.CloseCount == 3, "all search handles closed");
Check(host.Requests.All(r => r.Attributes == 0x3F), "faAnyFile passed to each find");

var noRecurse = new FakeHost();
noRecurse.Add("D:\\root*.*", new DataBackupSearchEntry("child", 0x10), new DataBackupSearchEntry("root.txt", 0));
var shallow = new List<string>();
DataBackupTaskFileSearchPolicy.SearchFiles("D:\\root", recursive: false, shallow, noRecurse);
Check(shallow.SequenceEqual(["D:\\rootroot.txt"]), "nonrecursive excludes directories and preserves literal source prefix");

var missing = new FakeHost();
missing.Add("E:\\missing*.*");
DataBackupTaskFileSearchPolicy.SearchFiles("E:\\missing", recursive: true, [], missing);
Check(missing.CloseCount == 1, "failed FindFirst still executes source finally close");
Console.WriteLine("DataBackUp TBackUpTask.SearchFiles checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

sealed class FakeHost : IDataBackupSearchHost
{
    private readonly Dictionary<string, Queue<DataBackupSearchEntry>> _entries = new(StringComparer.Ordinal);
    public List<(string Path, int Attributes)> Requests { get; } = [];
    public int CloseCount { get; private set; }

    public void Add(string path, params DataBackupSearchEntry[] entries) => _entries[path] = new Queue<DataBackupSearchEntry>(entries);

    public int FindFirst(string wildcardPath, int attributes, out DataBackupSearchEntry entry)
    {
        Requests.Add((wildcardPath, attributes));
        var cursor = _entries.TryGetValue(wildcardPath, out var queue) ? new Cursor(new Queue<DataBackupSearchEntry>(queue)) : null;
        if (cursor is null || cursor.Entries.Count == 0) { entry = default; return -1; }
        entry = WithCursor(cursor.Entries.Dequeue(), cursor);
        return 0;
    }

    public int FindNext(ref DataBackupSearchEntry entry)
    {
        var cursor = (Cursor?)entry.SearchContext;
        if (cursor is null || cursor.Entries.Count == 0) return -1;
        entry = WithCursor(cursor.Entries.Dequeue(), cursor);
        return 0;
    }

    public void FindClose(ref DataBackupSearchEntry entry) => CloseCount++;

    private static DataBackupSearchEntry WithCursor(DataBackupSearchEntry entry, Cursor cursor) =>
        entry with { SearchContext = cursor };

    private sealed record Cursor(Queue<DataBackupSearchEntry> Entries);
}
