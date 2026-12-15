using GameCenter = GameOfGeeM2.CSharp.GameCenter;
using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

if (!OperatingSystem.IsWindows())
    throw new PlatformNotSupportedException("GameCenter timer host requires Windows Forms.");

var clock = new FakeClock
{
    LocalNow = new DateTime(2026, 12, 14, 9, 0, 0),
    Tick = 1000
};
var operations = new FakeOperations();
var row = new GameCenter.GameCenterBackupTask
{
    SourceDirectory = "source", DestDirectory = "destination", Mode = 1,
    Hour = 0, Minute = 0, Start = true, IsCompress = false
};
var rows = new List<GameCenter.GameCenterBackupTask> { row };
using var host = new ActiveDataBackupWinFormsHost(rows, clock, operations);
Check(host.Interval == 1000, "active backup timer interval is one second");
Check(!host.Start, "timer starts disabled");

// RunTick is the deterministic equivalent of the WinForms Timer.Tick callback.
host.Start = true;
clock.Tick = 61_001; // elapsed > one-minute default interval? Hour/minute are 0, so interval is 0.
host.RunTick();
Check(operations.CopyCalls == 1, "enabled timer dispatches exactly one task run");
Check(row.BackupCount == 1 && row.FailCount == 0, "timer callback maps task counters back to persisted row");

host.Start = false;
clock.Tick += 100_000;
host.RunTick();
Check(operations.CopyCalls == 1, "disabled timer does not dispatch backup work");

Console.WriteLine("GameCenter timer dispatch checks passed");

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

sealed class FakeClock : IActiveDataBackupClock
{
    public DateTime LocalNow { get; set; }
    public uint Tick { get; set; }
    public uint GetTickCount() => Tick;
}

sealed class FakeOperations : IActiveDataBackupOperations
{
    public int CopyCalls { get; private set; }
    public bool DirectoryExists(string path) => true;
    public bool CreateDirectories(string path) => true;
    public bool CopyDirectory(string sourceDirectory, string destinationDirectory)
    {
        CopyCalls++;
        return true;
    }
    public bool ZipDirectory(string sourceDirectory, string zipFilePath) => true;
}
