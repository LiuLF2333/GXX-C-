namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// The target-retention gate from THeroObject.Run after movement/follow decisions. The
/// coordinate predicate is injected so this slice reuses the existing HeroBehavior range
/// implementation instead of copying CheckInMasterRange's geometry or global configuration.
/// </summary>
public static class HeroRangePolicy
{
    /// <summary>
    /// Returns true when the run loop should clear its current target because it lies outside
    /// the configured master screen. The source applies this only when this tick's range check
    /// is enabled, a target exists, and the hero is neither protecting nor explicitly targeting.
    /// </summary>
    public static bool ShouldDiscardAutonomousTarget(
        bool checkMasterRangeThisTick,
        bool hasCurrentTarget,
        bool protectStatus,
        bool explicitTargetMode,
        int targetX,
        int targetY,
        Func<int, int, bool> isInMasterRange)
    {
        ArgumentNullException.ThrowIfNull(isInMasterRange);
        if (!checkMasterRangeThisTick || !hasCurrentTarget || protectStatus || explicitTargetMode)
            return false;

        return !isInMasterRange(targetX, targetY);
    }
}
