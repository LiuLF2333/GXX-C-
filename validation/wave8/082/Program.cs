using GameOfGeeM2.CSharp.ClientHge.DxComponent;

var first = new Component("First");
var last = new Component("Last");

var pending = new List<IInspectableComponent?> { first, null };
var drainedNull = Wave8_082_ShowComponentQueuePolicy.TakeLatestAndClear(pending);
Check(drainedNull is null, "a trailing Delphi nil queue entry suppresses earlier entries");
Check(pending.Count == 0, "the queue is cleared when its latest entry is nil");

pending.Add(null);
pending.Add(last);
var drainedLast = Wave8_082_ShowComponentQueuePolicy.TakeLatestAndClear(pending);
Check(ReferenceEquals(drainedLast, last), "the latest non-null component is retained by identity");
Check(pending.Count == 0, "all older queue entries are discarded");

var emptyCount = pending.Count;
Check(Wave8_082_ShowComponentQueuePolicy.TakeLatestAndClear(pending) is null,
    "an empty queue yields no component");
Check(pending.Count == emptyCount, "an empty queue remains empty");

Console.WriteLine("Wave8/082 TShowComponent queue checks passed.");

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

sealed record Component(string Name) : IInspectableComponent
{
    public string ClassName => "TComponent";
}
