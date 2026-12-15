using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var entries = new List<TMonterStruckDamageAbsorb>
{
    new("first", 1, 1, 0, 1),
    new("permanent", 1, 1, 0, 0),
    new("last", 1, 1, 0, 1)
};
var ticks = new Queue<uint>([1_000, 999]);
var events = new List<string>();
StruckDamageExpiryPolicy.Run(entries, () =>
{
    uint tick = ticks.Dequeue();
    events.Add($"tick:{tick}");
    return tick;
}, item => events.Add($"dispose:{item.MonsterName}"));

Check(entries.Select(entry => entry.MonsterName).SequenceEqual(["first", "permanent"]),
    "each timed record samples its own tick; expiration of the later entry does not expire an earlier entry");
Check(events.SequenceEqual(["tick:1000", "dispose:last", "tick:999"]),
    "reverse traversal skips permanent records without sampling time and disposes before the next iteration");

var failureEntries = new List<TMonterStruckDamageAbsorb>
{
    new("keep", 1, 1, 0, 1), new("throw", 1, 1, 0, 1)
};
int tickCalls = 0;
bool propagated = false;
try
{
    StruckDamageExpiryPolicy.Run(failureEntries, () => { tickCalls++; return 1_000; }, item =>
    {
        if (item.MonsterName == "throw") throw new InvalidOperationException("dispose");
    });
}
catch (InvalidOperationException exception) when (exception.Message == "dispose")
{
    propagated = true;
}
Check(propagated && tickCalls == 1, "dispose exception propagates and stops the reverse sweep");
Check(failureEntries.Select(entry => entry.MonsterName).SequenceEqual(["keep", "throw"]),
    "failed disposal occurs before deletion and preserves the throwing entry and unvisited entries");

Console.WriteLine("StruckDamageExpiryPolicy checks passed.");

