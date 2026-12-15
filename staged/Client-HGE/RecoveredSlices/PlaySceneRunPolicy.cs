namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Tile selected by the client direction/step helpers.</summary>
public readonly record struct RunTile(int X, int Y);

/// <summary>
/// Movement gates from TPlayScene.CanRun, NewCanRun and CanHorseRun. Direction selection,
/// stepping and the map/actor collision checks stay with the actual scene host.
/// </summary>
public static class PlaySceneRunPolicy
{
    /// <summary>
    /// Ports CanRun's source order: test the first tile and destination with CanWalkEx,
    /// then test the second tile only for a mounted three-grid run.
    /// </summary>
    public static bool CanRun(
        int startX, int startY, int endX, int endY,
        bool isMounted, bool horseRun3Grid,
        Func<int, int, int, int, int> getNextDirection,
        Func<int, int, int, RunTile> step,
        Func<int, int, bool> canWalkEx)
    {
        ArgumentNullException.ThrowIfNull(getNextDirection);
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(canWalkEx);

        int direction = getNextDirection(startX, startY, endX, endY);
        RunTile first = step(direction, startX, startY);
        bool result = canWalkEx(first.X, first.Y) && canWalkEx(endX, endY);
        if (result && isMounted && horseRun3Grid)
        {
            RunTile second = step(direction, first.X, first.Y);
            result = canWalkEx(second.X, second.Y);
        }
        return result;
    }

    /// <summary>
    /// Ports NewCanRun. It tests only the first stepped tile and destination using the
    /// newer walk predicate; the legacy horse three-grid option is not consulted.
    /// </summary>
    public static bool NewCanRun(
        int startX, int startY, int endX, int endY,
        Func<int, int, int, int, int> getNextDirection,
        Func<int, int, int, RunTile> step,
        Func<int, int, bool> newCanWalkEx)
    {
        ArgumentNullException.ThrowIfNull(getNextDirection);
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(newCanWalkEx);

        int direction = getNextDirection(startX, startY, endX, endY);
        RunTile first = step(direction, startX, startY);
        return newCanWalkEx(first.X, first.Y) && newCanWalkEx(endX, endY);
    }

    /// <summary>
    /// Ports CanHorseRun's explicit Map.CanMove then CanWalkEx checks for each of the two
    /// intermediate tiles and the destination. CanWalkEx may itself recheck map movement,
    /// matching the Delphi call sequence.
    /// </summary>
    public static bool CanHorseRun(
        int startX, int startY, int endX, int endY,
        Func<int, int, int, int, int> getNextDirection,
        Func<int, int, int, RunTile> step,
        Func<int, int, bool> mapCanMove,
        Func<int, int, bool> canWalkEx)
    {
        ArgumentNullException.ThrowIfNull(getNextDirection);
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(mapCanMove);
        ArgumentNullException.ThrowIfNull(canWalkEx);

        int direction = getNextDirection(startX, startY, endX, endY);
        RunTile first = step(direction, startX, startY);
        if (!mapCanMove(first.X, first.Y)) return false;
        if (!canWalkEx(first.X, first.Y)) return false;

        RunTile second = step(direction, first.X, first.Y);
        if (!mapCanMove(second.X, second.Y)) return false;
        if (!canWalkEx(second.X, second.Y)) return false;

        if (!mapCanMove(endX, endY)) return false;
        return canWalkEx(endX, endY);
    }
}


