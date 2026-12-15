using System;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Source-backed one-step route selection from ObjBase.pas's
/// TAnimalObject.GetGotoXY/GetRuntoXY/GotoNear* methods.
/// </summary>
public static class DummyPathMovementPolicy
{
    private static readonly byte[][] RunDirectionPriorities =
    [
        [0, 1, 7, 0, 6, 2], // UP
        [1, 0, 2, 0, 3, 4], // UP-RIGHT
        [2, 1, 3, 0, 4, 0], // RIGHT
        [3, 2, 4, 0, 5, 1], // DOWN-RIGHT
        [4, 3, 5, 0, 6, 2], // DOWN
        [5, 4, 6, 0, 3, 7], // DOWN-LEFT
        [6, 5, 7, 0, 4, 0], // LEFT
        [7, 6, 0, 0, 5, 4]  // UP-LEFT
    ];

    private static readonly byte[][] WalkDirectionPriorities =
    [
        [0, 1, 7],
        [1, 0, 2],
        [2, 1, 3],
        [3, 2, 4, 5],
        [4, 3, 5],
        [5, 4, 6],
        [6, 5, 7],
        [7, 6, 0]
    ];

    private static readonly (int X, int Y)[] Offsets =
    [
        (0, -1), (1, -1), (1, 0), (1, 1),
        (0, 1), (-1, 1), (-1, 0), (-1, -1)
    ];

    public static ReadOnlySpan<byte> RunPriority(byte direction) =>
        direction < RunDirectionPriorities.Length ? RunDirectionPriorities[direction] : ReadOnlySpan<byte>.Empty;

    public static ReadOnlySpan<byte> WalkPriority(byte direction) =>
        direction < WalkDirectionPriorities.Length ? WalkDirectionPriorities[direction] : ReadOnlySpan<byte>.Empty;

    public static void CopyRunCandidates(byte direction, byte lastDirection, Span<byte> destination)
    {
        if (destination.Length < 6) throw new ArgumentException("Six candidate slots are required.", nameof(destination));
        ReadOnlySpan<byte> priority = RunPriority(direction);
        if (priority.IsEmpty) throw new ArgumentOutOfRangeException(nameof(direction));
        priority.CopyTo(destination);
        destination[3] = lastDirection;
    }

    /// <summary>
    /// Checks up to two cells in one direction. A blocked second cell retains a
    /// successful first-cell result, matching Delphi's GetRuntoXY loop.
    /// </summary>
    public static bool TryGetRunPoint(int sourceX, int sourceY, byte direction,
        Func<int, int, int, int, bool> canRunStep, out int targetX, out int targetY)
    {
        ArgumentNullException.ThrowIfNull(canRunStep);
        targetX = sourceX;
        targetY = sourceY;
        if (direction >= Offsets.Length) return false;

        var (dx, dy) = Offsets[direction];
        bool result = false;
        for (int distance = 0; distance < 2; distance++)
        {
            int nextX = unchecked(targetX + dx);
            int nextY = unchecked(targetY + dy);
            if (!canRunStep(targetX, targetY, nextX, nextY)) break;
            targetX = nextX;
            targetY = nextY;
            result = true;
        }
        return result;
    }

    /// <summary>Checks the adjacent cell selected by GetGotoXY.</summary>
    public static bool TryGetWalkPoint(int sourceX, int sourceY, byte direction,
        Func<int, int, int, int, bool> canWalkStep, out int targetX, out int targetY)
    {
        ArgumentNullException.ThrowIfNull(canWalkStep);
        targetX = sourceX;
        targetY = sourceY;
        if (direction >= Offsets.Length) return false;
        var (dx, dy) = Offsets[direction];
        int nextX = unchecked(sourceX + dx);
        int nextY = unchecked(sourceY + dy);
        if (!canWalkStep(sourceX, sourceY, nextX, nextY)) return false;
        targetX = nextX;
        targetY = nextY;
        return true;
    }

    /// <summary>
    /// Selects the first allowed run direction in Delphi's direction-specific
    /// six-candidate order. The last successful direction is retained for the
    /// legacy tie-break slot.
    /// </summary>
    public static bool TryFindRunPoint(int sourceX, int sourceY, int destinationX, int destinationY,
        ref byte lastDirection, Func<int, int, int, int, bool> canRunStep, out int targetX, out int targetY)
    {
        targetX = sourceX;
        targetY = sourceY;
        byte direction = M2ShareHelpers.GetNextDirection(sourceX, sourceY, destinationX, destinationY);
        Span<byte> candidates = stackalloc byte[6];
        CopyRunCandidates(direction, lastDirection, candidates);

        foreach (byte candidate in candidates)
        {
            if (!TryGetRunPoint(sourceX, sourceY, candidate, canRunStep, out int x, out int y)) continue;
            lastDirection = candidate;
            targetX = x;
            targetY = y;
            return true;
        }
        return false;
    }

    /// <summary>Selects the first allowed adjacent direction in Delphi GetGotoXY order.</summary>
    public static bool TryFindWalkPoint(int sourceX, int sourceY, int destinationX, int destinationY,
        Func<int, int, int, int, bool> canWalkStep, out int targetX, out int targetY)
    {
        targetX = sourceX;
        targetY = sourceY;
        byte direction = M2ShareHelpers.GetNextDirection(sourceX, sourceY, destinationX, destinationY);
        foreach (byte candidate in WalkPriority(direction))
        {
            if (!TryGetWalkPoint(sourceX, sourceY, candidate, canWalkStep, out targetX, out targetY)) continue;
            return true;
        }
        return false;
    }
}
