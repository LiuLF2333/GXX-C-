using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Equal(SitInLinePosition expected, SitInLinePosition actual, string caseName)
{
    if (expected != actual)
        throw new InvalidOperationException($"{caseName}: expected {expected}, actual {actual}");
}

// Exact direction projection from Grobal2: UP,UPRIGHT,RIGHT,DOWNRIGHT,DOWN,DOWNLEFT,LEFT,UPLEFT.
SitInLinePosition[] expected =
[
    new(true, 13, 20), new(true, 13, 23), new(true, 10, 23), new(true, 13, 17),
    new(true, 13, 20), new(true, 13, 23), new(true, 10, 23), new(true, 13, 17)
];
for (int direction = 0; direction < expected.Length; direction++)
    Equal(expected[direction], EnvirSitInLinePositionPolicy.Get(10, 20, direction, 3, 100, 100), $"direction {direction}");

Equal(new(false, 10, 20), EnvirSitInLinePositionPolicy.Get(10, 20, -1, 3, 100, 100), "invalid direction preserves output origin");

// Preserve the Delphi expression's precedence and observable permissiveness:
// y < height makes the expression true even when x is outside the map or y is negative.
Equal(new(true, -1, 5), EnvirSitInLinePositionPolicy.Get(-4, 5, 0, 3, 100, 10), "negative X accepted by Y<height branch");
Equal(new(true, 13, -2), EnvirSitInLinePositionPolicy.Get(10, 1, 7, 3, 100, 10), "negative Y accepted by Y<height branch");
Equal(new(true, 13, 30), EnvirSitInLinePositionPolicy.Get(10, 30, 0, 3, 100, 10), "positive Y beyond height is not checked by the first branch");
Equal(new(false, 13, 30), EnvirSitInLinePositionPolicy.Get(10, 30, 0, 3, 13, 10), "outside X and Y fail both branches");

Console.WriteLine("Envir GetSitInLinPosition checks passed.");

