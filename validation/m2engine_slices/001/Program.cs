using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var center = new FrontPosition[]
{
    new(2, 1), new(3, 1), new(3, 2), new(3, 3),
    new(2, 3), new(1, 3), new(1, 2), new(1, 1)
};
for (byte direction = 0; direction < 8; direction++)
{
    FrontPosition currentOverload = ObjBaseFrontPosition.FromCurrent(2, 2, direction, 5, 5);
    FrontPosition explicitOverload = ObjBaseFrontPosition.FromPosition(2, 2, direction, 5, 5);
    Check(currentOverload == center[direction], $"direction {direction} moves one expected tile");
    Check(explicitOverload == currentOverload, $"overload parity at direction {direction}");
}

// Exhaustively compare the overloads over in-range and out-of-range origins and odd map sizes.
foreach (int width in new[] { -1, 0, 1, 2, 5 })
foreach (int height in new[] { -1, 0, 1, 3, 6 })
for (int x = -2; x <= width + 2; x++)
for (int y = -2; y <= height + 2; y++)
for (byte direction = 0; direction < 10; direction++)
{
    var implicitOrigin = ObjBaseFrontPosition.FromCurrent(x, y, direction, width, height);
    var explicitOrigin = ObjBaseFrontPosition.FromPosition(x, y, direction, width, height);
    Check(implicitOrigin == explicitOrigin, $"overloads differ at map {width}x{height}, ({x},{y}), dir {direction}");
}

// The Delphi implementation checks only the edge in the direction of travel.
Check(ObjBaseFrontPosition.FromPosition(-3, 2, ObjBaseFrontPosition.DirectionRight, 5, 5) == new FrontPosition(-2, 2),
    "right permits movement from a negative x coordinate");
Check(ObjBaseFrontPosition.FromPosition(7, 2, ObjBaseFrontPosition.DirectionLeft, 5, 5) == new FrontPosition(6, 2),
    "left permits movement from beyond map width");
Check(ObjBaseFrontPosition.FromPosition(2, -4, ObjBaseFrontPosition.DirectionDown, 5, 5) == new FrontPosition(2, -3),
    "down permits movement from a negative y coordinate");
Check(ObjBaseFrontPosition.FromPosition(2, 8, ObjBaseFrontPosition.DirectionUp, 5, 5) == new FrontPosition(2, 7),
    "up permits movement from beyond map height");

// Diagonal updates are atomic: both one-sided conditions must pass or neither axis changes.
Check(ObjBaseFrontPosition.FromPosition(4, 2, ObjBaseFrontPosition.DirectionUpRight, 5, 5) == new FrontPosition(4, 2),
    "up-right blocked at right edge leaves both coordinates unchanged");
Check(ObjBaseFrontPosition.FromPosition(2, 0, ObjBaseFrontPosition.DirectionUpRight, 5, 5) == new FrontPosition(2, 0),
    "up-right blocked at top edge leaves both coordinates unchanged");
Check(ObjBaseFrontPosition.FromPosition(-3, -2, ObjBaseFrontPosition.DirectionDownRight, 5, 5) == new FrontPosition(-2, -1),
    "down-right allows movement while outside top and left edges");
Check(ObjBaseFrontPosition.FromPosition(9, 9, ObjBaseFrontPosition.DirectionUpLeft, 5, 5) == new FrontPosition(8, 8),
    "up-left has no upper-bound checks");

// Unknown direction values and degenerate dimensions still follow the Delphi case conditions exactly.
Check(ObjBaseFrontPosition.FromCurrent(1, 2, 8, 0, 0) == new FrontPosition(1, 2), "invalid direction is unchanged");
Check(ObjBaseFrontPosition.FromCurrent(-2, 3, ObjBaseFrontPosition.DirectionRight, 0, 0) == new FrontPosition(-1, 3),
    "zero-width map still permits right while x < width - 1");
Check(ObjBaseFrontPosition.FromCurrent(4, -2, ObjBaseFrontPosition.DirectionDown, 0, 0) == new FrontPosition(4, -1),
    "zero-height map still permits down while y < height - 1");

// Delphi Integer Inc/Dec are 32-bit and unchecked in the supported build configuration.
Check(ObjBaseFrontPosition.FromPosition(int.MaxValue, 1, ObjBaseFrontPosition.DirectionUpLeft, 0, 0) ==
    new FrontPosition(int.MaxValue - 1, 0), "up-left moves upper-edge origin without consulting map size");

Console.WriteLine("ObjBase front-position slice checks passed.");
