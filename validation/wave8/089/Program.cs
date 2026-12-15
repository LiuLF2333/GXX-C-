using GameOfGeeM2.CSharp.SelGate;

var completed = new List<string>();
var workers = new List<Worker?> { new("first"), new("second"), new("third") };
var threadCount = workers.Count;
Wave8_089_WorkerDisposeOrderPolicy.DisposeWorkers(
    workers,
    worker => completed.Add(worker.Name),
    value => threadCount = value);
Assert(completed.SequenceEqual(new[] { "first", "second", "third" }), "normal disposal order");
Assert(workers.All(worker => worker is null), "normal path clears every slot");
Assert(threadCount == 0, "normal path clears thread count after loop");

var failure = new InvalidOperationException("worker destructor failed");
completed.Clear();
workers = new List<Worker?> { new("first"), new("throw"), new("third") };
threadCount = workers.Count;
try
{
    Wave8_089_WorkerDisposeOrderPolicy.DisposeWorkers(
        workers,
        worker =>
        {
            completed.Add(worker.Name);
            if (worker.Name == "throw")
                throw failure;
        },
        value => threadCount = value);
    throw new InvalidOperationException("expected worker disposal failure");
}
catch (InvalidOperationException ex) when (ReferenceEquals(ex, failure))
{
}

Assert(completed.SequenceEqual(new[] { "first", "throw" }), "exception stops at failing worker");
Assert(workers[0] is null && workers[1] is null && workers[2]?.Name == "third", "FreeAndNil clears current slot before exception, later slots remain");
Assert(threadCount == 3, "thread count is not reset when a destructor fails");

static void Assert(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

sealed record Worker(string Name);
