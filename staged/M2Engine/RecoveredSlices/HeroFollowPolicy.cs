using System;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public readonly record struct HeroFollowPoint(int X, int Y);

public sealed class HeroFollowMaster
{
    public required object MapIdentity { get; set; }
    public required string MapName { get; init; }
    public int X { get; set; }
    public int Y { get; set; }
    public byte Direction { get; set; }
}

/// <summary>
/// Mutable state that THeroObject.FollowMaster reads or writes. FMovePoints is the
/// six-entry movement-history ring used after a forced map transfer.
/// </summary>
public sealed class HeroFollowState
{
    public required object MapIdentity { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public byte Direction { get; set; }
    public HeroFollowMaster? Master { get; set; }
    public bool LoggedOut { get; set; }
    public int AttackMode { get; set; }
    public bool NoMoveOnSleep { get; set; }
    public bool ProtectStatus { get; set; }
    public int ProtectTargetX { get; set; }
    public int ProtectTargetY { get; set; }
    public int TargetX { get; set; } = -1;
    public int TargetY { get; set; } = -1;
    public bool HasTargetMode { get; set; }
    public bool HasTarget { get; set; }
    public bool FollowMasterWithDifferentScreen { get; set; }
    public uint TickCount { get; set; }
    public uint MoveTimeTick { get; set; }
    public int LastDirection { get; set; }
    public byte LastMovementDirection { get; set; }
    public int MoveIndex { get; set; }
    public int MovePathCount { get; set; }
    public HeroFollowPoint[] MovePoints { get; } = new HeroFollowPoint[6];
    public int MovePointIndex { get; set; }

    public bool HeroPickupEnabled { get; set; }
    public bool SelfAutoPickup { get; set; }
    public bool SelfAutoPickAll { get; set; }
    public bool SelfAutoPickPlayerDrop { get; set; }
    public bool SelfAutoPickPlayerScatter { get; set; }
    public uint SelfAutoPickScatterTime { get; set; }
    public int SelfAutoPickupRange { get; set; }
    public bool SelfAutoPickupNeedsClientKey { get; set; }
    public bool ClientPickupKeyAvailable { get; set; }
}

/// <summary>
/// Required bridge to the actor/map/movement services used by the source method.
/// TryGotoMasterPath represents the nested Delphi GotoMasterXY helper, including its
/// oscillation detection, direction-specific run/walk candidate order and last-dir
/// mutation. Map identity is pointer identity in Delphi and reference identity here.
/// </summary>
public interface IHeroFollowRuntime
{
    bool IsRangePickupDisabled(HeroFollowState hero);
    HeroFollowPoint GetMasterBackPosition(HeroFollowMaster master);
    bool CanWalk(object mapIdentity, HeroFollowPoint point, bool ignoreOccupants);
    bool TryGetNextPosition(HeroFollowMaster master, int direction, out HeroFollowPoint point);
    void DeleteTarget(HeroFollowState hero);
    void SpaceMove(HeroFollowState hero, string mapName, HeroFollowPoint point, int range);
    void ResetTemporaryMoveStatus(HeroFollowState hero);
    bool PickRangeItem(HeroFollowState hero, bool pickAll, bool playerDrop, bool playerScatter, uint scatterTime);
    bool StartPickUpItem(HeroFollowState hero, bool playerDrop, bool playerScatter, uint scatterTime);
    uint GetMoveTime(HeroFollowState hero);
    bool TryGotoMasterPath(HeroFollowState hero, ref HeroFollowPoint target);
    bool TryGetGotoStep(HeroFollowState hero, int direction, out HeroFollowPoint target);
    void SetTargetPosition(HeroFollowState hero, HeroFollowPoint target);
    void HeroRunToTarget(HeroFollowState hero);
    void HeroGoToTarget(HeroFollowState hero);
    void LogFollowError(int errorCode);
}

/// <summary>
/// Ordered policy slice from THeroObject.FollowMaster. It preserves the source's
/// logout/sleep handling, protected and behind-master target selection, range-gated
/// forced transfer, auto-pickup order, strict movement timer, route-helper/fallback
/// order, and exception error codes. The hero combat/movement engine remains supplied
/// by IHeroFollowRuntime; this is not a replacement THeroObject implementation.
/// </summary>
public static class HeroFollowPolicy
{
    public const int FollowMasterRange = 20;
    public const int HeroMasterRange = 20;
    public const int SleepAttackMode = 2;
    private const int DirectionUp = 0;
    private const int DirectionUpRight = 1;
    private const int DirectionRight = 2;
    private const int DirectionDownRight = 3;
    private const int DirectionDown = 4;
    private const int DirectionDownLeft = 5;
    private const int DirectionLeft = 6;
    private const int DirectionUpLeft = 7;

    public static bool Execute(HeroFollowState hero, IHeroFollowRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(runtime);

        bool result = false;
        int errorCode = 0;
        try
        {
            if (hero.LoggedOut)
                return false;

            if (hero.AttackMode == SleepAttackMode)
            {
                if (!hero.NoMoveOnSleep)
                {
                    HeroFollowMaster sleepMaster = RequireMaster(hero);
                    if (!SameMap(hero.MapIdentity, sleepMaster.MapIdentity))
                    {
                        HeroFollowPoint destination = FindMasterLandingPoint(sleepMaster, runtime);
                        errorCode = 501;
                        runtime.DeleteTarget(hero);
                        hero.TargetX = destination.X;
                        hero.TargetY = destination.Y;

                        errorCode = 502;
                        runtime.SpaceMove(hero, sleepMaster.MapName, destination, 1);
                        RecordTransfer(hero);
                        runtime.ResetTemporaryMoveStatus(hero);
                        result = true;

                        errorCode = 503;
                        if (hero.ProtectStatus)
                        {
                            errorCode = 504;
                            hero.ProtectTargetX = destination.X;
                            hero.ProtectTargetY = destination.Y;
                        }
                    }
                }
                return result;
            }

            HeroFollowMaster? master = hero.Master;
            HeroFollowPoint target;
            if (hero.ProtectStatus)
            {
                errorCode = 1;
                target = new HeroFollowPoint(hero.ProtectTargetX, hero.ProtectTargetY);
            }
            else
            {
                errorCode = 2;
                master = RequireMaster(hero);
                target = PositionBehindMaster(master);
            }

            errorCode = 3;
            bool targetOutsideFollowRange = Math.Abs(hero.X - target.X) >= FollowMasterRange ||
                                            Math.Abs(hero.Y - target.Y) >= FollowMasterRange;
            bool differentMap = false;
            if (!hero.ProtectStatus)
            {
                master = RequireMaster(hero);
                differentMap = !SameMap(hero.MapIdentity, master.MapIdentity);
            }
            bool enterTransferCheck = ((!hero.ProtectStatus && differentMap) || targetOutsideFollowRange) &&
                                      (hero.FollowMasterWithDifferentScreen || !hero.HasTarget);
            if (enterTransferCheck)
            {
                if (hero.ProtectStatus)
                {
                    master = RequireMaster(hero);
                    differentMap = !SameMap(hero.MapIdentity, master.MapIdentity);
                }
                bool shouldTransfer = differentMap ||
                    (targetOutsideFollowRange && (!hero.HasTargetMode || !hero.HasTarget));
                if (shouldTransfer)
                {
                    errorCode = 4;
                    master ??= RequireMaster(hero);
                    HeroFollowPoint landing = FindMasterLandingPoint(master, runtime);
                    errorCode = 5;
                    runtime.DeleteTarget(hero);
                    hero.TargetX = landing.X;
                    hero.TargetY = landing.Y;

                    errorCode = 6;
                    runtime.SpaceMove(hero, master.MapName, landing, 1);
                    RecordTransfer(hero);
                    runtime.ResetTemporaryMoveStatus(hero);
                    result = true;

                    errorCode = 7;
                    if (hero.ProtectStatus)
                    {
                        errorCode = 6;
                        hero.ProtectTargetX = landing.X;
                        hero.ProtectTargetY = landing.Y;
                    }
                    return result;
                }
            }

            errorCode = 9;
            bool shouldCheckPickup = !hero.HasTarget && hero.AttackMode != SleepAttackMode;
            if (!shouldCheckPickup && hero.FollowMasterWithDifferentScreen)
            {
                master ??= RequireMaster(hero);
                shouldCheckPickup = Math.Abs(target.X - master.X) >= HeroMasterRange ||
                                    Math.Abs(target.Y - master.Y) >= HeroMasterRange;
            }
            if (shouldCheckPickup)
            {
                errorCode = 10;
                if (!runtime.IsRangePickupDisabled(hero) &&
                    (hero.HeroPickupEnabled || (hero.SelfAutoPickup &&
                     (!hero.SelfAutoPickupNeedsClientKey || hero.ClientPickupKeyAvailable))))
                {
                    if (hero.SelfAutoPickup && hero.SelfAutoPickupRange > 0 &&
                        runtime.PickRangeItem(hero, hero.SelfAutoPickAll, hero.SelfAutoPickPlayerDrop,
                            hero.SelfAutoPickPlayerScatter, hero.SelfAutoPickScatterTime))
                    {
                        ClearMovePath(hero);
                        return false;
                    }

                    bool picked = hero.SelfAutoPickup
                        ? runtime.StartPickUpItem(hero, hero.SelfAutoPickPlayerDrop, hero.SelfAutoPickPlayerScatter,
                            hero.SelfAutoPickScatterTime)
                        : runtime.StartPickUpItem(hero, playerDrop: true, playerScatter: true, scatterTime: 0);
                    if (picked)
                    {
                        ClearMovePath(hero);
                        return false;
                    }
                }
            }

            uint walkTime = runtime.GetMoveTime(hero);
            errorCode = 12;
            if (hero.Master is not null && Elapsed(hero.MoveTimeTick, hero.TickCount) > walkTime)
            {
                master = hero.Master;
                errorCode = 512;
                bool hasRoute = runtime.TryGotoMasterPath(hero, ref target);
                if (hasRoute)
                {
                    runtime.SetTargetPosition(hero, target);
                    if (Math.Abs(hero.X - target.X) > 1 || Math.Abs(hero.Y - target.Y) > 1)
                        runtime.HeroRunToTarget(hero);
                    else
                        runtime.HeroGoToTarget(hero);
                    result = true;
                    runtime.ResetTemporaryMoveStatus(hero);
                }
                else if (!hero.ProtectStatus && master is not null &&
                         (Math.Abs(master.X - hero.X) == 3 || Math.Abs(master.Y - hero.Y) == 3))
                {
                    int direction = DirectionTo(hero.X, hero.Y, master.X, master.Y);
                    if (runtime.TryGetGotoStep(hero, direction, out HeroFollowPoint step))
                    {
                        hero.LastDirection = direction;
                        runtime.SetTargetPosition(hero, step);
                        runtime.HeroGoToTarget(hero);
                        result = true;
                        runtime.ResetTemporaryMoveStatus(hero);
                    }
                }
                else if (!hero.ProtectStatus && master is not null &&
                         (Math.Abs(master.X - hero.X) > 3 || Math.Abs(master.Y - hero.Y) > 3))
                {
                    for (int direction = 0; direction <= 7; direction++)
                    {
                        if (!runtime.TryGetGotoStep(hero, direction, out HeroFollowPoint step))
                            continue;
                        hero.LastDirection = direction;
                        runtime.SetTargetPosition(hero, step);
                        runtime.HeroGoToTarget(hero);
                        result = true;
                        runtime.ResetTemporaryMoveStatus(hero);
                        break;
                    }
                }
                else
                {
                    hero.LastDirection = 8;
                }
            }
        }
        catch
        {
            runtime.LogFollowError(errorCode);
        }
        return result;
    }

    public static uint Elapsed(uint then, uint now) => unchecked(now - then);

    public static HeroFollowPoint PositionBehindMaster(HeroFollowMaster master)
    {
        int x = master.X, y = master.Y;
        switch (master.Direction)
        {
            case DirectionUp: y++; break;
            case DirectionUpRight: x--; y++; break;
            case DirectionRight: x--; break;
            case DirectionDownRight: x--; y--; break;
            case DirectionDown: y--; break;
            case DirectionDownLeft: x++; y--; break;
            case DirectionLeft: x++; break;
            case DirectionUpLeft: x++; y++; break;
        }
        return new HeroFollowPoint(x, y);
    }

    private static HeroFollowMaster RequireMaster(HeroFollowState hero) => hero.Master ??
        throw new InvalidOperationException("THeroObject.FollowMaster dereferences m_Master when not logged out.");

    private static bool SameMap(object first, object second) => ReferenceEquals(first, second);

    private static HeroFollowPoint FindMasterLandingPoint(HeroFollowMaster master, IHeroFollowRuntime runtime)
    {
        HeroFollowPoint point = runtime.GetMasterBackPosition(master);
        if (runtime.CanWalk(master.MapIdentity, point, ignoreOccupants: true))
            return point;

        // Preserve the source's first-walkable order, 0..7. If no candidate is walkable,
        // nX/nY retain the last point returned by GetNextPosition, even if blocked.
        for (int direction = 0; direction <= 7; direction++)
        {
            if (!runtime.TryGetNextPosition(master, direction, out HeroFollowPoint candidate))
                continue;
            point = candidate;
            if (runtime.CanWalk(master.MapIdentity, candidate, ignoreOccupants: true))
                break;
        }
        return point;
    }

    private static void RecordTransfer(HeroFollowState hero)
    {
        hero.MovePoints[hero.MovePointIndex] = new HeroFollowPoint(hero.X, hero.Y);
        hero.LastMovementDirection = hero.Direction;
        hero.MovePointIndex++;
        if (hero.MovePointIndex > hero.MovePoints.Length - 1)
            hero.MovePointIndex = 0;
    }

    private static void ClearMovePath(HeroFollowState hero)
    {
        hero.MoveIndex = -1;
        hero.MovePathCount = 0;
    }

    private static int DirectionTo(int x, int y, int targetX, int targetY)
    {
        if (targetX > x)
        {
            if (targetY > y) return DirectionDownRight;
            if (targetY < y) return DirectionUpRight;
            return DirectionRight;
        }
        if (targetX < x)
        {
            if (targetY > y) return DirectionDownLeft;
            if (targetY < y) return DirectionUpLeft;
            return DirectionLeft;
        }
        return targetY < y ? DirectionUp : DirectionDown;
    }
}
