namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Snapshot of the inputs read by THumMon.CheckRestrictRange and
/// CheckTargetRestrictRange. Coordinates are map-cell integer coordinates.
/// </summary>
public readonly record struct HumanMonsterRangeContext(
    bool HasMaster,
    bool ProtectMode,
    int ProtectRange,
    int HomeX,
    int HomeY,
    int CurrentX,
    int CurrentY,
    bool LockAttack,
    bool HasTarget,
    int TargetX,
    int TargetY);

/// <summary>
/// Exact policy slice for the home-return and target-selection range guards in
/// ObjSmartMon.pas. The guard uses independent X and Y limits (a square/Chebyshev
/// range), requires protect mode and no master, and treats LockAttack as a range
/// violation. The host supplies the state snapshot; this type owns the policy.
/// </summary>
public static class HumanMonsterRangePolicy
{
    /// <summary>Equivalent to THumMon.CheckRestrictRange.</summary>
    public static bool ShouldReturnToHome(in HumanMonsterRangeContext state)
    {
        if (state.HasMaster || !state.ProtectMode) return false;
        return IsCoordinateOutside(state.HomeX, state.HomeY, state.CurrentX, state.CurrentY,
                   state.ProtectRange) || state.LockAttack;
    }

    /// <summary>Equivalent to THumMon.CheckTargetRestrictRange.</summary>
    public static bool IsTargetOutsideProtectedRange(in HumanMonsterRangeContext state)
    {
        if (state.HasMaster || !state.HasTarget || !state.ProtectMode) return false;
        return IsCoordinateOutside(state.HomeX, state.HomeY, state.TargetX, state.TargetY,
                   state.ProtectRange) || state.LockAttack;
    }

    private static bool IsCoordinateOutside(int originX, int originY, int x, int y, int range) =>
        Math.Abs((long)originX - x) > range || Math.Abs((long)originY - y) > range;
}
