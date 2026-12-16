using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

var ordinaryDirections = new (int SourceX, int SourceY, int TargetX, int TargetY, byte Expected)[]
{
    (5, 5, 5, 4, 0),
    (5, 5, 6, 4, 1),
    (5, 5, 6, 5, 2),
    (5, 5, 6, 6, 3),
    (5, 5, 5, 6, 4),
    (5, 5, 4, 6, 5),
    (5, 5, 4, 5, 6),
    (5, 5, 4, 4, 7)
};

foreach (var (sourceX, sourceY, targetX, targetY, expected) in ordinaryDirections)
    Check(AxeMonsterBehavior.GetNextDirection(sourceX, sourceY, targetX, targetY) == expected,
        $"ordinary direction ({sourceX},{sourceY}) -> ({targetX},{targetY})");

var boundaryDirections = new (int SourceX, int SourceY, int TargetX, int TargetY, byte Expected, string Name)[]
{
    (int.MinValue, 10, int.MaxValue, 11, 3, "sign comparison must not overflow across X extremes"),
    (int.MaxValue, 10, int.MinValue, 10, 6, "reverse X extremes must retain left direction"),
    (int.MinValue, 0, 0, 0, 2, "Abs(Int32.MinValue) must wrap and avoid throwing"),
    (0, int.MinValue, 0, 0, 4, "wrapped Y distance must preserve down direction"),
    (int.MaxValue - 1, 10, int.MaxValue, 14, 3, "X upper-neighbor bound wraps at Int32.MaxValue"),
    (int.MinValue + 1, 10, int.MinValue, 14, 5, "X lower-neighbor bound wraps at Int32.MinValue"),
    (14, int.MaxValue, 10, int.MaxValue, 6, "Y upper-neighbor bound wraps at Int32.MaxValue"),
    (14, int.MinValue + 1, 10, int.MinValue, 7, "Y lower-neighbor bound wraps at Int32.MinValue"),
    (0, 0, int.MinValue, 1, 5, "wrapped subtraction to Int32.MinValue keeps Delphi comparison semantics")
};

foreach (var (sourceX, sourceY, targetX, targetY, expected, name) in boundaryDirections)
{
    byte actual;
    try
    {
        actual = AxeMonsterBehavior.GetNextDirection(sourceX, sourceY, targetX, targetY);
    }
    catch (Exception exception)
    {
        throw new InvalidOperationException($"FAILED: {name} threw {exception.GetType().Name}", exception);
    }

    Check(actual == expected, $"{name}: expected {expected}, got {actual}");
}

// Compare a broad adversarial grid to a literal model of M2Share.GetNextDirection
// under the M2Server.cfg -$Q- / -$R- settings.
int[] coordinates =
[
    int.MinValue, int.MinValue + 1, int.MinValue + 2, -3, -2, -1, 0, 1, 2, 3,
    int.MaxValue - 2, int.MaxValue - 1, int.MaxValue
];

foreach (int sourceX in coordinates)
foreach (int sourceY in coordinates)
foreach (int targetX in coordinates)
foreach (int targetY in coordinates)
{
    byte expected = DelphiGetNextDirection(sourceX, sourceY, targetX, targetY);
    byte actual = AxeMonsterBehavior.GetNextDirection(sourceX, sourceY, targetX, targetY);
    Check(actual == expected,
        $"model mismatch ({sourceX},{sourceY}) -> ({targetX},{targetY}), expected {expected}, got {actual}");
}

Console.WriteLine($"ObjAxeMon direction checks passed ({ordinaryDirections.Length} ordinary, " +
    $"{boundaryDirections.Length} boundary, {coordinates.Length * coordinates.Length * coordinates.Length * coordinates.Length:N0} modeled cases).");

static byte DelphiGetNextDirection(int sourceX, int sourceY, int targetX, int targetY)
{
    int flagX = sourceX < targetX ? 1 : sourceX == targetX ? 0 : -1;
    int flagY = sourceY < targetY ? 1 : sourceY == targetY ? 0 : -1;

    if (AbsDelphi(unchecked(sourceY - targetY)) > 2 &&
        sourceX >= unchecked(targetX - 1) && sourceX <= unchecked(targetX + 1))
        flagX = 0;
    if (AbsDelphi(unchecked(sourceX - targetX)) > 2 &&
        sourceY > unchecked(targetY - 1) && sourceY <= unchecked(targetY + 1))
        flagY = 0;

    return (flagX, flagY) switch
    {
        (0, -1) => 0,
        (1, -1) => 1,
        (1, 0) => 2,
        (1, 1) => 3,
        (0, 1) => 4,
        (-1, 1) => 5,
        (-1, 0) => 6,
        (-1, -1) => 7,
        _ => 4
    };
}

static int AbsDelphi(int value) => value == int.MinValue ? int.MinValue : Math.Abs(value);
