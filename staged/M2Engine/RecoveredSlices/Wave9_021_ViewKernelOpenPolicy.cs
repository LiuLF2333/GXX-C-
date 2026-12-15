namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Preserves Delphi's straight-line Open handler: if ShowModal raises, the
/// timer remains enabled because the source has no try/finally block.
/// </summary>
public static class Wave9_021_ViewKernelOpenPolicy
{
    public static TResult Execute<TResult>(Action<bool> setTimerEnabled, Func<TResult> showModal)
    {
        ArgumentNullException.ThrowIfNull(setTimerEnabled);
        ArgumentNullException.ThrowIfNull(showModal);

        setTimerEnabled(true);
        TResult result = showModal();
        setTimerEnabled(false);
        return result;
    }
}
