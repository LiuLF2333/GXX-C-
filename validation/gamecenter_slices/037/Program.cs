using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

Check(DataBackupRestorePolicy.MapFilePath("C:\\Data\\a.db", "C:\\Data\\", "D:\\Backup\\") == "D:\\Backup\\a.db", "single source-root mapping");
Check(DataBackupRestorePolicy.MapFilePath("c:\\data\\x\\C:\\Data\\y", "C:\\Data\\", "D:\\B\\") == "D:\\B\\x\\D:\\B\\y", "all case-insensitive occurrences replaced");
Check(DataBackupRestorePolicy.GetParentDirectory("D:\\Backup\\child\\a.db") == "D:\\Backup\\child\\", "Windows parent extraction");
Check(DataBackupRestorePolicy.GetParentDirectory("file.db") == "f", "source GetDirName no-separator quirk");
Check(DataBackupRestorePolicy.GetParentDirectory("folder/file.db") == "folder/file.db"[..1], "forward slash is not recognized by GetDirName");
Check(DataBackupRestorePolicy.SourceCopyFlags == (BackupShellCopyFlags.NoConfirmation | BackupShellCopyFlags.NoErrorUi), "FOF flags");

var host = new Host { ExistingDirectories = ["D:\\B\\"] };
int attempted = DataBackupRestorePolicy.CopyFiles(["C:\\Data\\a", "C:\\Data\\sub\\b"], "C:\\Data\\", "D:\\B\\", () => false, host);
Check(attempted == 2, "attempt count");
Check(host.Events.SequenceEqual(new[] { "copy:C:\\Data\\a->D:\\B\\a", "mkdir:D:\\B\\sub\\", "copy:C:\\Data\\sub\\b->D:\\B\\sub\\b" }), "directory and copy ordering");
Check(host.CopyFlags.All(f => f == DataBackupRestorePolicy.SourceCopyFlags), "shell-copy options");

var stopped = new Host();
attempted = DataBackupRestorePolicy.CopyFiles(["C:\\Data\\1", "C:\\Data\\2", "C:\\Data\\3"], "C:\\Data\\", "D:\\B\\", () => stopped.CopyFlags.Count >= 1, stopped);
Check(attempted == 1 && stopped.CopyFlags.Count == 1, "stop checked between files");

var partialFailure = new Host { ThrowOnCopyNumber = 2 };
bool completed = DataBackupRestorePolicy.RunCopyPassSafely(["C:\\Data\\1", "C:\\Data\\2", "C:\\Data\\3"], "C:\\Data\\", "D:\\B\\", () => false, partialFailure);
Check(!completed, "outer run swallows a copy failure");
Check(partialFailure.CopyFlags.Count == 2 && partialFailure.Events.Any(e => e.StartsWith("copy:C:\\Data\\1->", StringComparison.Ordinal)), "earlier copy remains and pass aborts without rollback");
Check(!partialFailure.Events.Any(e => e.Contains("\\3->", StringComparison.Ordinal)), "later files not attempted after exception");

var falseResults = new Host { CreateDirectoriesResult = false, ShellCopyResult = 0x1234 };
completed = DataBackupRestorePolicy.RunCopyPassSafely(["C:\\Data\\deep\\a"], "C:\\Data\\", "D:\\B\\", () => false, falseResults);
Check(completed && falseResults.Events.SequenceEqual(new[] { "mkdir:D:\\B\\deep\\", "copy:C:\\Data\\deep\\a->D:\\B\\deep\\a" }), "boolean and Win32 copy status are ignored");
Console.WriteLine("GameCenter DataBackUp restore policy checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class Host : IDataBackupCopyHost
{
    public HashSet<string> ExistingDirectories { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool CreateDirectoriesResult { get; set; } = true;
    public int ShellCopyResult { get; set; } = 0;
    public int ThrowOnCopyNumber { get; set; }
    public List<string> Events { get; } = new();
    public List<BackupShellCopyFlags> CopyFlags { get; } = new();
    public bool DirectoryExists(string path) => ExistingDirectories.Contains(path);
    public bool CreateDirectories(string path) { Events.Add("mkdir:" + path); return CreateDirectoriesResult; }
    public int ShellCopyFile(string sourceFile, string destinationFile, BackupShellCopyFlags flags)
    {
        Events.Add("copy:" + sourceFile + "->" + destinationFile);
        CopyFlags.Add(flags);
        if (ThrowOnCopyNumber == CopyFlags.Count) throw new IOException("copy failure");
        return ShellCopyResult;
    }
}
