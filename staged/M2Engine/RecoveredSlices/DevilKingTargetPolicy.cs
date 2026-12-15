using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Mutable coordinates needed by TDevilkingMonster.GotoTargetXY.</summary>
public sealed class DevilKingTargetState
{
    public int X { get; set; }
    public int Y { get; set; }
    public int TargetX { get; set; }
    public int TargetY { get; set; }
}

/// <summary>
/// Callbacks for direction calculation, the engine's random source, and a real
/// movement attempt. WalkTo is expected to update state coordinates when movement
/// succeeds; the source decides success by comparing those coordinates.
/// </summary>
public interface IDevilKingTargetRuntime
{
    int GetNextDirection(int x, int y, int targetX, int targetY);
    int NextRandom(int exclusiveUpperBound);
    bool WalkTo(DevilKingTargetState state, int direction, bool allowOccupied);
}

public sealed record DevilKingTargetStepResult(
    bool TargetAlreadyReached,
    bool ReachedTarget,
    bool PositionChanged,
    int InitialDirection,
    int? FallbackRandom,
    IReadOnlyList<int> WalkDirections);

/// <summary>
/// Behavior slice for the live TDevilkingMonster.GotoTargetXY method in ObjMon.pas.
/// ObjMon2.cs only ports TDevilkingArcherGuard target filtering; it does not
/// represent this monster's direct-step and blocked-step retry policy. The nearby
/// TDevilkingMonster.Think implementation in ObjMon.pas is commented out, so this
/// port does not expose that inactive code as runtime behavior.
/// </summary>
public static class DevilKingTargetPolicy
{
    public const int DirectionUp = 0;
    public const int DirectionUpLeft = 7;

    /// <summary>
    /// Attempts the direct next direction once. If that does not reach the target,
    /// draws one random value in [0,3) and, only while still at the original tile,
    /// retries up to eight directions. A non-zero random value increments before
    /// each retry; zero intentionally repeats the same direction eight times.
    /// </summary>
    public static DevilKingTargetStepResult GotoTargetXY(
        DevilKingTargetState state,
        IDevilKingTargetRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(runtime);

        int oldX = state.X;
        int oldY = state.Y;
        if (state.TargetX == state.X && state.TargetY == state.Y)
            return new(true, true, false, -1, null, Array.Empty<int>());

        int direction = runtime.GetNextDirection(state.X, state.Y, state.TargetX, state.TargetY);
        var walkDirections = new List<int>(9) { direction };
        runtime.WalkTo(state, direction, allowOccupied: false);

        if (state.TargetX == state.X && state.TargetY == state.Y)
            return new(false, true, state.X != oldX || state.Y != oldY, direction, null, walkDirections);

        int random = runtime.NextRandom(3);
        for (int attempt = DirectionUp; attempt <= DirectionUpLeft; attempt++)
        {
            if (oldX != state.X || oldY != state.Y)
                break;

            if (random != 0)
                direction++;
            if (direction > DirectionUpLeft)
                direction = DirectionUp;

            walkDirections.Add(direction);
            runtime.WalkTo(state, direction, allowOccupied: false);

            if (state.TargetX == state.X && state.TargetY == state.Y)
                break;
        }

        bool changed = oldX != state.X || oldY != state.Y;
        bool reached = state.TargetX == state.X && state.TargetY == state.Y;
        return new(false, reached, changed, walkDirections[0], random, walkDirections.ToArray());
    }
}
