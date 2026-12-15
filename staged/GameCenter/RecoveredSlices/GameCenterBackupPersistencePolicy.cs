namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

using GameCenter = GameOfGeeM2.CSharp.GameCenter;

/// <summary>
/// Applies the property semantics of Delphi <c>TBackUpTask</c> at the
/// persistence boundary.  Its SourceDirectory and DestDirectory setters call
/// <c>IncludeTrailingPathDelimiter</c> whenever a non-empty path is assigned;
/// a row loaded from BackList.txt therefore acquires a trailing separator and
/// writes it back on the next save.
/// </summary>
public static class GameCenterBackupPersistencePolicy
{
    /// <summary>Normalizes one loaded or edited row without changing empty paths.</summary>
    public static void NormalizeTask(GameCenter.GameCenterBackupTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        task.SourceDirectory = IncludeTrailingPathDelimiter(task.SourceDirectory);
        task.DestDirectory = IncludeTrailingPathDelimiter(task.DestDirectory);
    }

    /// <summary>Normalizes every row in load order, preserving list identity and order.</summary>
    public static void NormalizeTasks(IEnumerable<GameCenter.GameCenterBackupTask> tasks)
    {
        ArgumentNullException.ThrowIfNull(tasks);
        foreach (GameCenter.GameCenterBackupTask task in tasks)
            NormalizeTask(task);
    }

    /// <summary>
    /// Matches SysUtils.IncludeTrailingPathDelimiter for the accepted Windows
    /// delimiters.  Delphi leaves an empty string empty and does not convert a
    /// forward slash that is already present at the end of a path.
    /// </summary>
    public static string IncludeTrailingPathDelimiter(string? path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (path.Length == 0 || path[^1] is '\\' or '/') return path;
        return path + "\\";
    }
}
