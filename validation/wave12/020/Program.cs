using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void Equal(RunGateMainSearchResult actual, int? match, int next, string message) =>
    Check(actual.MatchIndex == match && actual.NextSearchIndex == next, message);

string[] captions = ["Alpha worker", "beta", "ALPHABET", "gamma"];

Equal(RunGateMainSearchPolicy.FindFirst(captions, "  aLpHa  ", 73), 0, 1,
    "first search trims and finds the first case-insensitive substring");
Equal(RunGateMainSearchPolicy.FindFirst(captions, "BETA", 73), 1, 2,
    "first search records the index after the match");
Equal(RunGateMainSearchPolicy.FindFirst(captions, "missing", 73), null, 73,
    "first search with no match preserves the prior index");
Equal(RunGateMainSearchPolicy.FindFirst(captions, "  ", 73), null, 73,
    "empty trimmed first-search text leaves the index unchanged");
Equal(RunGateMainSearchPolicy.FindFirst(captions, "\talpha\t", 73), 0, 1,
    "Delphi Trim removes tabs at the query edges");
Equal(RunGateMainSearchPolicy.FindFirst(captions, "al\tpha", 73), null, 73,
    "Delphi Trim leaves interior tabs in the query");

Equal(RunGateMainSearchPolicy.FindNext(captions, "alpha", 1), 2, 3,
    "next search starts from the tracked index");
Equal(RunGateMainSearchPolicy.FindNext(captions, "alpha", 3), 0, 1,
    "next search resets at count minus one and can select an earlier duplicate");
Equal(RunGateMainSearchPolicy.FindNext(captions, "gamma", 3), 3, 4,
    "wrapped search still includes the final row when it is the only match");
Equal(RunGateMainSearchPolicy.FindNext(captions, "gamma", 2), 3, 4,
    "next search starting before the boundary can find the final row");
Equal(RunGateMainSearchPolicy.FindNext(captions, "missing", 2), null, 2,
    "next search with no match before the boundary preserves the index");
Equal(RunGateMainSearchPolicy.FindNext(captions, "missing", 3), null, 0,
    "next search with no match still preserves the boundary reset to zero");
Equal(RunGateMainSearchPolicy.FindNext(captions, "  ", 3), null, 3,
    "empty trimmed next-search text does not apply the wrap reset");
Equal(RunGateMainSearchPolicy.FindNext([], "anything", 8), null, 0,
    "nonempty next search on an empty list resets to zero and finds nothing");
Equal(RunGateMainSearchPolicy.FindNext(["only"], "only", 0), 0, 1,
    "single-row list wraps to zero then checks its only row");

Console.WriteLine("RunGate uFrmMain search Wave12/020 checks passed.");
