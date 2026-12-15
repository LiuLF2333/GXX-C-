using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var bounds = new List<int>();
var randomValues = new Queue<int>([0, 5, 3, 2]);
var walkCalls = new List<(int X, int Y, bool IncludeObjects)>();
int x = -1;
int y = -1;
bool success = EnvirRangePositionPolicy.TryGetRangeXY(
    10, 20, 3, ref x, ref y,
    upperBound =>
    {
        bounds.Add(upperBound);
        return randomValues.Dequeue();
    },
    (candidateX, candidateY, includeObjects) =>
    {
        walkCalls.Add((candidateX, candidateY, includeObjects));
        return walkCalls.Count == 2;
    },
    message => throw new InvalidOperationException("Unexpected error log: " + message));

Equal(true, success, "the second walkable candidate is accepted");
Equal(10, x, "last candidate X is returned");
Equal(19, y, "last candidate Y is returned");
SequenceEqual([6, 6, 6, 6], bounds, "each Random call receives the half-open span");
SequenceEqual([(7, 22, true), (10, 19, true)], walkCalls, "candidate order and CanWalk flag");

int attempts = 0;
int calls = 0;
x = 0;
y = 0;
success = EnvirRangePositionPolicy.TryGetRangeXY(
    4, 8, 2, ref x, ref y,
    upperBound => { calls++; return 0; },
    (_, _, includeObjects) => { Equal(true, includeObjects, "CanWalk includes objects"); attempts++; return false; },
    message => throw new InvalidOperationException("Unexpected error log: " + message));
Equal(false, success, "eleven failed samples return false");
Equal(11, attempts, "the loop stops after the eleventh candidate");
Equal(22, calls, "each candidate consumes two Random values");

var logged = new List<string>();
x = 99;
y = 77;
calls = 0;
success = EnvirRangePositionPolicy.TryGetRangeXY(
    10, 20, 3, ref x, ref y,
    upperBound =>
    {
        calls++;
        if (calls == 2) throw new ApplicationException("second coordinate failed");
        return 1;
    },
    (_, _, _) => throw new InvalidOperationException("CanWalk must not run"),
    logged.Add);
Equal(false, success, "sampling failure returns false");
Equal(8, x, "first coordinate assignment survives a later sampling failure");
Equal(77, y, "unassigned second coordinate retains its incoming value");
SequenceEqual(["[Exception] TEnvirnoment:GetRangeXY"], logged, "exception callback message");

logged.Clear();
x = 0;
y = 0;
success = EnvirRangePositionPolicy.TryGetRangeXY(
    10, 20, 3, ref x, ref y,
    _ => 0,
    (_, _, _) => throw new ApplicationException("walkability failed"),
    logged.Add);
Equal(false, success, "walkability failure returns false");
Equal(7, x, "candidate X remains assigned after CanWalk failure");
Equal(17, y, "candidate Y remains assigned after CanWalk failure");
Equal(1, logged.Count, "CanWalk failure is logged once");

static void Equal<T>(T expected, T actual, string label)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{label}: expected {expected}, got {actual}");
}

static void SequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual, string label)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{label}: expected [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}]");
}

Console.WriteLine("Envir range position policy checks passed.");
