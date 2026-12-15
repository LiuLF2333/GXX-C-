using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
static void Same(WalkabilityMark expected, WalkabilityMark actual, string message) => Check(expected == actual, $"{message}: expected {expected}, got {actual}");

var closed = CastleDoorWalkabilityPolicy.BuildMarks(10, 20, CastleDoorWalkState.Closed);
Check(closed.Count == 12, "closed emits three clear marks plus nine gate marks");
Same(new(10, 18, true), closed[0], "first upper clear");
Same(new(11, 19, true), closed[1], "second upper clear");
Same(new(11, 18, true), closed[2], "third upper clear");
for (int i = 3; i < closed.Count; i++) Check(!closed[i].CanWalk, "closed gate cells are blocked");

var broken = CastleDoorWalkabilityPolicy.BuildMarks(-3, 4, CastleDoorWalkState.Broken);
Check(broken.Count == 12, "broken has the same base pass as open/closed");
for (int i = 3; i < broken.Count; i++) Check(broken[i].CanWalk, "broken gate cells are walkable");

var open = CastleDoorWalkabilityPolicy.BuildMarks(10, 20, CastleDoorWalkState.Open);
Check(open.Count == 15, "open repeats upper cells after the state pass");
for (int i = 3; i < 12; i++) Check(open[i].CanWalk, "open base cells are walkable");
Same(new(10, 18, false), open[12], "open final upper reset one");
Same(new(11, 19, false), open[13], "open final upper reset two");
Same(new(11, 18, false), open[14], "open final upper reset three");
Console.WriteLine("CastleDoorWalkabilityPolicy checks passed.");
