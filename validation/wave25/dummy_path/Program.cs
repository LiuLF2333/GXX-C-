using GameOfGeeM2.CSharp.M2Engine;

static void Require(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

static bool SequenceEqual(ReadOnlySpan<byte> actual, params byte[] expected)
    => actual.SequenceEqual(expected);

var walkExpected = new byte[][]
{
    [0, 1, 7], [1, 0, 2], [2, 1, 3], [3, 2, 4, 5],
    [4, 3, 5], [5, 4, 6], [6, 5, 7], [7, 6, 0]
};
for (byte direction = 0; direction < 8; direction++)
    Require(SequenceEqual(DummyPathMovementPolicy.WalkPriority(direction), walkExpected[direction]),
        $"Walk fallback ordering differs for direction {direction}.");

var runExpected = new byte[][]
{
    [0, 1, 7, 99, 6, 2], [1, 0, 2, 99, 3, 4], [2, 1, 3, 99, 4, 0], [3, 2, 4, 99, 5, 1],
    [4, 3, 5, 99, 6, 2], [5, 4, 6, 99, 3, 7], [6, 5, 7, 99, 4, 0], [7, 6, 0, 99, 5, 4]
};
Span<byte> candidates = stackalloc byte[6];
for (byte direction = 0; direction < 8; direction++)
{
    DummyPathMovementPolicy.CopyRunCandidates(direction, 99, candidates);
    Require(SequenceEqual(candidates, runExpected[direction]),
        $"Run fallback ordering differs for direction {direction}.");
}

int calls = 0;
Require(DummyPathMovementPolicy.TryGetRunPoint(5, 5, 0,
        (_, _, x, y) => { calls++; return calls == 1 && x == 5 && y == 4; }, out int runX, out int runY),
    "One valid run step must be retained when the second step is blocked.");
Require(runX == 5 && runY == 4 && calls == 2, "Two-cell run probing did not stop at the first blocked cell.");

byte lastDirection = 0;
Require(DummyPathMovementPolicy.TryFindRunPoint(0, 0, 0, -5, ref lastDirection,
        static (_, _, x, y) => x == 1 && y == -1, out int selectedRunX, out int selectedRunY),
    "Blocked direct run should fall through to the diagonal candidate.");
Require(selectedRunX == 1 && selectedRunY == -1 && lastDirection == 1,
    "Run candidate selection did not preserve the successful direction.");

Require(DummyPathMovementPolicy.TryFindWalkPoint(0, 0, 5, 0,
        static (_, _, x, y) => x == 1 && y == -1, out int selectedWalkX, out int selectedWalkY),
    "Walk selection should test its documented fallback directions.");
Require(selectedWalkX == 1 && selectedWalkY == -1,
    "Walk candidate selection returned the wrong adjacent tile.");

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjBase.pas"));
foreach (string sourceAnchor in new[]
{
    "function TAnimalObject.GetRuntoXY(",
    "function TAnimalObject.GetGotoXY(",
    "function TAnimalObject.GotoNearRuntoXY(",
    "function TAnimalObject.GotoNearGotoXY(",
    "function TSmartObject.GotoNextOne("
})
    Require(pas.Contains(sourceAnchor, StringComparison.Ordinal), $"Missing Delphi source anchor: {sourceAnchor}");

Console.WriteLine("Wave25 dummy path checks passed.");
