namespace GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

/// <summary>
/// Captures the legacy cursor effect of Delphi TFixedMemoryPool.FreeMemory.
/// The routine unlinks and marks the node free but does not change FPollMemNode;
/// consequently a cursor on that node becomes the end iterator. The production
/// managed pool preserves this behavior.
/// </summary>
public static class Wave9_069_FreeCurrentCursorPolicy
{
    public static T? CursorAfterFree<T>(T? currentCursor, T freedNode) where T : class => currentCursor;

    public static bool IsEnd<T>(T? cursor, Func<T, bool> isInUse) where T : class =>
        cursor is null || !isInUse(cursor);
}
