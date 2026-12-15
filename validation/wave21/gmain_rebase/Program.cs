using GameOfGeeM2.CSharp.GameCenter;

PrefixReplacementIsCaseInsensitiveAndPreservesRemainder();
TaskMigrationRequiresBothPathsUnderOldRoot();
TaskMigrationMutatesEarlierTasksBeforeLaterFailure();
EmptyOldRootFailsWhenTasksExist();
ClearServerUsesRootOnlyRebase();
SetupPathReplacementReplacesEveryOccurrence();

Console.WriteLine("GameCenter GMain backup rebase checks passed.");

static void PrefixReplacementIsCaseInsensitiveAndPreservesRemainder()
{
    Check(GameCenterBackupPathRebasePolicy.TryRebasePrefix(
        @"d:\MirServer\DB\", @"D:\MirServer\", @"E:\Game\", out var value),
        "prefix is accepted case-insensitively");
    Check(value == @"E:\Game\DB\", "prefix replacement preserves suffix");
}

static void TaskMigrationRequiresBothPathsUnderOldRoot()
{
    var tasks = new List<GameCenterBackupTask>
    {
        new() { SourceDirectory = @"D:\MirServer\A", DestDirectory = @"D:\MirServer\B" }
    };
    Check(GameCenterBackupPathRebasePolicy.TryRebaseBackupTasks(
        tasks, @"D:\MirServer\", @"E:\Game\", out var failed) && failed == -1,
        "valid task is rebased");
    Check(tasks[0].SourceDirectory == @"E:\Game\A" && tasks[0].DestDirectory == @"E:\Game\B",
        "source and destination are both rebased");

    tasks[0].DestDirectory = @"C:\outside";
    Check(!GameCenterBackupPathRebasePolicy.TryRebaseBackupTasks(
        tasks, @"D:\MirServer\", @"E:\Game\", out failed) && failed == 0,
        "destination outside old root fails");
}

static void TaskMigrationMutatesEarlierTasksBeforeLaterFailure()
{
    var tasks = new List<GameCenterBackupTask>
    {
        new() { SourceDirectory = @"D:\MirServer\A", DestDirectory = @"D:\MirServer\B" },
        new() { SourceDirectory = @"C:\outside", DestDirectory = @"D:\MirServer\C" }
    };
    Check(!GameCenterBackupPathRebasePolicy.TryRebaseBackupTasks(
        tasks, @"D:\MirServer\", @"E:\Game\", out var failed) && failed == 1,
        "later invalid task reports its index");
    Check(tasks[0].SourceDirectory == @"E:\Game\A" && tasks[0].DestDirectory == @"E:\Game\B",
        "earlier task remains mutated like Delphi object iteration");
    Check(tasks[1].SourceDirectory == @"C:\outside", "failing source is left unchanged");
}

static void EmptyOldRootFailsWhenTasksExist()
{
    var tasks = new List<GameCenterBackupTask> { new() };
    Check(!GameCenterBackupPathRebasePolicy.TryRebaseBackupTasks(tasks, "", @"E:\Game\", out var failed)
          && failed == 0, "empty old root fails nonempty task list");
}

static void ClearServerUsesRootOnlyRebase()
{
    var entries = new List<string> { @"D:\MirServer\A", @"C:\outside\D:\MirServer\B" };
    GameCenterBackupPathRebasePolicy.RebaseClearServerEntries(entries, @"D:\MirServer\", @"E:\Game\");
    Check(entries[0] == @"E:\Game\A", "clear entry root is rebased");
    Check(entries[1] == @"C:\outside\D:\MirServer\B", "non-root clear entry is preserved");
}

static void SetupPathReplacementReplacesEveryOccurrence()
{
    var value = GameCenterBackupPathRebasePolicy.ReplaceGameDirectory(
        @"D:\MirServer\A;d:\mirserver\B", @"D:\MirServer\", @"E:\Game\");
    Check(value == @"E:\Game\A;E:\Game\B", "btnSetPath uses case-insensitive global replacement");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
