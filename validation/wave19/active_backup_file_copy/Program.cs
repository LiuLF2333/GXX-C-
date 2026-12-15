using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

RealFileSystemCopiesRecursiveUnicodeTreeAndCreatesDestination();
RecursiveAndCopyFailuresAreMaskedAfterSuccessfulRootEnumeration();
RootEnumerationFailureReturnsFalseAndRestoresCurrentDirectory();
ChangingToSourceFailurePropagates();

Console.WriteLine("Active DataBackUp file-copy adapter checks passed.");

static void RealFileSystemCopiesRecursiveUnicodeTreeAndCreatesDestination()
{
    string root = Path.Combine(Path.GetTempPath(), "DataBackupCopy-" + Guid.NewGuid().ToString("N"));
    string source = Path.Combine(root, "来源");
    string destination = Path.Combine(root, "归档", "世界");
    string previousDirectory = Directory.GetCurrentDirectory();

    try
    {
        Directory.CreateDirectory(Path.Combine(source, "地区", "第二层"));
        File.WriteAllText(Path.Combine(source, "顶层.txt"), "top-level 世界");
        File.WriteAllText(Path.Combine(source, "地区", "第二层", "档案.txt"), "nested 数据");

        var adapter = new ActiveDataBackupFileCopyAdapter(new SystemActiveDataBackupFileSystem());
        bool copied = adapter.CopyDirectory(WithTrailingSeparator(source), WithTrailingSeparator(destination));

        Check(copied, "successful root search returns true");
        Check(Directory.Exists(destination), "missing destination hierarchy is created");
        Check(File.ReadAllText(Path.Combine(destination, "顶层.txt")) == "top-level 世界",
            "top-level Unicode file is copied with content");
        Check(File.ReadAllText(Path.Combine(destination, "地区", "第二层", "档案.txt")) == "nested 数据",
            "nested Unicode file is copied recursively with content");
        Check(Directory.GetCurrentDirectory() == previousDirectory,
            "the original process current directory is restored after recursion");
    }
    finally
    {
        Directory.SetCurrentDirectory(previousDirectory);
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
    }
}

static void RecursiveAndCopyFailuresAreMaskedAfterSuccessfulRootEnumeration()
{
    var fileSystem = new FakeFileSystem("C:\\work")
    {
        CreateDirectoriesResult = false,
        CopyFileResult = false
    };
    fileSystem.Searches["C:\\src\\"] = [
        new ActiveDataBackupFileEntry("nested", DataBackupCopyDirectoryPolicy.FileAttributeDirectory),
        new ActiveDataBackupFileEntry("cannot-copy.txt", 0x80)
    ];
    // The child directory exists as an entry, but its own FindFirstFile call fails.
    fileSystem.Searches["C:\\src\\nested"] = null;

    var adapter = new ActiveDataBackupFileCopyAdapter(fileSystem);
    bool copied = adapter.CopyDirectory("C:\\src\\", "D:\\archive\\");

    Check(copied, "root success masks nested traversal and CopyFile failures");
    Check(fileSystem.Events.Contains("copy:cannot-copy.txt:D:\\archive\\\\cannot-copy.txt:True"),
        "a false CopyFile result is ignored and Delphi's fail-if-exists flag is preserved");
    Check(fileSystem.Events.Contains("mkdir:D:\\archive\\nested") &&
        fileSystem.Events.Contains("find:C:\\src\\nested:*.*"),
        "destination child creation precedes its recursive search");
    Check(fileSystem.CurrentDirectory == "C:\\work",
        "failed recursive enumeration restores the child caller's current directory");
    Check(fileSystem.Events.Contains("mkdir:D:\\archive\\\\") ||
        fileSystem.Events.Contains("mkdir:D:\\archive\\"),
        "root destination creation is attempted even when its result is false");
}

static void RootEnumerationFailureReturnsFalseAndRestoresCurrentDirectory()
{
    var fileSystem = new FakeFileSystem("C:\\work");
    fileSystem.Searches["C:\\missing\\"] = null;
    var adapter = new ActiveDataBackupFileCopyAdapter(fileSystem);

    bool copied = adapter.CopyDirectory("C:\\missing\\", "D:\\archive\\");

    Check(!copied, "invalid root search returns false");
    Check(fileSystem.CurrentDirectory == "C:\\work",
        "invalid root search restores the prior current directory");
    Check(!fileSystem.Events.Any(item => item.StartsWith("mkdir:", StringComparison.Ordinal)),
        "root destination creation waits until a valid root search");
}

static void ChangingToSourceFailurePropagates()
{
    var fileSystem = new FakeFileSystem("C:\\work")
    {
        DirectoryToReject = "C:\\unavailable"
    };
    var adapter = new ActiveDataBackupFileCopyAdapter(fileSystem);

    Throws<IOException>(() => adapter.CopyDirectory("C:\\unavailable", "D:\\archive"));
    Check(fileSystem.CurrentDirectory == "C:\\work",
        "a ChDir failure occurs before changing the current directory");
}

static string WithTrailingSeparator(string path) =>
    Path.EndsInDirectorySeparator(path) ? path : path + Path.DirectorySeparatorChar;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Throws<TException>(Action action) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
}

sealed class FakeFileSystem : IActiveDataBackupFileSystem
{
    public FakeFileSystem(string currentDirectory) => CurrentDirectory = currentDirectory;

    public string CurrentDirectory { get; private set; }
    public string? DirectoryToReject { get; init; }
    public bool CreateDirectoriesResult { get; init; } = true;
    public bool CopyFileResult { get; init; } = true;
    public Dictionary<string, List<ActiveDataBackupFileEntry>?> Searches { get; } = new(StringComparer.Ordinal);
    public List<string> Events { get; } = [];

    public string GetCurrentDirectory() => CurrentDirectory;

    public void SetCurrentDirectory(string path)
    {
        Events.Add("chdir:" + path);
        if (path == DirectoryToReject) throw new IOException("ChDir failed.");
        CurrentDirectory = path;
    }

    public IActiveDataBackupFileSearch? FindFirstFile(string searchPattern)
    {
        Events.Add("find:" + CurrentDirectory + ":" + searchPattern);
        if (!Searches.TryGetValue(CurrentDirectory, out List<ActiveDataBackupFileEntry>? entries) || entries is null)
            return null;
        return new FakeSearch(entries);
    }

    public bool DirectoryExists(string path)
    {
        Events.Add("exists:" + path);
        return false;
    }

    public bool CreateDirectories(string path)
    {
        Events.Add("mkdir:" + path);
        return CreateDirectoriesResult;
    }

    public bool CopyFile(string sourceFileName, string destinationPath, bool failIfExists)
    {
        Events.Add($"copy:{sourceFileName}:{destinationPath}:{failIfExists}");
        return CopyFileResult;
    }
}

sealed class FakeSearch : IActiveDataBackupFileSearch
{
    private readonly IReadOnlyList<ActiveDataBackupFileEntry> _entries;
    private int _index;

    public FakeSearch(IReadOnlyList<ActiveDataBackupFileEntry> entries)
    {
        _entries = entries;
        if (entries.Count == 0) throw new ArgumentException("This fake search requires an entry.", nameof(entries));
    }

    public ActiveDataBackupFileEntry Current => _entries[_index];

    public bool MoveNext()
    {
        _index++;
        return _index < _entries.Count;
    }

    public void Dispose() { }
}

