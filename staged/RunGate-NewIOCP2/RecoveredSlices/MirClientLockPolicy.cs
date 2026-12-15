namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

/// <summary>
/// Timer and packet gate around TMirClientContext.LockUser/UnLockUser.
///
/// The Delphi source compares DWORD ticks directly (>= and <=); it does not
/// use elapsed-time subtraction here. Consequently these methods deliberately
/// preserve unsigned numeric comparisons, including the source's behavior at
/// DWORD wrap. The unlock callback should invoke the existing UnLockUser path,
/// which clears the lock, sends the unlock message, then updates the saved lock
/// list in that order.
/// </summary>
public static class MirClientLockPolicy
{
    /// <summary>
    /// Mirrors the periodic expiry check: locked AND now >= unlockTick invokes
    /// UnLockUser exactly once. Returns true iff the callback was invoked.
    /// </summary>
    public static bool TryExpire(uint now, bool isLocked, uint unlockTick, Action unlockUser)
    {
        ArgumentNullException.ThrowIfNull(unlockUser);
        if (!isLocked || now < unlockTick)
            return false;

        unlockUser();
        return true;
    }

    /// <summary>
    /// Mirrors the later client-packet gate: while locked through the inclusive
    /// unlock tick, every packet is dropped except CM_SOFTCLOSE. The caller
    /// supplies the current state after running TryExpire, as the original
    /// context can be unlocked between those two points in the processing loop.
    /// </summary>
    public static bool ShouldDropClientPacket(
        bool isLocked,
        uint now,
        uint unlockTick,
        ushort messageIdent,
        ushort softCloseIdent)
        => isLocked && now <= unlockTick && messageIdent != softCloseIdent;
}
