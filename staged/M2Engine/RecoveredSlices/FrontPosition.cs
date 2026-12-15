namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Coordinates returned by the recovered TBaseObject.GetFrontPosition overloads.</summary>
public readonly record struct FrontPosition(int X, int Y);

/// <summary>
/// Exact isolated port of the two TBaseObject.GetFrontPosition overloads in
/// M2Engine/ObjBase.pas. Boundary checks are intentionally one-sided: the Delphi
/// source tests only the movement-facing edge, so coordinates already outside the
/// opposite map edge can still move. This differs from the staged ObjBase.cs helper.
/// </summary>
public static class ObjBaseFrontPosition
{
    public const byte DirectionUp = 0;
    public const byte DirectionUpRight = 1;
    public const byte DirectionRight = 2;
    public const byte DirectionDownRight = 3;
    public const byte DirectionDown = 4;
    public const byte DirectionDownLeft = 5;
    public const byte DirectionLeft = 6;
    public const byte DirectionUpLeft = 7;

    /// <summary>Equivalent to GetFrontPosition(var x, var y) from the object's current position.</summary>
    public static FrontPosition FromCurrent(int currentX, int currentY, byte direction, int mapWidth, int mapHeight) =>
        GetFrontPositionCore(currentX, currentY, direction, mapWidth, mapHeight);

    /// <summary>Equivalent to GetFrontPosition(sX, sY, var x, var y) from an explicit source position.</summary>
    public static FrontPosition FromPosition(int sourceX, int sourceY, byte direction, int mapWidth, int mapHeight) =>
        GetFrontPositionCore(sourceX, sourceY, direction, mapWidth, mapHeight);

    private static FrontPosition GetFrontPositionCore(int x, int y, byte direction, int width, int height)
    {
        switch (direction)
        {
            case DirectionUp:
                if (y > 0) y = unchecked(y - 1);
                break;
            case DirectionUpRight:
                if (x < unchecked(width - 1) && y > 0)
                {
                    x = unchecked(x + 1);
                    y = unchecked(y - 1);
                }
                break;
            case DirectionRight:
                if (x < unchecked(width - 1)) x = unchecked(x + 1);
                break;
            case DirectionDownRight:
                if (x < unchecked(width - 1) && y < unchecked(height - 1))
                {
                    x = unchecked(x + 1);
                    y = unchecked(y + 1);
                }
                break;
            case DirectionDown:
                if (y < unchecked(height - 1)) y = unchecked(y + 1);
                break;
            case DirectionDownLeft:
                if (x > 0 && y < unchecked(height - 1))
                {
                    x = unchecked(x - 1);
                    y = unchecked(y + 1);
                }
                break;
            case DirectionLeft:
                if (x > 0) x = unchecked(x - 1);
                break;
            case DirectionUpLeft:
                if (x > 0 && y > 0)
                {
                    x = unchecked(x - 1);
                    y = unchecked(y - 1);
                }
                break;
            // Delphi's case statement has no else branch; unknown directions leave coordinates unchanged.
        }

        return new FrontPosition(x, y);
    }
}
