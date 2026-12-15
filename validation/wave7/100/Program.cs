using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var date = new DateOnly(2026, 12, 14);
var local = new DateTime(2026, 12, 14, 9, 30, 40);
var daily = new BackupObjectScheduleState(Mode: 0, Status: 0, StartBackupTick: 10,
    TodayDate: date, ErrorCount: 3);
var dailyMiss = DataBackupObjectSchedulePolicy.OnRun(daily, local, 20, 9, 31);
Check(!dailyMiss.ShouldBeginBackup && dailyMiss.State == daily,
    "daily mode only matches the configured local hour and minute; it does not catch up");
var dailyStart = DataBackupObjectSchedulePolicy.OnRun(daily, local, 20, 9, 30);
Check(dailyStart.ShouldBeginBackup && dailyStart.State.Status == 1 && dailyStart.State.ErrorCount == 3,
    "daily match enters status 1 before filesystem/archive work");
var dailyComplete = DataBackupObjectSchedulePolicy.CompleteBackupBody(dailyStart.State);
Check(dailyComplete.Status == 2, "normal completion reaches the source status 2 assignment");
var dailyStillSameDay = DataBackupObjectSchedulePolicy.OnRun(
    dailyComplete with { ErrorCount = 5 }, local.AddMinutes(1), 21, 9, 30);
Check(dailyStillSameDay.State.Status == 2 && dailyStillSameDay.State.ErrorCount == 0,
    "daily status 2 clears errors but stays done until the constructor date differs");
var dailyNextDate = DataBackupObjectSchedulePolicy.OnRun(
    dailyComplete with { ErrorCount = 5 }, local.AddDays(1), 22, 9, 30);
Check(dailyNextDate.State.Status == 0 && dailyNextDate.State.ErrorCount == 0,
    "daily status 2 resets status after the stored constructor date changes");
var dailyWedged = DataBackupObjectSchedulePolicy.OnRun(dailyStart.State, local, 23, 9, 30);
Check(!dailyWedged.ShouldBeginBackup && dailyWedged.State.Status == 1,
    "an interrupted backup body leaves status 1 and is not retried");

var elapsedInterval = DataBackupObjectSchedulePolicy.GetIntervalMilliseconds(1, 30);
Check(elapsedInterval == 3_630_000,
    "elapsed mode preserves the source's 1000-millisecond multiplier for minute");
var elapsed = new BackupObjectScheduleState(Mode: 1, Status: 0, StartBackupTick: 100,
    TodayDate: date, ErrorCount: 4);
var elapsedAtBoundary = DataBackupObjectSchedulePolicy.OnRun(elapsed, local, 100 + elapsedInterval, 1, 30);
Check(!elapsedAtBoundary.ShouldBeginBackup && elapsedAtBoundary.State.Status == 2,
    "elapsed mode uses strict greater-than and moves status 0 to 2 even when not due");
var elapsedReset = DataBackupObjectSchedulePolicy.OnRun(elapsedAtBoundary.State, local, 100 + elapsedInterval, 1, 30);
Check(!elapsedReset.ShouldBeginBackup && elapsedReset.State.Status == 0 && elapsedReset.State.ErrorCount == 0,
    "elapsed mode status 2 resets to 0 and clears errors on the next callback");
var elapsedStart = DataBackupObjectSchedulePolicy.OnRun(elapsed, local, 101 + elapsedInterval, 1, 30);
Check(elapsedStart.ShouldBeginBackup && elapsedStart.State.Status == 1 &&
      elapsedStart.State.StartBackupTick == 101 + elapsedInterval,
    "elapsed mode stores the new tick before starting backup work");
var elapsedDisabled = DataBackupObjectSchedulePolicy.OnRun(elapsed with { Enabled = false }, local,
    101 + elapsedInterval, 1, 30);
Check(!elapsedDisabled.ShouldBeginBackup && elapsedDisabled.State == (elapsed with { Enabled = false }),
    "disabled backup jobs return before changing scheduler state");
var unknownMode = DataBackupObjectSchedulePolicy.OnRun(elapsed with { Mode = 2, Status = 0 }, local,
    uint.MaxValue, 1, 30);
Check(!unknownMode.ShouldBeginBackup && unknownMode.State.Mode == 2 && unknownMode.State.Status == 0,
    "Pascal case statement ignores mode values other than zero and one");

Console.WriteLine("DataBackUp1 schedule policy checks passed.");
