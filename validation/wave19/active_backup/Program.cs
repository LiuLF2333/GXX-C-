using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;
using System.IO.Compression;
using System.Text;

DailyRunIsOncePerDateAndResetsAfterRollover();
MidnightRolloverOccursAfterTheDueAttempt();
IntervalIsStrictAndUsesFreshCommitTick();
StoppedAndCancelledRunsHaveNoSideEffects();
FalseDirectoryCreationResultDoesNotAbortBackup();
FalseBackupResultsIncrementFailures();
ZipSetupExceptionPropagates();
SystemIoZipAdapterStoresRecursiveFilesUsingVclZipNames();
SystemIoZipAdapterCreatesAnEmptyArchiveForAnEmptySource();
SystemIoZipAdapterMatchesTheDelphiZipExceptionBoundary();
ManagerSerializesListMutationAgainstBackupWork();

Console.WriteLine("Active DataBackUp service checks passed.");

static void DailyRunIsOncePerDateAndResetsAfterRollover()
{
    var clock = new FakeClock(new DateTime(2026, 12, 14, 9, 7, 0), 20);
    var operations = new FakeOperations { CopyResult = true };
    var task = NewTask(clock, operations, mode: 0, hour: 9, minute: 7, compress: false);

    task.Run();
    Check(task.BackupCount == 1 && task.FailCount == 0, "daily exact-time run succeeds once");
    Check(operations.Calls.SequenceEqual([
        "exists:E:\\archive\\2026-12-14. 9- 7\\",
        "mkdir:E:\\archive\\2026-12-14. 9- 7\\",
        "copy:D:\\world\\:E:\\archive\\2026-12-14. 9- 7\\world"]),
        "daily copy target follows Delphi timestamp and leaf naming");

    clock.LocalNow = new DateTime(2026, 12, 14, 9, 7, 59);
    task.Run();
    Check(task.BackupCount == 1 && operations.Calls.Count == 3,
        "matching later callback in the same day is suppressed");

    clock.LocalNow = new DateTime(2026, 12, 15, 9, 6, 59);
    task.Run();
    Check(task.BackupCount == 1, "date rollover before the schedule resets the daily gate without backup");
    clock.LocalNow = new DateTime(2026, 12, 15, 9, 7, 0);
    task.Run();
    Check(task.BackupCount == 2 && operations.Calls.Count == 6,
        "next day's exact schedule runs after the date gate resets");
}

static void MidnightRolloverOccursAfterTheDueAttempt()
{
    var clock = new FakeClock(new DateTime(2026, 12, 14, 23, 59, 59), 1);
    var operations = new FakeOperations { CopyResult = true };
    var task = NewTask(clock, operations, mode: 0, hour: 0, minute: 0, compress: false);

    clock.LocalNow = new DateTime(2026, 12, 15, 0, 0, 0);
    task.Run();
    Check(task.BackupCount == 1, "midnight callback attempts the configured daily backup before date rollover");
    clock.LocalNow = new DateTime(2026, 12, 15, 0, 0, 1);
    task.Run();
    Check(task.BackupCount == 2,
        "source date-rollover ordering clears the daily gate after the midnight attempt");
}

static void IntervalIsStrictAndUsesFreshCommitTick()
{
    var clock = new FakeClock(new DateTime(2026, 12, 14, 10, 11, 12), 0,
        60_000, 60_001, 60_009, 120_009, 120_010, 120_020);
    var operations = new FakeOperations { ZipResult = true };
    var task = NewTask(clock, operations, mode: 1, hour: 0, minute: 1, compress: true);

    task.Run(); // exactly 60 seconds: strict > means no backup
    Check(operations.Calls.Count == 0, "interval equality is not due");
    task.Run(); // 60,001 ms: due; commit must sample 60,009 separately
    Check(task.BackupCount == 1, "interval starts only after strict threshold");
    Check(operations.Calls.SequenceEqual([
        "exists:E:\\archive\\2026-12-14.10-11\\",
        "mkdir:E:\\archive\\2026-12-14.10-11\\",
        "zip:D:\\world\\:E:\\archive\\2026-12-14.10-11\\world.ZIP"]),
        "interval zip target includes source leaf and .ZIP: " + string.Join(" | ", operations.Calls));

    task.Run(); // exactly 60,000 from the fresh 60,009 commit sample
    Check(task.BackupCount == 1, "next interval is measured from the second, commit-time tick sample");
    task.Run(); // 60,001 from the commit sample
    Check(task.BackupCount == 2, "one millisecond beyond the committed interval is due");
    Check(clock.TickReads == 7, "constructor, threshold, and both due commits use expected tick sampling");
}

static void StoppedAndCancelledRunsHaveNoSideEffects()
{
    var clock = new FakeClock(new DateTime(2026, 12, 14, 8, 30, 0), 7);
    var operations = new FakeOperations { ZipResult = true };
    var task = NewTask(clock, operations, mode: 0, hour: 8, minute: 30, compress: true);
    task.Start = false;
    task.Run();
    Check(operations.Calls.Count == 0, "stopped task performs no host operations");

    task.Start = true;
    using var cancelled = new CancellationTokenSource();
    cancelled.Cancel();
    Throws<OperationCanceledException>(() => task.Run(cancelled.Token));
    Check(operations.Calls.Count == 0 && task.BackupCount == 0 && task.FailCount == 0,
        "pre-cancelled timer callback leaves daily gate and host untouched");
    task.Run();
    Check(task.BackupCount == 1, "cancelled callback did not consume the daily run slot");
}

static void FalseDirectoryCreationResultDoesNotAbortBackup()
{
    var clock = new FakeClock(new DateTime(2026, 12, 14, 13, 2, 0), 1);
    var operations = new FakeOperations { CreateResult = false, ZipResult = true };
    var task = NewTask(clock, operations, mode: 0, hour: 13, minute: 2, compress: true);
    task.Run();
    Check(operations.Calls.Any(call => call.StartsWith("zip:", StringComparison.Ordinal)),
        "failed ForceDirectories result is ignored and ZIP operation still runs");
    Check(task.BackupCount == 1 && task.FailCount == 0,
        "successful ZIP is counted even when directory creation reported false");
}

static void FalseBackupResultsIncrementFailures()
{
    var zipClock = new FakeClock(new DateTime(2026, 12, 14, 14, 3, 0), 1);
    var zipFailure = new FakeOperations { ZipResult = false };
    var zipTask = NewTask(zipClock, zipFailure, 0, 14, 3, compress: true);
    zipTask.Run();
    Check(zipTask.BackupCount == 0 && zipTask.FailCount == 1,
        "ZIP false result increments failure count");

    var copyClock = new FakeClock(new DateTime(2026, 12, 14, 14, 3, 0), 1);
    var copyFailure = new FakeOperations { CopyResult = false };
    var copyTask = NewTask(copyClock, copyFailure, 0, 14, 3, compress: false);
    copyTask.Run();
    Check(copyTask.BackupCount == 0 && copyTask.FailCount == 1,
        "copy false result increments failure count");
}

static void ZipSetupExceptionPropagates()
{
    var clock = new FakeClock(new DateTime(2026, 12, 14, 15, 4, 0), 1);
    var operations = new FakeOperations { ZipException = new IOException("archive failure") };
    var task = NewTask(clock, operations, 0, 15, 4, compress: true);
    bool propagated = false;
    try { task.Run(); }
    catch (IOException) { propagated = true; }

    // The active Delphi ZipFile catches exceptions from VCLZip.Zip itself and returns false,
    // while failures in the host-owned setup/search boundary occur outside that catch. The
    // adapter contract maps the former to false; unrelated host/setup exceptions propagate.
    Check(propagated && task.BackupCount == 0 && task.FailCount == 0,
        "ZIP setup exception propagates before backup result accounting");
}

static void SystemIoZipAdapterStoresRecursiveFilesUsingVclZipNames()
{
    string root = CreateTestDirectory();
    try
    {
        string source = Path.Combine(root, "source");
        string child = Path.Combine(source, "one", "two");
        Directory.CreateDirectory(child);
        File.WriteAllText(Path.Combine(source, "root.txt"), "root contents");
        File.WriteAllText(Path.Combine(child, "nested.txt"), "nested contents");
        string archivePath = Path.Combine(root, "backup.zip");

        var adapter = new SystemIoCompressionZipDirectoryAdapter(new FakeOperations());
        try
        {
            Check(adapter.ZipDirectory(source, archivePath), "recursive directory ZIP succeeds");
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException("ZIP operation failed diagnostically.", exception);
        }

        using ZipArchive archive = ZipFile.OpenRead(archivePath);
        Check(archive.Entries.Select(entry => entry.FullName).Order(StringComparer.Ordinal)
                .SequenceEqual(["nested.txt", "root.txt"]),
            "VCLZip defaults flatten file paths and omit directory entries");
        Check(ReadEntry(archive, "root.txt") == "root contents" &&
              ReadEntry(archive, "nested.txt") == "nested contents",
            "recursive ZIP preserves each source file's content");
    }
    finally
    {
        Directory.Delete(root, recursive: true);
    }
}

static void SystemIoZipAdapterCreatesAnEmptyArchiveForAnEmptySource()
{
    string root = CreateTestDirectory();
    try
    {
        string source = Path.Combine(root, "empty");
        Directory.CreateDirectory(source);
        string archivePath = Path.Combine(root, "empty.zip");
        var adapter = new SystemIoCompressionZipDirectoryAdapter(new FakeOperations());

        Check(adapter.ZipDirectory(source, archivePath), "empty source directory ZIP succeeds");
        using ZipArchive archive = ZipFile.OpenRead(archivePath);
        Check(archive.Entries.Count == 0, "empty source creates an empty ZIP with no directory record");
    }
    finally
    {
        Directory.Delete(root, recursive: true);
    }
}

static void SystemIoZipAdapterMatchesTheDelphiZipExceptionBoundary()
{
    string root = CreateTestDirectory();
    try
    {
        string source = Path.Combine(root, "source");
        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "file.txt"), "payload");
        var adapter = new SystemIoCompressionZipDirectoryAdapter(new FakeOperations());

        string missingParentArchive = Path.Combine(root, "missing", "backup.zip");
        Check(!adapter.ZipDirectory(source, missingParentArchive),
            "archive-stage IO failure is caught and returned as false");
        Check(!File.Exists(missingParentArchive), "failed archive creation leaves no target ZIP");

        Directory.CreateDirectory(Path.Combine(source, "nested"));
        File.WriteAllText(Path.Combine(source, "nested", "file.txt"), "duplicate basename");
        string duplicateArchive = Path.Combine(root, "duplicate.zip");
        Check(!adapter.ZipDirectory(source, duplicateArchive),
            "flattened duplicate names fail at the caught archive boundary");
        Check(!File.Exists(duplicateArchive), "duplicate-name ZIP failure leaves no target archive");

        Throws<ArgumentNullException>(() => adapter.ZipDirectory(source, null!));
        Throws<ArgumentException>(() => adapter.ZipDirectory(source, "invalid\0archive.zip"));
    }
    finally
    {
        Directory.Delete(root, recursive: true);
    }
}

static string CreateTestDirectory()
{
    string path = Path.Combine(Path.GetTempPath(), "active-backup-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(path);
    return path;
}

static string ReadEntry(ZipArchive archive, string name)
{
    ZipArchiveEntry entry = archive.GetEntry(name) ?? throw new InvalidOperationException("Missing ZIP entry: " + name);
    using StreamReader reader = new(entry.Open(), Encoding.UTF8);
    return reader.ReadToEnd();
}

static void ManagerSerializesListMutationAgainstBackupWork()
{
    var clock = new FakeClock(new DateTime(2026, 12, 14, 16, 5, 0), 1);
    var operations = new FakeOperations { ZipResult = true, BlockZip = true };
    var task = NewTask(clock, operations, 0, 16, 5, compress: true);
    var manager = new ActiveDataBackupManager();
    manager.Add(task);
    manager.Start = true;

    Task run = Task.Run(() => manager.Run());
    Check(operations.ZipEntered.Wait(TimeSpan.FromSeconds(5)), "manager entered backup host operation");
    using var deleteStarted = new ManualResetEventSlim(false);
    Task<bool> delete = Task.Run(() =>
    {
        deleteStarted.Set();
        return manager.Delete("d:\\WORLD\\");
    });
    try
    {
        Check(deleteStarted.Wait(TimeSpan.FromSeconds(5)), "concurrent delete worker starts");
        Check(!delete.Wait(TimeSpan.FromMilliseconds(150)),
            "manager list mutation waits while Run owns the serialization boundary");
    }
    finally
    {
        operations.ReleaseZip.Set();
    }

    Check(run.Wait(TimeSpan.FromSeconds(5)), "manager Run releases lock when backup finishes");
    Check(delete.Wait(TimeSpan.FromSeconds(5)) && delete.Result && manager.Count == 0,
        "waiting delete completes after backup and removes the task");
}

static ActiveDataBackupTask NewTask(FakeClock clock, FakeOperations operations,
    byte mode, ushort hour, ushort minute, bool compress)
{
    var task = new ActiveDataBackupTask(clock, operations)
    {
        SourceDirectory = "D:\\world",
        DestinationDirectory = "E:\\archive",
        Mode = mode,
        Hour = hour,
        Minute = minute,
        IsCompress = compress,
        Start = true
    };
    return task;
}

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

sealed class FakeClock : IActiveDataBackupClock
{
    private readonly Queue<uint> _ticks;
    public FakeClock(DateTime localNow, params uint[] ticks) { LocalNow = localNow; _ticks = new Queue<uint>(ticks); }
    public DateTime LocalNow { get; set; }
    public int TickReads { get; private set; }
    public uint GetTickCount()
    {
        TickReads++;
        if (_ticks.Count == 0) throw new InvalidOperationException("Unexpected tick sample.");
        return _ticks.Dequeue();
    }
}

sealed class FakeOperations : IActiveDataBackupOperations
{
    public List<string> Calls { get; } = new();
    public bool DirectoryExistsResult { get; set; }
    public bool CreateResult { get; set; } = true;
    public bool CopyResult { get; set; }
    public bool ZipResult { get; set; }
    public Exception? ZipException { get; set; }
    public bool BlockZip { get; set; }
    public ManualResetEventSlim ZipEntered { get; } = new(false);
    public ManualResetEventSlim ReleaseZip { get; } = new(false);

    public bool DirectoryExists(string path) { Calls.Add("exists:" + path); return DirectoryExistsResult; }
    public bool CreateDirectories(string path) { Calls.Add("mkdir:" + path); return CreateResult; }
    public bool CopyDirectory(string sourceDirectory, string destinationDirectory)
    {
        Calls.Add("copy:" + sourceDirectory + ":" + destinationDirectory);
        return CopyResult;
    }
    public bool ZipDirectory(string sourceDirectory, string zipFilePath)
    {
        Calls.Add("zip:" + sourceDirectory + ":" + zipFilePath);
        if (BlockZip)
        {
            ZipEntered.Set();
            if (!ReleaseZip.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException("ZIP release not signalled.");
        }
        if (ZipException is not null) throw ZipException;
        return ZipResult;
    }
}
