namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>
/// Models the Delphi TList drain used by TShowComponent: the newest entry wins, and the entire
/// queue is cleared even when that entry is nil. The current managed worker rejects null entries.
/// </summary>
public static class Wave8_082_ShowComponentQueuePolicy
{
    public static IInspectableComponent? TakeLatestAndClear(IList<IInspectableComponent?> pending)
    {
        ArgumentNullException.ThrowIfNull(pending);
        if (pending.Count == 0)
            return null;

        IInspectableComponent? latest = pending[pending.Count - 1];
        pending.Clear();
        return latest;
    }
}
