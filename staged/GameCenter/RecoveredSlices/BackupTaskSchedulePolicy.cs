namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>Persistent scheduling fields read and written by DataBackUp.TBackUpTask.</summary>
public readonly record struct BackupTaskScheduleState(
    byte Mode,
    DateOnly TodayDate,
    bool TodayBackupTaskOk,
    uint BackupTick);

/// <summary>One timer callback's scheduling decision and resulting fields.</summary>
public readonly record struct BackupTaskScheduleDecision(
    bool ShouldRun,
    BackupTaskScheduleState State);

/// <summary>
/// Ports the BackUp1/BackUp2 scheduling gates. Filesystem and archive work remain with the host.
/// </summary>
public static class BackupTaskSchedulePolicy
{
    /// <summary>
    /// Applies one Run callback. Mode zero is once per configured wall-clock minute; any other
    /// byte selects the elapsed-tick schedule, matching SetMode's source branch.
    /// </summary>
    public static BackupTaskScheduleDecision OnRun(
        BackupTaskScheduleState state,
        DateTime localNow,
        uint tickCount,
        ushort hour,
        ushort minute)
    {
        DateOnly today = DateOnly.FromDateTime(localNow);
        if (state.Mode != 0)
        {
            uint elapsed = unchecked(tickCount - state.BackupTick);
            uint interval = GetIntervalMilliseconds(hour, minute);
            bool shouldRun = elapsed > interval;
            return new BackupTaskScheduleDecision(shouldRun,
                shouldRun ? state with { BackupTick = tickCount } : state);
        }

        bool runDaily = !state.TodayBackupTaskOk &&
            localNow.Hour == hour && localNow.Minute == minute;
        bool taskDone = runDaily || state.TodayBackupTaskOk;
        DateOnly storedDate = state.TodayDate;

        // Source checks for date rollover after the time-window attempt. A matching run at
        // midnight may therefore set the flag and immediately clear it on the same callback.
        if (storedDate != today)
        {
            storedDate = today;
            taskDone = false;
        }

        return new BackupTaskScheduleDecision(runDaily,
            state with { TodayDate = storedDate, TodayBackupTaskOk = taskDone });
    }

    /// <summary>
    /// Computes the Delphi LongWord interval expression using unchecked 32-bit wraparound.
    /// </summary>
    public static uint GetIntervalMilliseconds(ushort hour, ushort minute)
    {
        uint hours = unchecked((uint)hour * 60u * 60u * 1000u);
        uint minutes = unchecked((uint)minute * 60u * 1000u);
        return unchecked(hours + minutes);
    }
}
