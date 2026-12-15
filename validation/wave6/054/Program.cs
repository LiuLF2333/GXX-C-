using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Sequence(params string[] expected)
{
    if (!Host.Events.SequenceEqual(expected))
        throw new InvalidOperationException($"Expected [{string.Join(",", expected)}], got [{string.Join(",", Host.Events)}]");
}

// Strict walk threshold and point-count gate.
var state = NewState();
var host = new Host();
Check(!MoveSuperGuardPatrolPolicy.TickNoTargetPatrol(state, [new(1, 1)], 100, host), "one point disables patrol");
state.WalkTick = 100;
state.WalkSpeed = 20;
state.WalkDelay = 5;
Check(!MoveSuperGuardPatrolPolicy.TickNoTargetPatrol(state, [new(1, 1), new(2, 2)], 125, host), "walk threshold is strict");
Check(MoveSuperGuardPatrolPolicy.TickNoTargetPatrol(state, [new(1, 1), new(2, 2)], 126, host), "walk occurs one tick beyond threshold");
Check(state.WaypointIndex == 1 && state.TargetX == 2 && state.TargetY == 2, "increments waypoint before selecting point");
Check(state.KeepMaxCount == 3 && state.KeepCount == 1, "max keep is chebyshev distance plus ties-even half");
Sequence("set:2,2", "goto");

// Arrival resets target then advances; walk count crossing step enables pause but current walk completes.
Host.Events.Clear();
state.CurrentX = 2;
state.CurrentY = 2;
state.WalkCount = 1;
state.WalkStep = 1;
state.WalkTick = 126;
Check(MoveSuperGuardPatrolPolicy.TickNoTargetPatrol(state, [new(1, 1), new(2, 2), new(7, 2)], 152, host), "arrival chooses next waypoint");
Check(state.WaypointIndex == 2 && state.TargetX == 7 && state.KeepCount == 1, "arrival advances and starts keep counter");
Check(state.WalkWaitLocked && state.WalkWaitTick == 152, "walk pause starts after step count is exceeded");
Sequence("set:7,2", "goto");

// A locked guard pauses until the strict wait duration expires, then moves on that same call.
Host.Events.Clear();
state.WalkTick = 152;
state.WalkWait = 40;
state.WalkWaitTick = 152;
state.WalkWaitLocked = true;
Check(!MoveSuperGuardPatrolPolicy.TickNoTargetPatrol(state, [new(1, 1), new(2, 2), new(7, 2)], 192, host), "wait duration boundary is strict");
Check(state.WalkWaitLocked, "boundary preserves pause lock");
Check(MoveSuperGuardPatrolPolicy.TickNoTargetPatrol(state, [new(1, 1), new(2, 2), new(7, 2)], 193, host), "expired pause resumes immediately");
Check(!state.WalkWaitLocked, "expired wait unlocks");
Sequence("goto");

// Keep-limit uses strict > and wrap arithmetic mirrors M2Share.tick_diff.
Host.Events.Clear();
state.WalkWaitLocked = false;
state.WalkCount = 0;
state.WalkStep = 10;
state.WalkTick = 193;
state.CurrentX = 7;
state.CurrentY = 2;
state.TargetX = 7;
state.KeepCount = 0;
state.KeepMaxCount = 2;
Check(MoveSuperGuardPatrolPolicy.TickNoTargetPatrol(state, [new(1, 1), new(2, 2), new(7, 2)], 219, host), "arrival at existing target advances again");
Check(state.WaypointIndex == 0, "last waypoint wraps to zero");
Check(MoveSuperGuardPatrolPolicy.TickDiff(uint.MaxValue - 2, 2) == 4, "tick diff keeps source wrap arithmetic");

// Source host failure occurs after state/tick mutations and propagates without rollback.
var failState = NewState();
failState.WalkTick = 0;
var failing = new Host { ThrowOnSet = true };
bool propagated = false;
try { MoveSuperGuardPatrolPolicy.TickNoTargetPatrol(failState, [new(0, 0), new(4, 0)], 1, failing); }
catch (InvalidOperationException ex) when (ex.Message == "SetTargetXY") { propagated = true; }
Check(propagated && failState.WalkTick == 1 && failState.WaypointIndex == 1 && failState.TargetX == 4,
    "SetTargetXY failure propagates after prior source mutations");
Check(failState.KeepCount == 0, "failure before later keep-state writes does not roll them forward");

Console.WriteLine("MoveSuperGuard patrol checks passed.");

static MoveSuperGuardPatrolState NewState() => new()
{
    CurrentX = 0, CurrentY = 0, WalkTick = 0, WalkSpeed = 0,
    WalkDelay = 0, WalkStep = 100
};

sealed class Host : IMoveSuperGuardPatrolHost
{
    public static List<string> Events { get; } = [];
    public bool ThrowOnSet { get; init; }

    public void SetTargetXY(int x, int y)
    {
        Events.Add($"set:{x},{y}");
        if (ThrowOnSet) throw new InvalidOperationException("SetTargetXY");
    }

    public void GotoTargetXY() => Events.Add("goto");
}

