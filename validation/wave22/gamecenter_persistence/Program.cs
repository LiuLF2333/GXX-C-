using GameCenter = GameOfGeeM2.CSharp.GameCenter;
using GameCenterPolicy = GameOfGeeM2.CSharp.GameCenter.RecoveredSlices.GameCenterBackupPersistencePolicy;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

Check(GameCenterPolicy.IncludeTrailingPathDelimiter(string.Empty) == string.Empty,
    "empty paths stay empty");
Check(GameCenterPolicy.IncludeTrailingPathDelimiter(@"C:\Game") == @"C:\Game\",
    "backslash is appended to a non-empty path");
Check(GameCenterPolicy.IncludeTrailingPathDelimiter(@"C:\Game\") == @"C:\Game\",
    "existing backslash is preserved");
Check(GameCenterPolicy.IncludeTrailingPathDelimiter(@"C:/Game/") == @"C:/Game/",
    "existing forward slash is preserved");

var task = new GameCenter.GameCenterBackupTask
{
    SourceDirectory = @"D:\MirServer",
    DestDirectory = @"D:\Backup/",
    Hour = 6,
    Minute = 0,
    Mode = 1,
    Start = true,
    IsCompress = true
};
GameCenterPolicy.NormalizeTask(task);
Check(task.SourceDirectory == @"D:\MirServer\", "source setter semantics are restored");
Check(task.DestDirectory == @"D:\Backup/", "mixed separator destination is preserved");

var tasks = new List<GameCenter.GameCenterBackupTask>
{
    new() { SourceDirectory = @"C:\A", DestDirectory = @"C:\B" },
    new() { SourceDirectory = string.Empty, DestDirectory = string.Empty }
};
GameCenterPolicy.NormalizeTasks(tasks);
Check(tasks[0].SourceDirectory.EndsWith("\\", StringComparison.Ordinal) &&
      tasks[0].DestDirectory.EndsWith("\\", StringComparison.Ordinal),
    "normalization preserves list order and applies both fields");
Check(tasks[1].SourceDirectory.Length == 0 && tasks[1].DestDirectory.Length == 0,
    "empty task paths remain empty for incomplete-row filtering");

Console.WriteLine("GameCenter backup persistence checks passed.");
