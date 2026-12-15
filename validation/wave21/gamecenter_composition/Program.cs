using GameCenter = GameOfGeeM2.CSharp.GameCenter;
using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

if (!OperatingSystem.IsWindows())
    throw new PlatformNotSupportedException("The GameCenter backup host is a WinForms Windows adapter.");

var rows = new List<GameCenter.GameCenterBackupTask>
{
    new() { SourceDirectory = "source-a", DestDirectory = "dest-a", Mode = 1, Start = true }
};
var clock = new FakeClock();
var operations = new FakeOperations();
using (var composition = new GameCenterBackupComposition(rows, clock, operations))
{
    Check(!composition.Started, "composition starts stopped");
    var active = composition.EnsureCreated();
    Check(active.Tasks.Count == 1 && !active.Start, "lazy creation maps initial rows");

    composition.Start();
    Check(composition.Started && active.Interval == 1000, "start enables one-second timer");

    rows[0].Minute = 3;
    var second = new GameCenter.GameCenterBackupTask
    {
        SourceDirectory = "source-b", DestDirectory = "dest-b", Mode = 1, Start = false
    };
    rows.Add(second);
    composition.Synchronize();
    Check(active.Tasks.Count == 2, "new rows attach to active manager");
    Check(active.Tasks[0].Minute == 3, "edited row updates active schedule");

    rows.RemoveAt(0);
    composition.Synchronize();
    Check(active.Tasks.Count == 1 && ReferenceEquals(active.Tasks[0], second), "removed rows detach");

    composition.Clear();
    Check(rows.Count == 0 && active.Tasks.Count == 0 && !composition.Started, "clear stops and clears both lists");
}

var disposed = new GameCenterBackupComposition(new List<GameCenter.GameCenterBackupTask>(), clock, operations);
disposed.Dispose();
try
{
    disposed.Start();
    throw new Exception("disposed composition accepted Start");
}
catch (ObjectDisposedException)
{
}

Console.WriteLine("GameCenter backup composition checks passed");

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

sealed class FakeClock : IActiveDataBackupClock
{
    public DateTime LocalNow { get; set; } = new(2026, 12, 14, 9, 0, 0);
    public uint GetTickCount() => 0;
}

sealed class FakeOperations : IActiveDataBackupOperations
{
    public bool DirectoryExists(string path) => true;
    public bool CreateDirectories(string path) => true;
    public bool CopyDirectory(string sourceDirectory, string destinationDirectory) => true;
    public bool ZipDirectory(string sourceDirectory, string zipFilePath) => true;
}
