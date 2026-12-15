namespace GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

/// <summary>Preserves TfrmRouteManage.ListViewRouteClick's sticky button state.</summary>
public static class Wave8_048_RouteListClickSelectionPolicy
{
    /// <summary>
    /// Delphi returns immediately when no route is selected. A selected route enables
    /// both buttons; an empty-space click does not disable buttons previously enabled.
    /// </summary>
    public static (bool EditEnabled, bool DeleteEnabled) ApplyClick(
        bool hasSelection,
        bool editEnabled,
        bool deleteEnabled)
    {
        return hasSelection ? (true, true) : (editEnabled, deleteEnabled);
    }
}
