using GameOfGeeM2.CSharp.M2Engine.RecoveredHandlers;

var events = new List<string>();
var visible = true;
ViewSessionRefreshVisibilityPolicy.Refresh(
    () => events.Add("status"),
    () => { events.Add("hide"); visible = false; },
    () => events.Add("clear"),
    () => events.Add("lock"),
    () => events.Add("rows"),
    () => events.Add("unlock"),
    () => { events.Add("show"); visible = true; });
Check(events.SequenceEqual(["status", "hide", "clear", "lock", "rows", "unlock", "show"]), "success order");
Check(visible, "successful refresh restores grid visibility");

events.Clear();
visible = true;
var refreshFailure = new InvalidOperationException("refresh failed");
var observed = Capture(() => ViewSessionRefreshVisibilityPolicy.Refresh(
    () => events.Add("status"),
    () => { events.Add("hide"); visible = false; },
    () => events.Add("clear"),
    () => events.Add("lock"),
    () => { events.Add("rows"); throw refreshFailure; },
    () => events.Add("unlock"),
    () => { events.Add("show"); visible = true; }));
Check(ReferenceEquals(observed, refreshFailure), "refresh exception is preserved");
Check(events.SequenceEqual(["status", "hide", "clear", "lock", "rows", "unlock"]), "exception still unlocks but skips show");
Check(!visible, "refresh exception leaves grid hidden as Delphi does");

events.Clear();
visible = true;
var lockFailure = new InvalidOperationException("lock failed");
observed = Capture(() => ViewSessionRefreshVisibilityPolicy.Refresh(
    () => events.Add("status"),
    () => { events.Add("hide"); visible = false; },
    () => events.Add("clear"),
    () => { events.Add("lock"); throw lockFailure; },
    () => events.Add("rows"),
    () => events.Add("unlock"),
    () => { events.Add("show"); visible = true; }));
Check(ReferenceEquals(observed, lockFailure), "lock exception is preserved");
Check(events.SequenceEqual(["status", "hide", "clear", "lock"]), "failed lock does not enter protected block");
Check(!visible, "lock exception leaves grid hidden");

Console.WriteLine("ViewSession refresh visibility/finalization checks passed.");

static Exception? Capture(Action action)
{
    try { action(); return null; }
    catch (Exception exception) { return exception; }
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
