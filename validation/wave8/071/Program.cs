using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var noEntries = new List<RunEntry>();
int noEntryClockReads = 0;
Wave8_071_RunTickReadPolicy.Run(
    noEntries, e => e.Start, e => e.Duration,
    () => { noEntryClockReads++; return 0; }, _ => { });
Check(noEntryClockReads == 0, "empty list does not read the clock");

var permanentEntries = new List<RunEntry> { new("permanent", 10, 0) };
int permanentClockReads = 0;
Wave8_071_RunTickReadPolicy.Run(
    permanentEntries, e => e.Start, e => e.Duration,
    () => { permanentClockReads++; return 0; }, _ => { });
Check(permanentClockReads == 0 && permanentEntries.Count == 1,
    "permanent entry short-circuits before reading the clock");

var entries = new List<RunEntry>
{
    new("first", 0, 1),
    new("second", 0, 1),
};
var clockValues = new Queue<uint>(new uint[] { 999, 1_000 });
var clockReadOrder = new List<string>();
var disposed = new List<string>();
string currentEntryName = "";
Wave8_071_RunTickReadPolicy.Run(
    entries,
    e => e.Start,
    e => { currentEntryName = e.Name; return e.Duration; },
    () =>
    {
        clockReadOrder.Add(currentEntryName);
        return clockValues.Dequeue();
    },
    e => disposed.Add(e.Name));
Check(clockReadOrder.SequenceEqual(new[] { "second", "first" }),
    "timed entries read the clock in reverse traversal order");
Check(disposed.SequenceEqual(new[] { "first" }) && entries.Count == 1 &&
      entries[0].Name == "second",
    "each entry uses its own tick reading at the expiry boundary");

Console.WriteLine("Wave8/071 Run tick-read policy checks passed.");

sealed record RunEntry(string Name, uint Start, uint Duration);
