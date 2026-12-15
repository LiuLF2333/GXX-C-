using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var tasks = new List<AliyunSmsTask?> { new("player-a", "npc"), null, new("player-b", null) };
var disposed = new List<string>();
AliyunSmsTaskDrainPolicy.Clear(tasks, task => disposed.Add((string)task.Player!));
Check(disposed.SequenceEqual(new[] { "player-a", "player-b" }), "nonnull records release in order");
Check(tasks.Count == 0, "list clears after every successful release");

var failureTasks = new List<AliyunSmsTask?> { new("first", null), new("second", null), new("third", null) };
var releaseOrder = new List<string>();
bool failed = false;
try
{
    AliyunSmsTaskDrainPolicy.Clear(failureTasks, task =>
    {
        var name = (string)task.Player!;
        releaseOrder.Add(name);
        if (name == "second") throw new InvalidOperationException("dispose failed");
    });
}
catch (InvalidOperationException ex) { failed = ex.Message == "dispose failed"; }
Check(failed, "release exception propagates");
Check(releaseOrder.SequenceEqual(new[] { "first", "second" }), "release stops on failing record");
Check(failureTasks.Count == 3, "list remains uncleared when a record release fails");

var empty = new List<AliyunSmsTask?>();
AliyunSmsTaskDrainPolicy.Clear(empty, _ => throw new InvalidOperationException("unexpected"));
Check(empty.Count == 0, "empty clear skips release callback");
Console.WriteLine("Aliyun SMS task drain policy checks passed.");
