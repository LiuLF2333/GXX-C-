using GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

var initiallyDisabled = Wave8_048_RouteListClickSelectionPolicy.ApplyClick(
    hasSelection: false, editEnabled: false, deleteEnabled: false);
Assert(!initiallyDisabled.EditEnabled && !initiallyDisabled.DeleteEnabled,
    "An empty-list click must preserve disabled buttons.");

var selected = Wave8_048_RouteListClickSelectionPolicy.ApplyClick(
    hasSelection: true, editEnabled: false, deleteEnabled: false);
Assert(selected.EditEnabled && selected.DeleteEnabled,
    "A selected route enables both buttons.");

var deselectedAfterPriorSelection = Wave8_048_RouteListClickSelectionPolicy.ApplyClick(
    hasSelection: false, editEnabled: selected.EditEnabled, deleteEnabled: selected.DeleteEnabled);
Assert(deselectedAfterPriorSelection.EditEnabled && deselectedAfterPriorSelection.DeleteEnabled,
    "A click with no selection returns before changing the prior enabled state.");

Console.WriteLine("Wave8/048 RouteListClickSelectionPolicy: passed");

static void Assert(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
