using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var values = new List<BatchMove>([new("a", 1), new("b", 2), new("c", 3)]);
var events = new List<string>();
BatchMoveCleanupPolicy.Clear(values, value => events.Add("dispose:" + value.Map));
Require(events.SequenceEqual(["dispose:a", "dispose:b", "dispose:c"]), "records dispose in increasing list order");
Require(values.Count == 0, "list clears after all records are disposed");
events.Add("clear-observed");

values = [new("a", 1), new("b", 2), new("c", 3)];
events.Clear();
try
{
    BatchMoveCleanupPolicy.Clear(values, value =>
    {
        events.Add("dispose:" + value.Map);
        if (value.Map == "b") throw new ReleaseFailure();
    });
    throw new InvalidOperationException("release failure must propagate");
}
catch (ReleaseFailure) { }
Require(events.SequenceEqual(["dispose:a", "dispose:b"]), "release stops at first disposal exception");
Require(values.Count == 3, "exception prevents final list clear");

values = [];
events.Clear();
BatchMoveCleanupPolicy.Clear(values, _ => events.Add("unexpected"));
Require(events.Count == 0 && values.Count == 0, "empty list still clears without disposal");

Console.WriteLine("BatchMoveCleanupPolicy checks passed.");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed record BatchMove(string Map, int X);
sealed class ReleaseFailure : Exception;
