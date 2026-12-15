using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var day = new DateOnly(2026, 12, 14);
var now = new DateTime(2026, 12, 14, 8, 15, 20);

// DataBackUp.pas uses minutes * 60 * 1000 for its elapsed mode and wraps as a LongWord.
Check(BackupTaskSchedulePolicy.GetIntervalMilliseconds(1, 2) == 3_720_000,
    "DataBackUp interval uses real minutes");
var wrapped = new BackupTaskScheduleState(1, day, false, 0xFFFF_FFF0u);
var wrappedRun = BackupTaskSchedulePolicy.OnRun(wrapped, now, 0x20u, 0, 0);
Check(wrappedRun.ShouldRun && wrappedRun.State.BackupTick == 0x20u,
    "DataBackUp interval uses unsigned tick subtraction across rollover");

// The older DataBackUp1.pas object intentionally uses minute * 1000 and a status
// transition even when the interval is not yet due.
Check(DataBackupObjectSchedulePolicy.GetIntervalMilliseconds(1, 2) == 3_602_000,
    "DataBackUp1 interval preserves the source minute * 1000 expression");
var objectState = new BackupObjectScheduleState(1, 0, 100u, day, 4);
var notDue = DataBackupObjectSchedulePolicy.OnRun(objectState, now, 100u + 3_602_000u, 1, 2);
Check(!notDue.ShouldBeginBackup && notDue.State.Status == 2,
    "DataBackUp1 status 0 transitions to status 2 when strict interval is not due");
var reset = DataBackupObjectSchedulePolicy.OnRun(notDue.State, now, 200u, 1, 2);
Check(reset.State.Status == 0 && reset.State.ErrorCount == 0,
    "DataBackUp1 status 2 resets on the next callback");

// Unknown DataBackUp1 modes are ignored by its Pascal case statement.
var unknown = objectState with { Mode = 2 };
var ignored = DataBackupObjectSchedulePolicy.OnRun(unknown, now, uint.MaxValue, 1, 2);
Check(!ignored.ShouldBeginBackup && ignored.State == unknown,
    "unknown DataBackUp1 mode has no scheduling side effect");

Console.WriteLine("GameCenter schedule edge checks passed.");
