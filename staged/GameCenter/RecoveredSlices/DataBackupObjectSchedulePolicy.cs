namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>
/// Scheduling fields owned by DataBackUp1.pas TBackUpObject. This type is distinct from
/// BackupTaskScheduleState, which models the other GameCenter DataBackUp unit.
/// </summary>
public readonly record struct BackupObjectScheduleState(
    byte Mode,
    ushort Status,
    uint StartBackupTick,
    DateOnly TodayDate,
    int ErrorCount,
    bool Enabled = true);

/// <summary>One TBackUpObject.Run scheduling decision before its filesystem/archive body.</summary>
public readonly record struct BackupObjectScheduleDecision(
    bool ShouldBeginBackup,
    BackupObjectScheduleState State);

/// <summary>
/// Pure state-machine slice from DataBackUp1.pas TBackUpObject.Run. The caller runs the
/// filesystem/archive work when ShouldBeginBackup is true, then calls CompleteBackupBody only
/// if execution reaches the Pascal assignment m_wStatus := 2. Filesystem exceptions are caught
/// by the Pascal Run and leave status at 1, which can wedge subsequent runs.
/// </summary>
public static class DataBackupObjectSchedulePolicy
{
    public static BackupObjectScheduleDecision OnRun(
        BackupObjectScheduleState state,
        DateTime localNow,
        uint tickCount,
        ushort hour,
        ushort minute)
    {
        if (!state.Enabled)
            return new BackupObjectScheduleDecision(false, state);

        if (state.Mode == 0)
        {
            if (state.Status == 0)
            {
                bool shouldRun = localNow.Hour == hour && localNow.Minute == minute;
                return new BackupObjectScheduleDecision(shouldRun,
                    shouldRun ? state with { Status = 1 } : state);
            }

            if (state.Status == 2)
            {
                ushort status = state.TodayDate == DateOnly.FromDateTime(localNow) ? (ushort)2 : (ushort)0;
                return new BackupObjectScheduleDecision(false,
                    state with { Status = status, ErrorCount = 0 });
            }

            return new BackupObjectScheduleDecision(false, state);
        }

        // The Pascal case statement only handles mode values 0 and 1.
        if (state.Mode != 1)
            return new BackupObjectScheduleDecision(false, state);

        if (state.Status == 0)
        {
            uint elapsed = unchecked(tickCount - state.StartBackupTick);
            bool shouldRun = elapsed > GetIntervalMilliseconds(hour, minute);
            return new BackupObjectScheduleDecision(shouldRun,
                shouldRun
                    ? state with { Status = 1, StartBackupTick = tickCount }
                    : state with { Status = 2 });
        }

        if (state.Status == 2)
            return new BackupObjectScheduleDecision(false,
                state with { Status = 0, ErrorCount = 0 });

        return new BackupObjectScheduleDecision(false, state);
    }

    /// <summary>
    /// Marks the point reached after the source's backup body completes normally. A throw in
    /// that body bypasses this source assignment and leaves the status at 1.
    /// </summary>
    public static BackupObjectScheduleState CompleteBackupBody(BackupObjectScheduleState state) =>
        state with { Status = 2 };

    /// <summary>
    /// Computes the source's LongWord interval expression. The source uses minute * 1000,
    /// not minute * 60 * 1000, and arithmetic wraps at 32 bits.
    /// </summary>
    public static uint GetIntervalMilliseconds(ushort hour, ushort minute)
    {
        uint hours = unchecked((uint)hour * 60u * 60u * 1000u);
        uint minutes = unchecked((uint)minute * 1000u);
        return unchecked(hours + minutes);
    }
}
