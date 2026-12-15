namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Preserves TSafeAreaManager.Clear ownership order without tying the policy to
/// a managed safe-area object hierarchy. Delphi TList owns the area's lifetime.
/// </summary>
public static class SafeAreaOwnershipPolicy
{
    /// <summary>
    /// Releases each slot in its original order and clears the owning list only
    /// after every release succeeds. A nil slot is passed through, corresponding
    /// to Delphi's nil-safe TObject.Free call. The loop bound is captured before
    /// releasing because Delphi evaluates the for-loop's upper bound once.
    /// </summary>
    public static void Clear<T>(IList<T?> ownedItems, Action<T?> release) where T : class
    {
        ArgumentNullException.ThrowIfNull(ownedItems);
        ArgumentNullException.ThrowIfNull(release);

        int lastIndex = ownedItems.Count - 1;
        for (int index = 0; index <= lastIndex; index++)
            release(ownedItems[index]);

        ownedItems.Clear();
    }
}
