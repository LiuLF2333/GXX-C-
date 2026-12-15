namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>
/// Path rules used by the GameCenter backup configuration migration.
/// Delphi's GenBackupConfig replaces the old game-directory prefix only when
/// both backup paths are rooted below that directory.  The comparison is
/// case-insensitive and keeps the remainder of the path byte-for-byte.
/// </summary>
public static class GameCenterBackupPathRebasePolicy
{
    public const string InvalidPathMessage = "请检查备份路径配置是否正确";

    public static bool TryRebasePrefix(
        string value,
        string oldGameDirectory,
        string newGameDirectory,
        out string rebased)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(oldGameDirectory);
        ArgumentNullException.ThrowIfNull(newGameDirectory);

        if (oldGameDirectory.Length == 0 ||
            !value.StartsWith(oldGameDirectory, StringComparison.OrdinalIgnoreCase))
        {
            rebased = value;
            return false;
        }

        rebased = newGameDirectory + value[oldGameDirectory.Length..];
        return true;
    }

    /// <summary>
    /// Rebases backup tasks in list order.  The task objects are mutated as
    /// Delphi mutates its TBackUpTask instances; callers can observe the
    /// successfully rebased prefix when a later task is invalid.
    /// </summary>
    public static bool TryRebaseBackupTasks(
        IList<GameCenterBackupTask> tasks,
        string oldGameDirectory,
        string newGameDirectory,
        out int failedTaskIndex)
    {
        ArgumentNullException.ThrowIfNull(tasks);
        failedTaskIndex = -1;
        if (oldGameDirectory.Length == 0)
        {
            // Delphi only reaches the old-directory guard inside the task
            // loop; an empty backup list therefore still writes an empty file.
            failedTaskIndex = tasks.Count == 0 ? -1 : 0;
            return tasks.Count == 0;
        }

        for (var index = 0; index < tasks.Count; index++)
        {
            var task = tasks[index] ?? throw new ArgumentException("Task list contains null.", nameof(tasks));
            if (!TryRebasePrefix(task.SourceDirectory, oldGameDirectory, newGameDirectory, out var source))
            {
                failedTaskIndex = index;
                return false;
            }

            task.SourceDirectory = source;
            if (!TryRebasePrefix(task.DestDirectory, oldGameDirectory, newGameDirectory, out var destination))
            {
                failedTaskIndex = index;
                return false;
            }

            task.DestDirectory = destination;
        }

        return true;
    }

    /// <summary>Rebases ClearServer path entries using the same prefix rule as Delphi.</summary>
    public static void RebaseClearServerEntries(
        IList<string> entries,
        string oldGameDirectory,
        string newGameDirectory)
    {
        ArgumentNullException.ThrowIfNull(entries);
        for (var index = 0; index < entries.Count; index++)
            entries[index] = RebaseClearServerEntry(entries[index], oldGameDirectory, newGameDirectory);
    }

    /// <summary>
    /// Applies the exact ClearServer branch from Delphi GenBackupConfig.  The
    /// Pascal code does not guard an empty old directory for these entries:
    /// <c>LeftStr(value, 0)</c> compares equal and the new directory is
    /// prepended.  Backup tasks use <see cref="TryRebasePrefix"/> and retain
    /// their separate empty-old-directory validation.
    /// </summary>
    public static string RebaseClearServerEntry(
        string value,
        string oldGameDirectory,
        string newGameDirectory)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(oldGameDirectory);
        ArgumentNullException.ThrowIfNull(newGameDirectory);

        if (oldGameDirectory.Length == 0)
            return newGameDirectory + value;

        return TryRebasePrefix(value, oldGameDirectory, newGameDirectory, out var rebased)
            ? rebased
            : value;
    }

    /// <summary>
    /// Implements btnSetPathClick's StringReplace(..., rfIgnoreCase) rule.
    /// This intentionally replaces every occurrence, rather than only a root
    /// prefix, because that is the behavior of Delphi's StringReplace call.
    /// </summary>
    public static string ReplaceGameDirectory(
        string value,
        string oldGameDirectory,
        string newGameDirectory)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(oldGameDirectory);
        ArgumentNullException.ThrowIfNull(newGameDirectory);
        if (oldGameDirectory.Length == 0) return value;

        var result = value;
        var offset = 0;
        while (offset <= result.Length - oldGameDirectory.Length)
        {
            var relative = result.IndexOf(oldGameDirectory, offset, StringComparison.OrdinalIgnoreCase);
            if (relative < 0) break;
            result = result.Remove(relative, oldGameDirectory.Length)
                .Insert(relative, newGameDirectory);
            offset = relative + newGameDirectory.Length;
        }

        return result;
    }
}
