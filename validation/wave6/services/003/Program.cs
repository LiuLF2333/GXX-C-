using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var day1 = new DateOnly(2026, 12, 13);
var state = new BackupTaskScheduleState(0, day1, false, 0xFFFFFF00);
var beforeMinute = BackupTaskSchedulePolicy.OnRun(state, new DateTime(2026, 12, 13, 2, 29, 59), 100, 2, 30);
Check(!beforeMinute.ShouldRun && beforeMinute.State == state, "daily schedule requires exact hour and minute");

var daily = BackupTaskSchedulePolicy.OnRun(state, new DateTime(2026, 12, 13, 2, 30, 59), 100, 2, 30);
Check(daily.ShouldRun && daily.State.TodayBackupTaskOk && daily.State.TodayDate == day1,
    "daily job becomes done at the exact minute and ignores seconds");
var sameMinuteAgain = BackupTaskSchedulePolicy.OnRun(daily.State, new DateTime(2026, 12, 13, 2, 30, 1), 101, 2, 30);
Check(!sameMinuteAgain.ShouldRun && sameMinuteAgain.State == daily.State, "daily job executes once for the date");

var nextDay = BackupTaskSchedulePolicy.OnRun(daily.State, new DateTime(2026, 12, 14, 2, 29, 0), 102, 2, 30);
Check(!nextDay.ShouldRun && nextDay.State.TodayDate == new DateOnly(2026, 12, 14) &&
    !nextDay.State.TodayBackupTaskOk, "day rollover stores the new date and resets the daily flag");
var midnightState = new BackupTaskScheduleState(0, day1, false, 0);
var midnight = BackupTaskSchedulePolicy.OnRun(midnightState, new DateTime(2026, 12, 14, 0, 0, 5), 1, 0, 0);
Check(midnight.ShouldRun && midnight.State.TodayDate == new DateOnly(2026, 12, 14) &&
    !midnight.State.TodayBackupTaskOk, "midnight run is followed by source-ordered date rollover reset");

var intervalState = new BackupTaskScheduleState(1, day1, true, 1000);
uint oneHour = 60u * 60u * 1000u;
var atBoundary = BackupTaskSchedulePolicy.OnRun(intervalState, DateTime.MinValue, unchecked(1000u + oneHour), 1, 0);
Check(!atBoundary.ShouldRun && atBoundary.State == intervalState, "elapsed interval uses strict greater-than comparison");
var afterBoundary = BackupTaskSchedulePolicy.OnRun(intervalState, DateTime.MinValue, unchecked(1001u + oneHour), 1, 0);
Check(afterBoundary.ShouldRun && afterBoundary.State.BackupTick == unchecked(1001u + oneHour),
    "elapsed schedule refreshes tick before backup work begins");
var wrappedTicks = BackupTaskSchedulePolicy.OnRun(
    new BackupTaskScheduleState(255, day1, false, 0xFFFFFFF0), DateTime.MinValue, 0x00000010, 0, 0);
Check(wrappedTicks.ShouldRun && wrappedTicks.State.BackupTick == 0x10,
    "elapsed DWORD subtraction wraps over tick-count rollover");
var wrappedInterval = BackupTaskSchedulePolicy.GetIntervalMilliseconds(ushort.MaxValue, ushort.MaxValue);
Check(wrappedInterval == unchecked(65_535u * 60u * 60u * 1000u + 65_535u * 60u * 1000u),
    "Word hour/minute duration expression preserves 32-bit wraparound");

Console.WriteLine("BackupTaskSchedulePolicy checks passed.");
