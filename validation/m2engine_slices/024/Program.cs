using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

// Coordinate equality gates the entire policy: no direction, random or walk callbacks.
var reachedState = new DevilKingTargetState { X = 6, Y = 8, TargetX = 6, TargetY = 8 };
var reachedRuntime = new Runtime();
DevilKingTargetStepResult alreadyReached = DevilKingTargetPolicy.GotoTargetXY(reachedState, reachedRuntime);
Check(alreadyReached.TargetAlreadyReached && alreadyReached.ReachedTarget && alreadyReached.WalkDirections.Count == 0, "already at target");
Check(reachedRuntime.Calls.Count == 0, "already-reached state has no callbacks");

// The first direct step reaches the target, so source exits before its Random(3) call.
var directState = new DevilKingTargetState { X = 1, Y = 1, TargetX = 2, TargetY = 2 };
var directRuntime = new Runtime { Direction = 5 };
directRuntime.OnWalk = (_, direction) => { if (direction == 5) { directState.X = 2; directState.Y = 2; } };
DevilKingTargetStepResult direct = DevilKingTargetPolicy.GotoTargetXY(directState, directRuntime);
Check(direct.ReachedTarget && direct.PositionChanged && direct.FallbackRandom is null, "direct step reaching target exits before random");
Check(directRuntime.Calls.SequenceEqual(new[] { "direction:1,1->2,2", "walk:5:false" }), "direct call order and walk flag");

// A successful non-target first step still causes one Random(3), but no fallback moves.
var movedState = new DevilKingTargetState { X = 3, Y = 4, TargetX = 9, TargetY = 10 };
var movedRuntime = new Runtime { Direction = 2, RandomValue = 1 };
movedRuntime.OnWalk = (_, direction) => { if (direction == 2) movedState.X++; };
DevilKingTargetStepResult moved = DevilKingTargetPolicy.GotoTargetXY(movedState, movedRuntime);
Check(moved.PositionChanged && !moved.ReachedTarget && moved.WalkDirections.SequenceEqual(new[] { 2 }), "non-target movement suppresses fallback");
Check(movedRuntime.Calls.SequenceEqual(new[] { "direction:3,4->9,10", "walk:2:false", "random:3" }), "random remains after moved first step");

// A blocked initial direction with non-zero random increments before retry and wraps 7 -> 0.
var retryState = new DevilKingTargetState { X = 10, Y = 10, TargetX = 20, TargetY = 20 };
var retryRuntime = new Runtime { Direction = 6, RandomValue = 1 };
retryRuntime.OnWalk = (_, direction) =>
{
    if (direction == 1) { retryState.X = 11; retryState.Y = 11; }
};
DevilKingTargetStepResult retry = DevilKingTargetPolicy.GotoTargetXY(retryState, retryRuntime);
Check(retry.WalkDirections.SequenceEqual(new[] { 6, 7, 0, 1 }), "increment and wrap retry directions");
Check(retry.PositionChanged && !retry.ReachedTarget, "first successful retry stops even short of target");
Check(retryRuntime.Calls.SequenceEqual(new[]
{
    "direction:10,10->20,20", "walk:6:false", "random:3", "walk:7:false", "walk:0:false", "walk:1:false"
}), "retry callback order");

// Random(3)==0 preserves the source quirk: eight retries repeat the original direction.
var repeatedState = new DevilKingTargetState { X = 5, Y = 5, TargetX = -1, TargetY = 9 };
var repeatedRuntime = new Runtime { Direction = 4, RandomValue = 0 };
DevilKingTargetStepResult repeated = DevilKingTargetPolicy.GotoTargetXY(repeatedState, repeatedRuntime);
Check(repeated.FallbackRandom == 0 && repeated.WalkDirections.SequenceEqual(Enumerable.Repeat(4, 9)), "zero random repeats direction eight times");
Check(repeatedRuntime.Calls[0] == "direction:5,5->-1,9" && repeatedRuntime.Calls.Count == 11, "negative target passed through and eight fallback attempts");

// Target coordinates are checked after each fallback, including the first retry.
var retryReachState = new DevilKingTargetState { X = 0, Y = 0, TargetX = 4, TargetY = 4 };
var retryReachRuntime = new Runtime { Direction = 7, RandomValue = 2 };
retryReachRuntime.OnWalk = (_, direction) => { if (direction == 0) { retryReachState.X = 4; retryReachState.Y = 4; } };
DevilKingTargetStepResult retryReached = DevilKingTargetPolicy.GotoTargetXY(retryReachState, retryReachRuntime);
Check(retryReached.ReachedTarget && retryReached.WalkDirections.SequenceEqual(new[] { 7, 0 }), "retry reaching target stops immediately");

Console.WriteLine("Devil king target policy checks passed.");

static void Check(bool value, string name)
{
    if (!value) throw new InvalidOperationException("Failed: " + name);
}

sealed class Runtime : IDevilKingTargetRuntime
{
    public int Direction { get; set; }
    public int RandomValue { get; set; }
    public List<string> Calls { get; } = new();
    public Action<DevilKingTargetState, int>? OnWalk { get; set; }
    public int GetNextDirection(int x, int y, int targetX, int targetY)
    {
        Calls.Add($"direction:{x},{y}->{targetX},{targetY}");
        return Direction;
    }
    public int NextRandom(int exclusiveUpperBound)
    {
        Calls.Add("random:" + exclusiveUpperBound);
        if (RandomValue < 0 || RandomValue >= exclusiveUpperBound) throw new InvalidOperationException("invalid test random");
        return RandomValue;
    }
    public bool WalkTo(DevilKingTargetState state, int direction, bool allowOccupied)
    {
        Calls.Add($"walk:{direction}:{allowOccupied.ToString().ToLowerInvariant()}");
        OnWalk?.Invoke(state, direction);
        return false;
    }
}
