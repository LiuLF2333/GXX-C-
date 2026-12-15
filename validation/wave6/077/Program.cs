using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var host = new RecordingHost();
Check(SqliteAuctionRenamePolicy.Rename("Old", "New", host), "successful transaction returns true");
Sequence([
    "reset:AuctionOwner", "reset:LastBidder", "reset:AttentionOwner", "begin",
    "bind:AuctionOwner:New", "bind:AuctionOwner:Old", "step:AuctionOwner",
    "bind:LastBidder:New", "bind:LastBidder:Old", "step:LastBidder",
    "bind:AttentionOwner:New", "bind:AttentionOwner:Old", "step:AttentionOwner", "commit",
    "reset:AuctionOwner", "reset:LastBidder", "reset:AttentionOwner"
], host.Events, "pre-reset, update, commit and final-reset ordering matches Delphi");

foreach (string failure in new[] { "begin", "step:AuctionOwner", "step:LastBidder", "step:AttentionOwner", "commit" })
{
    var failed = new RecordingHost { FailAt = failure };
    Check(!SqliteAuctionRenamePolicy.Rename("Old", "New", failed), $"{failure} returns false");
    Check(failed.Events.Contains("report:" + failure), $"{failure} is reported");
    Check(failed.Events.Contains("rollback"), $"{failure} attempts rollback");
    Check(failed.Events.Take(3).SequenceEqual(["reset:AuctionOwner", "reset:LastBidder", "reset:AttentionOwner"]),
        $"{failure} follows statement pre-reset");
    Check(failed.Events.TakeLast(3).SequenceEqual(["reset:AuctionOwner", "reset:LastBidder", "reset:AttentionOwner"]),
        $"{failure} final-resets all statements");
}

var ignoredStepResult = new RecordingHost { StepDoesNotSucceed = true };
Check(SqliteAuctionRenamePolicy.Rename("A", "B", ignoredStepResult),
    "Delphi ignores Step return codes and commits when no exception is raised");

var preResetFailure = new RecordingHost { FailAt = "reset:LastBidder", FailOnFirstMatch = true };
Expect<InvalidOperationException>(() => SqliteAuctionRenamePolicy.Rename("A", "B", preResetFailure),
    "pre-try reset failure propagates without transaction or final reset");
Check(!preResetFailure.Events.Contains("begin") && preResetFailure.Events.Count == 2,
    "pre-reset failure stops before transaction");

var finalResetFailure = new RecordingHost { FailAt = "reset:LastBidder", FailOnFirstMatch = false };
Expect<InvalidOperationException>(() => SqliteAuctionRenamePolicy.Rename("A", "B", finalResetFailure),
    "final reset failure propagates");
Check(finalResetFailure.Events.TakeLast(2).SequenceEqual(["reset:AuctionOwner", "reset:LastBidder"]),
    "final reset exception stops before resetting attention statement");

Console.WriteLine("SqliteAuctionRenamePolicy checks passed.");

static void Check(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException("Failed: " + detail);
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string detail)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"Failed: {detail}; got [{string.Join(",", actual)}]");
}

static void Expect<TException>(Action action, string detail) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException("Failed: expected exception: " + detail);
}

sealed class RecordingHost : ISqliteAuctionRenameHost
{
    private bool failedOnce;
    public List<string> Events { get; } = [];
    public string? FailAt { get; init; }
    public bool FailOnFirstMatch { get; init; } = true;
    public bool StepDoesNotSucceed { get; init; }

    private void Record(string value)
    {
        Events.Add(value);
        bool shouldFail = value == FailAt && (FailOnFirstMatch || failedOnce);
        if (value == FailAt) failedOnce = true;
        if (shouldFail) throw new InvalidOperationException(FailAt);
    }

    public void Reset(AuctionRenameStatement statement) => Record($"reset:{statement}");
    public void BindText(AuctionRenameStatement statement, string value) => Record($"bind:{statement}:{value}");
    public void Step(AuctionRenameStatement statement)
    {
        Record($"step:{statement}");
        _ = StepDoesNotSucceed;
    }
    public void BeginTransaction() => Record("begin");
    public void Commit() => Record("commit");
    public void RollBack() => Record("rollback");
    public void ReportException(Exception exception) => Events.Add("report:" + exception.Message);
}
