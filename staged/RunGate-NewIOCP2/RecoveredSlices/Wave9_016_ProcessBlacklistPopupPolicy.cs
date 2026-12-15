namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

/// <summary>Exact popup transition expressed by TFrmProcessBlacklist.pmDeletePopup.</summary>
public readonly record struct ProcessBlacklistDeletePopupState(bool DeleteItemVisible, bool CancelOpening);

public static class Wave9_016_ProcessBlacklistPopupPolicy
{
    public static ProcessBlacklistDeletePopupState GetState(bool hasSelectedItem, bool selectedItemHasData)
    {
        // Delphi hides only the menu item and exits; it does not cancel the
        // popup itself when there is no selected row or its Data pointer is nil.
        return new ProcessBlacklistDeletePopupState(hasSelectedItem && selectedItemHasData, CancelOpening: false);
    }
}
