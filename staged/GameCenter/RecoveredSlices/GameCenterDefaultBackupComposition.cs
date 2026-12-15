namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

using GameCenter = GameOfGeeM2.CSharp.GameCenter;

/// <summary>
/// Binds the source-backed default-row policy to a host-owned persisted row list.
/// Delphi adds the two rows only when BackList.txt is empty; this adapter keeps that
/// condition explicit so UI hosts can refresh their list view and persist the rows.
/// </summary>
public static class GameCenterDefaultBackupComposition
{
    /// <summary>
    /// Adds the Delphi default database and LoginSrv rows when <paramref name="rows"/>
    /// is empty. Returns <c>true</c> only when rows were added.
    /// </summary>
    public static bool EnsureDefaults(
        GameCenter.GameCenterConfig config,
        string executableDirectory,
        IList<GameCenter.GameCenterBackupTask> rows,
        Action? refresh = null,
        Action? persist = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(executableDirectory);
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count != 0) return false;

        foreach (GameCenter.GameCenterBackupTask task in
                 GameCenterDefaultBackupTaskPolicy.Create(config, executableDirectory))
            rows.Add(task);

        // Delphi calls RefBackListToView before SaveBackList.
        refresh?.Invoke();
        persist?.Invoke();
        return true;
    }
}
