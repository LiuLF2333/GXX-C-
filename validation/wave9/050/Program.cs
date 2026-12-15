using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// Both the reference policy and the production helper must preserve the
// source's $FFFFFFFC mask: after one reader sets state to 2, a second reader's
// masked comparand is 0 and its CAS cannot match.
int delphiState = 0;
Check(Wave9_050_M2LockerPackedStatePolicy.BeginRead(ref delphiState, TimeSpan.FromMilliseconds(15)),
    "reference first read enters");
Check(delphiState == 2, "reference reader increments packed state by two");
Check(!Wave9_050_M2LockerPackedStatePolicy.BeginRead(ref delphiState, TimeSpan.FromMilliseconds(8)),
    "reference mask prevents a second reader from matching state 2");
Check(delphiState == 2, "reference timed-out reader leaves the first state intact");
Wave9_050_M2LockerPackedStatePolicy.EndRead(ref delphiState);
Check(delphiState == 0, "reference read unlock subtracts two");

int productionState = 0;
Check(M2Locker.BeginRead(ref productionState, TimeSpan.FromMilliseconds(15)), "production first read enters");
Check(productionState == 2, "production reader increments packed state by two");
Check(!M2Locker.BeginRead(ref productionState, TimeSpan.FromMilliseconds(8)),
    "production helper preserves Delphi's single-reader mask behavior");
Check(productionState == 2, "production timed-out second reader leaves the state intact");
M2Locker.EndRead(ref productionState);
Check(productionState == 0, "production read unlock subtracts two");

foreach (var initialState in new[] { 0, 1, 2, 3, 4, 5, 8 })
{
    var referenceState = initialState;
    var actualState = initialState;
    var referenceResult = Wave9_050_M2LockerPackedStatePolicy.BeginRead(
        ref referenceState, TimeSpan.FromMilliseconds(8));
    var actualResult = M2Locker.BeginRead(ref actualState, TimeSpan.FromMilliseconds(8));
    Check(actualResult == referenceResult && actualState == referenceState,
        $"production BeginRead matches Delphi for packed state {initialState}");
}

productionState = 0;
Check(M2Locker.BeginWrite(ref productionState, TimeSpan.FromMilliseconds(15)), "production writer enters clear state");
Check(productionState == 1, "production writer sets bit zero");
Check(!M2Locker.BeginRead(ref productionState, TimeSpan.FromMilliseconds(8)), "production reader waits behind writer");
Check(productionState == 1, "blocked reader does not alter writer state");
M2Locker.EndWrite(ref productionState);
Check(productionState == 0, "production write unlock clears packed state");

productionState = 2;
Check(!M2Locker.BeginWrite(ref productionState, TimeSpan.FromMilliseconds(8)),
    "production writer times out against an existing reader");
Check(productionState == 2, "timed-out writer leaves existing reader state intact");
M2Locker.EndRead(ref productionState);
Check(productionState == 0, "remaining reader can release after writer timeout");

// Preserve the source's precise packed-mask outcome for higher counts: state
// 4 masks to 4, so BeginWrite changes it to 5 and returns before draining readers.
productionState = 4;
delphiState = 4;
Check(Wave9_050_M2LockerPackedStatePolicy.BeginWrite(ref delphiState, TimeSpan.FromMilliseconds(15)),
    "reference writer follows source CAS at packed state four");
Check(M2Locker.BeginWrite(ref productionState, TimeSpan.FromMilliseconds(15)),
    "production writer matches source CAS at packed state four");
Check(productionState == delphiState && productionState == 5,
    "production preserves the source's early return with packed state five");

Console.WriteLine("Wave9/050 M2Locker packed-state differential checks passed.");
