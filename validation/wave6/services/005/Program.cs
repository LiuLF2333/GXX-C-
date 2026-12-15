using GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var events = new List<string>();
var owner = new RecordingLock(events);
var output = new HumanBaseInfoOutputs { Sex = 11, Job = 12, Level = 13, LastLogin = 14 };
bool returned = HumanBaseInfoPolicy.GetBaseInfo("Hero", output, owner, (name, fields) =>
{
    events.Add("query:" + name);
    fields.Sex = 1;
    fields.Job = 2;
    fields.Level = 88;
    fields.LastLogin = 20261213;
    return true;
});
Check(returned, "successful backend result passes through");
Check((output.Sex, output.Job, output.Level, output.LastLogin) == (1, 2, 88, 20261213), "successful output values pass through");
Check(events.SequenceEqual(new[] { "lock", "query:Hero", "unlock" }), "lock, backend query, unlock order");

events.Clear();
output = new HumanBaseInfoOutputs { Sex = 20, Job = 21, Level = 22, LastLogin = 23 };
returned = HumanBaseInfoPolicy.GetBaseInfo("Partial", output, owner, (name, fields) =>
{
    events.Add("query:" + name);
    fields.Sex = 0;
    fields.Level = 44;
    throw new InvalidOperationException("backend");
});
Check(!returned, "exception path returns initialized False");
Check((output.Sex, output.Job, output.Level, output.LastLogin) == (0, 21, 44, 23), "exception does not roll back partially assigned var outputs");
Check(events.SequenceEqual(new[] { "lock", "query:Partial", "unlock" }), "exception path unlocks and emits no diagnostic callback");

bool lockFailurePropagated = false;
try
{
    HumanBaseInfoPolicy.GetBaseInfo("LockFail", new HumanBaseInfoOutputs(), new RecordingLock(events) { FailEnter = true }, (_, _) => true);
}
catch (ApplicationException ex) { lockFailurePropagated = ex.Message == "lock"; }
Check(lockFailurePropagated, "lock acquisition failure occurs outside the protected backend exception handler");

Console.WriteLine("HumanBaseInfoPolicy checks passed.");

sealed class RecordingLock(List<string> events) : IHumanBaseInfoLock
{
    public bool FailEnter { get; init; }
    public void Enter()
    {
        events.Add("lock");
        if (FailEnter) throw new ApplicationException("lock");
    }
    public void Exit() => events.Add("unlock");
}
