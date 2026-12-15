namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Source-order policy for the OR-condition loop in HandleNpcCmds. Delphi
/// consults the plugin hook only when the command code is outside the built-in
/// table; a valid but unassigned slot leaves the current (initially false)
/// Boolean untouched. The minimum-true-count loop has a different fallback.
/// </summary>
public static class Wave9_099_NpcConditionDispatchPolicy
{
    public static bool Dispatch(
        int commandCode,
        int maxCommandCode,
        bool handlerAssigned,
        bool pluginAvailable,
        bool currentResult,
        Func<bool>? handler,
        Func<bool>? pluginHook)
    {
        if (maxCommandCode <= 1)
            throw new ArgumentOutOfRangeException(nameof(maxCommandCode));

        if (commandCode >= 1 && commandCode < maxCommandCode)
        {
            if (handlerAssigned)
                return (handler ?? throw new ArgumentNullException(nameof(handler)))();

            return currentResult;
        }

        if (pluginAvailable)
            return (pluginHook ?? throw new ArgumentNullException(nameof(pluginHook)))();

        return currentResult;
    }
}
