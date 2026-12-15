namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>The three M2Locker callers have subtly different wrapper diagnostics.</summary>
public enum M2LockWrapperKind
{
    SafeList,
    SafeStringList,
    CriticalSection
}

/// <summary>Mutable fields kept by a Delphi TSafeList/TSafeStringList/TM2CriticalSection.</summary>
public sealed class M2LockWrapperState(string name)
{
    public string Name { get; } = name ?? string.Empty;
    public bool IsLock { get; set; }
    public int Locker { get; set; }
    public int LockerId { get; set; }
}

/// <summary>
/// Ports the lock wrapper methods from M2Locker.pas. The atomic packed-state
/// operations are supplied by the host, allowing this policy to preserve the
/// source's wrapper-specific state and diagnostic ordering independently.
/// </summary>
public static class M2LockerWrapperPolicy
{
    public static void LockRead(
        M2LockWrapperKind kind,
        M2LockWrapperState state,
        int lockId,
        Func<bool> beginRead,
        Action<string> diagnostic)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(beginRead);
        ArgumentNullException.ThrowIfNull(diagnostic);

        state.IsLock = true;
        if (beginRead())
        {
            state.LockerId = lockId;
            return;
        }

        // TSafeList's failed read diagnostic is commented out in the source.
        if (kind != M2LockWrapperKind.SafeList)
            diagnostic(FormatDeadlock(state, lockId));
    }

    public static void LockWrite(
        M2LockWrapperState state,
        int lockId,
        Func<bool> beginWrite,
        Action<string> diagnostic)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(beginWrite);
        ArgumentNullException.ThrowIfNull(diagnostic);

        state.IsLock = true;
        if (beginWrite())
        {
            state.LockerId = lockId;
            return;
        }

        diagnostic(FormatDeadlock(state, lockId));
    }

    public static void UnlockRead(
        M2LockWrapperKind kind,
        M2LockWrapperState state,
        Action endRead)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(endRead);

        endRead();
        if (kind != M2LockWrapperKind.SafeList)
            state.LockerId = 0;
        state.IsLock = false;
    }

    public static void UnlockWrite(M2LockWrapperState state, Action endWrite)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(endWrite);

        endWrite();
        state.LockerId = 0;
        state.IsLock = false;
    }

    private static string FormatDeadlock(M2LockWrapperState state, int lockId) =>
        string.Concat("发现死锁:", state.Name, "; ", state.LockerId, ", ", lockId);
}
