using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var a = new AreaToken("a");
var b = new AreaToken("b");
var slots = new List<AreaToken?> { a, null, b };
var released = new List<string>();
SafeAreaOwnershipPolicy.Clear(slots, item => released.Add(item?.Name ?? "nil"));
Check(released.SequenceEqual(new[] { "a", "nil", "b" }), "clear releases in source order and treats nil as a slot");
Check(slots.Count == 0, "owning list clears only after all releases succeed");

var first = new AreaToken("first");
var second = new AreaToken("second");
var third = new AreaToken("third");
var failedSlots = new List<AreaToken?> { first, second, third };
var partialRelease = new List<string>();
bool originalFailure = false;
try
{
    SafeAreaOwnershipPolicy.Clear(failedSlots, item =>
    {
        partialRelease.Add(item?.Name ?? "nil");
        if (ReferenceEquals(item, second)) throw new InvalidOperationException("release failed");
    });
}
catch (InvalidOperationException exception) when (exception.Message == "release failed")
{
    originalFailure = true;
}
Check(originalFailure, "release exceptions propagate unchanged");
Check(partialRelease.SequenceEqual(new[] { "first", "second" }), "release stops at first exception");
Check(failedSlots.SequenceEqual(new AreaToken?[] { first, second, third }),
    "a release exception prevents the final list clear while preserving partial release side effects");

var empty = new List<AreaToken?>();
int emptyReleaseCalls = 0;
SafeAreaOwnershipPolicy.Clear(empty, _ => emptyReleaseCalls++);
Check(emptyReleaseCalls == 0 && empty.Count == 0, "empty list clears without invoking release");

Console.WriteLine("SafeAreaOwnershipPolicy checks passed.");

sealed record AreaToken(string Name);
