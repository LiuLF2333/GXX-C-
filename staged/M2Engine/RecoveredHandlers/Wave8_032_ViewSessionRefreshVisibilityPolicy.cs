namespace GameOfGeeM2.CSharp.M2Engine.RecoveredHandlers;

/// <summary>
/// Preserves the outer visibility and lock-finalization order of
/// TfrmViewSession.RefGridSession. In Delphi, grid visibility is restored only
/// after the try/finally completes successfully; an exception leaves it hidden.
/// </summary>
public static class ViewSessionRefreshVisibilityPolicy
{
    public static void Refresh(
        Action setStatus,
        Action hideGrid,
        Action clearFirstDataRow,
        Action lockSessions,
        Action refreshRows,
        Action unlockSessions,
        Action showGrid)
    {
        ArgumentNullException.ThrowIfNull(setStatus);
        ArgumentNullException.ThrowIfNull(hideGrid);
        ArgumentNullException.ThrowIfNull(clearFirstDataRow);
        ArgumentNullException.ThrowIfNull(lockSessions);
        ArgumentNullException.ThrowIfNull(refreshRows);
        ArgumentNullException.ThrowIfNull(unlockSessions);
        ArgumentNullException.ThrowIfNull(showGrid);

        setStatus();
        hideGrid();
        clearFirstDataRow();
        lockSessions();
        try
        {
            refreshRows();
        }
        finally
        {
            unlockSessions();
        }

        showGrid();
    }
}
