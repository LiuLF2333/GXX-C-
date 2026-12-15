using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var first = new EqualByValue("same");
var second = new EqualByValue("same");
var trailing = new object();
var items = new List<object?> { first, second, null, trailing };
var events = new List<(object? Item, JClassesListNotification Action)>();

var extracted = JClassesExtractPolicy.Extract(items, second, (item, action) => events.Add((item, action)));
Check(ReferenceEquals(second, extracted), "returns requested object identity");
Check(items.Count == 3 && ReferenceEquals(items[0], first) && items[1] is null && ReferenceEquals(items[2], trailing),
    "removes first reference-identical entry only");
Check(events.Count == 1 && ReferenceEquals(events[0].Item, second) && events[0].Action == JClassesListNotification.Extracted,
    "successful extraction emits only lnExtracted");

events.Clear();
var extractedNull = JClassesExtractPolicy.Extract(items, null, (item, action) => events.Add((item, action)));
Check(extractedNull is null && items.Count == 2 && ReferenceEquals(items[1], trailing), "nil extraction removes first nil slot");
Check(events.Count == 1 && events[0].Item is null && events[0].Action == JClassesListNotification.Extracted,
    "nil match still emits lnExtracted with nil");

events.Clear();
var missing = new EqualByValue("same");
int countBeforeMiss = items.Count;
Check(JClassesExtractPolicy.Extract(items, missing, (item, action) => events.Add((item, action))) is null,
    "value-equal but different reference is not found");
Check(items.Count == countBeforeMiss && events.Count == 0, "miss is side-effect free");

var throwingList = new List<object?> { first, second };
bool notifiedAfterRemoval = false;
try
{
    JClassesExtractPolicy.Extract(throwingList, first, (item, action) =>
    {
        notifiedAfterRemoval = throwingList.Count == 1 && ReferenceEquals(throwingList[0], second)
            && ReferenceEquals(item, first) && action == JClassesListNotification.Extracted;
        throw new InvalidOperationException("notification");
    });
    throw new InvalidOperationException("Expected notification exception");
}
catch (InvalidOperationException ex) when (ex.Message == "notification") { }
Check(notifiedAfterRemoval && throwingList.Count == 1 && ReferenceEquals(throwingList[0], second),
    "notification failure propagates after committed removal");

Console.WriteLine("Wave6 JClasses Extract checks passed.");

sealed record EqualByValue(string Value);
