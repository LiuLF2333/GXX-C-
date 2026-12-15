using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var target = new RecordingTarget(initialValue: false);
TempListSortClick.Execute(sender: new object(), tempList: target);
Check(target.Assignments.SequenceEqual(new[] { true }), "handler assigns Sorted=true exactly once");

// The handler calls the setter even when the logical state is already true; VCL's
// setter owns the no-change/RecreateWnd decision.
target = new RecordingTarget(initialValue: true);
TempListSortClick.Execute(sender: null, tempList: target);
Check(target.Assignments.SequenceEqual(new[] { true }), "already-sorted list still receives the setter call");

var expected = new InvalidOperationException("VCL RecreateWnd failed");
var throwing = new RecordingTarget(initialValue: false) { SetterFailure = expected };
try
{
    TempListSortClick.Execute(sender: "ignored", tempList: throwing);
    throw new InvalidOperationException("setter failure must escape");
}
catch (InvalidOperationException actual) when (ReferenceEquals(actual, expected))
{
}
Check(throwing.Assignments.SequenceEqual(new[] { true }), "setter failure occurs after the exact True assignment");

Console.WriteLine("TempListSortClick checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingTarget(bool initialValue) : ITempListSortTarget
{
    public List<bool> Assignments { get; } = [];
    public Exception? SetterFailure { get; init; }
    public bool Sorted
    {
        get => initialValue;
        set
        {
            Assignments.Add(value);
            if (SetterFailure is not null) throw SetterFailure;
        }
    }
}
