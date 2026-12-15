using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var row = new RecordingHost { StepResult = UserShopBusinessFlagPolicy.SqliteRow };
Check(UserShopBusinessFlagPolicy.Update("Hero", true, row), "SQLITE_ROW is the success result checked by Delphi");
Sequence(["reset", "bool:True", "text:Hero", "step", "reset"], row.Events,
    "initial reset, bind order, step, and final reset");

var done = new RecordingHost { StepResult = 101 };
Check(!UserShopBusinessFlagPolicy.Update("Hero", false, done),
    "SQLITE_DONE does not satisfy source's SQLITE_ROW comparison");
Sequence(["reset", "bool:False", "text:Hero", "step", "reset"], done.Events,
    "false result still resets statement");

foreach (string failure in ["reset:first", "bind-bool", "bind-text", "step", "reset:last"])
{
    var failed = new RecordingHost { Failure = failure };
    try
    {
        _ = UserShopBusinessFlagPolicy.Update("A", true, failed);
        throw new InvalidOperationException("expected failure " + failure);
    }
    catch (InvalidOperationException ex) when (ex.Message == failure)
    {
        Check(failed.Events.Contains("reset"), failure + " records reset");
    }
}

Console.WriteLine("UserShopBusinessFlagPolicy checks passed.");

static void Check(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException("Failed: " + detail);
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string detail)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"Failed: {detail}; got [{string.Join(",", actual)}]");
}

sealed class RecordingHost : IUserShopBusinessFlagHost
{
    public int StepResult { get; init; }
    public string? Failure { get; init; }
    public List<string> Events { get; } = [];
    private bool firstReset = true;

    private void Fail(string point)
    {
        if (Failure == point || (point == "reset:last" && Failure == "reset:last" && !firstReset))
            throw new InvalidOperationException(point);
    }

    public void Reset()
    {
        Events.Add("reset");
        if (Failure == "reset:first" && firstReset) throw new InvalidOperationException("reset:first");
        if (Failure == "reset:last" && !firstReset) throw new InvalidOperationException("reset:last");
        firstReset = false;
    }
    public void BindBool(bool value) { Events.Add("bool:" + value); Fail("bind-bool"); }
    public void BindText(string humanName) { Events.Add("text:" + humanName); Fail("bind-text"); }
    public int Step() { Events.Add("step"); Fail("step"); return StepResult; }
}
