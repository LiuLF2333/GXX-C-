using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}

// Source acquires the read lock from the first global read, then independently
// re-reads g_MultiThreadRun in finally to decide whether it releases that lock.
var events = new List<string>();
bool multiThreadRunAtFinally = false;
ConfigMonGenLockPolicy.RunScan(
    lockBeforeScan: true,
    multiThreadRunAtFinally: () => { events.Add("read-finally:true->false"); return multiThreadRunAtFinally; },
    lockRead: () => events.Add("lock"),
    scan: () => { events.Add("scan"); multiThreadRunAtFinally = false; },
    unlockRead: () => events.Add("unlock"));
Sequence(["lock", "scan", "read-finally:true->false"], events,
    "true before scan then false at finally leaves the Delphi lock unreleased");

// Conversely, a false initial read followed by true at finally attempts an unlock
// even though this call did not acquire the lock, exactly as the two source reads do.
events.Clear();
bool runFlag = false;
ConfigMonGenLockPolicy.RunScan(false, () => { events.Add("read-finally"); return runFlag; },
    () => events.Add("lock"), () => { events.Add("scan"); runFlag = true; }, () => events.Add("unlock"));
Sequence(["scan", "read-finally", "unlock"], events,
    "false before scan then true at finally causes an unlock attempt");

// Scan exceptions still enter finally; when the final flag is true, unlock runs and
// the original scan exception propagates if unlocking succeeds.
events.Clear();
var scanFailure = new InvalidOperationException("scan failed");
Exception? observed = null;
try
{
    ConfigMonGenLockPolicy.RunScan(true, () => { events.Add("read-finally"); return true; },
        () => events.Add("lock"), () => { events.Add("scan"); throw scanFailure; },
        () => events.Add("unlock"));
}
catch (Exception ex) { observed = ex; }
Check(ReferenceEquals(observed, scanFailure), "scan exception propagates when unlock succeeds");
Sequence(["lock", "scan", "read-finally", "unlock"], events,
    "exceptional scan still performs the finally flag read and unlock");

// Delphi lock acquisition occurs before entering try: a lock failure prevents scan
// and does not execute the finally block.
events.Clear();
var lockFailure = new InvalidOperationException("lock failed");
observed = null;
try
{
    ConfigMonGenLockPolicy.RunScan(true, () => { events.Add("read-finally"); return true; },
        () => { events.Add("lock"); throw lockFailure; }, () => events.Add("scan"),
        () => events.Add("unlock"));
}
catch (Exception ex) { observed = ex; }
Check(ReferenceEquals(observed, lockFailure), "lock exception propagates unchanged");
Sequence(["lock"], events, "lock failure occurs before try/finally");

// An exception raised by the finally unlock replaces the in-flight scan exception.
events.Clear();
var unlockFailure = new IOException("unlock failed");
observed = null;
try
{
    ConfigMonGenLockPolicy.RunScan(true, () => true, () => events.Add("lock"),
        () => { events.Add("scan"); throw scanFailure; },
        () => { events.Add("unlock"); throw unlockFailure; });
}
catch (Exception ex) { observed = ex; }
Check(ReferenceEquals(observed, unlockFailure), "finally unlock exception masks scan exception");
Sequence(["lock", "scan", "unlock"], events, "unlock exception follows source finally ordering");

Console.WriteLine("ConfigMonGen lock flag re-read checks passed.");
