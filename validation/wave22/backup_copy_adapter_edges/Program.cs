using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

FindNextFailureIsMaskedAfterSuccessfulRootSearch();
ExistingDestinationSkipsForceDirectories();

Console.WriteLine("GameCenter backup copy adapter edge checks passed.");

static void FindNextFailureIsMaskedAfterSuccessfulRootSearch()
{
    var fs = new FakeFileSystem("C:\\caller");
    fs.Searches["C:\\source"] = new FakeSearchEntries(
        new ActiveDataBackupFileEntry("first.txt", 0),
        failOnMoveNext: true);
    var adapter = new ActiveDataBackupFileCopyAdapter(fs);

    Check(adapter.CopyDirectory("C:\\source", "D:\\archive"),
        "a successful FindFirstFile remains successful when FindNextFile fails");
    Check(fs.CurrentDirectory == "C:\\caller",
        "FindNextFile failure still restores the caller current directory");
    Check(fs.Events.Any(e => e == "copy:first.txt:D:\\archive\\first.txt:True"),
        "the first entry is copied before FindNextFile failure");
}

static void ExistingDestinationSkipsForceDirectories()
{
    var fs = new FakeFileSystem("C:\\caller") { ExistingDirectories = ["D:\\archive"] };
    fs.Searches["C:\\source"] = new FakeSearchEntries(
        new ActiveDataBackupFileEntry("file.txt", 0));
    var adapter = new ActiveDataBackupFileCopyAdapter(fs);

    Check(adapter.CopyDirectory("C:\\source", "D:\\archive"),
        "copy succeeds with an existing destination");
    Check(!fs.Events.Any(e => e == "mkdir:D:\\archive"),
        "ForceDirectories is skipped when destination already exists");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeFileSystem : IActiveDataBackupFileSystem
{
    public FakeFileSystem(string currentDirectory) => CurrentDirectory = currentDirectory;
    public string CurrentDirectory { get; private set; }
    public Dictionary<string, FakeSearchEntries?> Searches { get; } = new(StringComparer.Ordinal);
    public HashSet<string> ExistingDirectories { get; init; } = new(StringComparer.Ordinal);
    public List<string> Events { get; } = [];
    public string GetCurrentDirectory() => CurrentDirectory;
    public void SetCurrentDirectory(string path) => CurrentDirectory = path;
    public IActiveDataBackupFileSearch? FindFirstFile(string searchPattern)
    {
        Events.Add("find:" + CurrentDirectory + ":" + searchPattern);
        return Searches.TryGetValue(CurrentDirectory, out FakeSearchEntries? result) ? result : null;
    }
    public bool DirectoryExists(string path)
    {
        Events.Add("exists:" + path);
        return ExistingDirectories.Contains(path);
    }
    public bool CreateDirectories(string path)
    {
        Events.Add("mkdir:" + path);
        return true;
    }
    public bool CopyFile(string sourceFileName, string destinationPath, bool failIfExists)
    {
        Events.Add($"copy:{sourceFileName}:{destinationPath}:{failIfExists}");
        return true;
    }
}

sealed class FakeSearchEntries : IActiveDataBackupFileSearch
{
    private readonly IReadOnlyList<ActiveDataBackupFileEntry> _entries;
    private readonly bool _failOnMoveNext;
    private int _index;
    public FakeSearchEntries(params ActiveDataBackupFileEntry[] entries) : this(entries, false) { }
    public FakeSearchEntries(ActiveDataBackupFileEntry first, bool failOnMoveNext)
        : this([first], failOnMoveNext) { }
    private FakeSearchEntries(IReadOnlyList<ActiveDataBackupFileEntry> entries, bool failOnMoveNext)
    {
        _entries = entries;
        _failOnMoveNext = failOnMoveNext;
    }
    public ActiveDataBackupFileEntry Current => _entries[_index];
    public bool MoveNext()
    {
        if (_failOnMoveNext) return false;
        return ++_index < _entries.Count;
    }
    public void Dispose() { }
}
