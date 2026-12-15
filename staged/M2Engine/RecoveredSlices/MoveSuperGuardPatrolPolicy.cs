namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public readonly record struct MoveGuardPatrolWaypoint(int X, int Y);

/// <summary>Mutable fields used by the no-target patrol branch of TMoveSuperGuard.Run.</summary>
public sealed class MoveSuperGuardPatrolState
{
    public int CurrentX { get; set; }
    public int CurrentY { get; set; }
    public int TargetX { get; set; } = -1;
    public int TargetY { get; set; }
    public int WaypointIndex { get; set; }
    public int KeepCount { get; set; }
    public int KeepMaxCount { get; set; }
    public uint WalkTick { get; set; }
    public int WalkSpeed { get; set; }
    public int WalkDelay { get; set; }
    public int WalkCount { get; set; }
    public int WalkStep { get; set; }
    public bool WalkWaitLocked { get; set; }
    public uint WalkWaitTick { get; set; }
    public uint WalkWait { get; set; }
}

public interface IMoveSuperGuardPatrolHost
{
    void SetTargetXY(int x, int y);
    void GotoTargetXY();
}

/// <summary>
/// Extracts the patrol timer and waypoint branch from ObjGuard.pas. Item pickup and
/// pathfinding are host callbacks; field changes and their order mirror the Delphi source.
/// </summary>
public static class MoveSuperGuardPatrolPolicy
{
    public static bool TickNoTargetPatrol(
        MoveSuperGuardPatrolState state,
        IReadOnlyList<MoveGuardPatrolWaypoint> points,
        uint now,
        IMoveSuperGuardPatrolHost host)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(host);

        if (points.Count <= 1)
            return false;

        if (state.WalkWaitLocked && unchecked(now - state.WalkWaitTick) > state.WalkWait)
            state.WalkWaitLocked = false;

        uint walkThreshold = unchecked((uint)unchecked(state.WalkSpeed + state.WalkDelay));
        if (state.WalkWaitLocked || TickDiff(state.WalkTick, now) <= walkThreshold)
            return false;

        state.WalkTick = now;
        state.WalkDelay = 0;
        state.WalkCount = unchecked(state.WalkCount + 1);
        if (state.WalkCount > state.WalkStep)
        {
            state.WalkCount = 0;
            state.WalkWaitLocked = true;
            state.WalkWaitTick = now;
        }

        if (state.TargetX != -1 &&
            ((state.CurrentX == state.TargetX && state.CurrentY == state.TargetY) ||
             state.KeepCount > state.KeepMaxCount))
        {
            state.TargetX = -1;
        }

        if (state.TargetX == -1)
        {
            int next = unchecked(state.WaypointIndex + 1);
            if (next > points.Count - 1)
                next = 0;
            if (next < 0)
                next = 0;
            state.WaypointIndex = next;

            MoveGuardPatrolWaypoint point = points[next];
            state.TargetX = point.X;
            state.TargetY = point.Y;
            host.SetTargetXY(point.X, point.Y);

            int keepMax = Math.Max(AbsDelphi(unchecked(state.CurrentX - state.TargetX)),
                AbsDelphi(unchecked(state.CurrentY - state.TargetY)));
            int roundedHalf = unchecked((int)Math.Round(keepMax * 0.5d, MidpointRounding.ToEven));
            state.KeepMaxCount = unchecked(keepMax + roundedHalf);
            state.KeepCount = 0;
        }

        if (state.TargetX != -1)
        {
            host.GotoTargetXY();
            state.KeepCount = unchecked(state.KeepCount + 1);
        }

        return true;
    }

    public static uint TickDiff(uint start, uint end) =>
        end >= start ? end - start : unchecked(uint.MaxValue - start + end);

    private static int AbsDelphi(int value) => value < 0 ? unchecked(-value) : value;
}
