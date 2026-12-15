using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}
static void ThrowsSame(Exception expected, Action action, string message)
{
    try { action(); }
    catch (Exception actual) when (ReferenceEquals(actual, expected)) { return; }
    throw new InvalidOperationException(message);
}

var normal = new RecordingHost();
Wave7_056_TemporaryListClear.OnClick(normal);
Sequence(["lock", "backing-clear", "unlock", "view-clear"], normal.Events,
    "backing records clear under outer lock, then unlock, then clear visible list");
Check(normal.LockDepth == 0 && normal.BackingCount == 0 && normal.VisibleCount == 0,
    "normal completion leaves both stores cleared and lock released");

var empty = new RecordingHost { BackingCount = 0, VisibleCount = 0 };
Wave7_056_TemporaryListClear.OnClick(empty);
Sequence(["lock", "backing-clear", "unlock", "view-clear"], empty.Events,
    "empty lists still invoke both clear operations in source order");

var clearFailure = new IOException("record dispose failed");
var backingFails = new RecordingHost { BackingFailure = clearFailure };
ThrowsSame(clearFailure, () => Wave7_056_TemporaryListClear.OnClick(backingFails),
    "backing clear error propagates unchanged");
Sequence(["lock", "backing-clear"], backingFails.Events,
    "backing clear failure skips outer unlock and UI clear (no finally in Delphi handler)");
Check(backingFails.LockDepth == 1 && backingFails.VisibleCount == 3,
    "backing failure leaves lock held and view unchanged");

var unlockFailure = new InvalidOperationException("unlock failed");
var unlockFails = new RecordingHost { UnlockFailure = unlockFailure };
ThrowsSame(unlockFailure, () => Wave7_056_TemporaryListClear.OnClick(unlockFails),
    "unlock failure propagates unchanged");
Sequence(["lock", "backing-clear", "unlock"], unlockFails.Events,
    "unlock failure prevents view clear");
Check(unlockFails.LockDepth == 1 && unlockFails.BackingCount == 0 && unlockFails.VisibleCount == 3,
    "unlock failure leaves cleared backing data but unchanged view");

var lockFailure = new InvalidOperationException("lock failed");
var lockFails = new RecordingHost { LockFailure = lockFailure };
ThrowsSame(lockFailure, () => Wave7_056_TemporaryListClear.OnClick(lockFails),
    "lock failure propagates");
Sequence(["lock"], lockFails.Events, "lock failure prevents all later calls");
Check(lockFails.BackingCount == 3 && lockFails.VisibleCount == 3,
    "lock failure changes neither backing data nor view");

bool nullRejected = false;
try { Wave7_056_TemporaryListClear.OnClick(null!); }
catch (ArgumentNullException ex) when (ex.ParamName == "host") { nullRejected = true; }
Check(nullRejected, "missing host is explicit rather than silent");

Console.WriteLine("Wave7/056 temporary-list clear checks passed.");

sealed class RecordingHost : IWave7TemporaryListClearHost
{
    public List<string> Events { get; } = [];
    public int LockDepth { get; private set; }
    public int BackingCount { get; set; } = 3;
    public int VisibleCount { get; set; } = 3;
    public Exception? LockFailure { get; init; }
    public Exception? BackingFailure { get; init; }
    public Exception? UnlockFailure { get; init; }

    public void LockGlobalAddressList()
    {
        Events.Add("lock");
        if (LockFailure is not null) throw LockFailure;
        LockDepth++;
    }

    public void ClearGlobalAddressListBackingStore()
    {
        Events.Add("backing-clear");
        if (BackingFailure is not null) throw BackingFailure;
        if (LockDepth == 0) throw new InvalidOperationException("backing clear must run under lock");
        BackingCount = 0;
    }

    public void UnlockGlobalAddressList()
    {
        Events.Add("unlock");
        if (UnlockFailure is not null) throw UnlockFailure;
        LockDepth--;
    }

    public void ClearTemporaryListView()
    {
        Events.Add("view-clear");
        if (LockDepth != 0) throw new InvalidOperationException("view clear must follow unlock");
        VisibleCount = 0;
    }
}
