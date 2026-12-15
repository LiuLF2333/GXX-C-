using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var entries = new List<TMonterStruckDamageAbsorb?>
{
    new("first", 10, 10, 0, 0), null, new("third", 20, 20, 0, 0)
};
var events = new List<string>();
StruckDamageClearPolicy.Clear(entries, entry => events.Add(entry?.MonsterName ?? "nil"));
Check(entries.Count == 0, "list clears after every entry is freed");
Check(events.SequenceEqual(["first", "nil", "third"]), "frees in original order and passes nil slots through");

var failureEntries = new List<TMonterStruckDamageAbsorb?>
{
    new("one", 1, 1, 0, 0), new("throw", 1, 1, 0, 0), new("three", 1, 1, 0, 0)
};
var failureEvents = new List<string>();
bool propagated = false;
try
{
    StruckDamageClearPolicy.Clear(failureEntries, entry =>
    {
        string name = entry?.MonsterName ?? "nil";
        failureEvents.Add(name);
        if (name == "throw") throw new InvalidOperationException("free failed");
    });
}
catch (InvalidOperationException exception) when (exception.Message == "free failed")
{
    propagated = true;
}
Check(propagated, "free exception propagates");
Check(failureEvents.SequenceEqual(["one", "throw"]), "exception stops later disposals");
Check(failureEntries.Count == 3, "list clear is skipped after failed disposal");

var empty = new List<TMonterStruckDamageAbsorb?>();
int calls = 0;
StruckDamageClearPolicy.Clear(empty, _ => calls++);
Check(calls == 0 && empty.Count == 0, "empty clear is a no-op");

Console.WriteLine("StruckDamageClearPolicy checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Failed: " + message);
}
