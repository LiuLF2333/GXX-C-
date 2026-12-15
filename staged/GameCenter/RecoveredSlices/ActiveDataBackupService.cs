using System.Globalization;
using System.Threading;

namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>Clock values used by the active DataBackUp.pas task implementation.</summary>
public interface IActiveDataBackupClock
{
    DateTime LocalNow { get; }
    uint GetTickCount();
}

/// <summary>
/// Filesystem/archive boundary for the active backup task. ZipDirectory should translate
/// VCLZip's caught Zip exception into false; unrelated setup errors may still propagate.
/// </summary>
public interface IActiveDataBackupOperations
{
    bool DirectoryExists(string path);
    bool CreateDirectories(string path);
    bool CopyDirectory(string sourceDirectory, string destinationDirectory);
    bool ZipDirectory(string sourceDirectory, string zipFilePath);
}

public readonly record struct ActiveDataBackupTaskSnapshot(
    string SourceDirectory,
    string DestinationDirectory,
    bool Start,
    byte Mode,
    ushort Hour,
    ushort Minute,
    bool IsCompress,
    int BackupCount,
    int FailCount);

/// <summary>
/// Host-driven port of the active GameCenter/DataBackUp.pas TBackUpTask scheduling and
/// result accounting. It is deliberately not wired into a GameCenter application host.
/// A caller must set Mode before Start, as the Delphi constructor leaves FBackUp nil.
/// </summary>
public sealed class ActiveDataBackupTask
{
    private readonly IActiveDataBackupClock _clock;
    private readonly IActiveDataBackupOperations _operations;
    private string _sourceDirectory = string.Empty;
    private string _destinationDirectory = string.Empty;
    private byte _mode;
    private bool _modeConfigured;
    private bool _start;
    private ushort _hour = 12;
    private ushort _minute;
    private bool _isCompress = true;
    private DateOnly _todayDate;
    private bool _todayBackupTaskOk;
    private uint _backupTick;
    private int _backupCount;
    private int _failCount;

    public ActiveDataBackupTask(IActiveDataBackupClock clock, IActiveDataBackupOperations operations)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _operations = operations ?? throw new ArgumentNullException(nameof(operations));
        _todayDate = DateOnly.FromDateTime(clock.LocalNow);
        _backupTick = clock.GetTickCount();
    }

    public string SourceDirectory
    {
        get => _sourceDirectory;
        set => _sourceDirectory = IncludeTrailingPathDelimiter(value);
    }

    public string DestinationDirectory
    {
        get => _destinationDirectory;
        set => _destinationDirectory = IncludeTrailingPathDelimiter(value);
    }

    public bool Start { get => _start; set => _start = value; }
    public byte Mode { get => _mode; set { _mode = value; _modeConfigured = true; } }
    public ushort Hour { get => _hour; set => _hour = value; }
    public ushort Minute { get => _minute; set => _minute = value; }
    public bool IsCompress { get => _isCompress; set => _isCompress = value; }
    public int BackupCount => _backupCount;
    public int FailCount => _failCount;

    /// <summary>One callback from the Delphi manager's one-second timer.</summary>
    public void Run(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_start || !_modeConfigured) return;
        DateTime now = _clock.LocalNow;
        if (_mode == 0)
            RunDaily(now);
        else
            RunInterval(now);
    }

    public ActiveDataBackupTaskSnapshot Snapshot() => new(
        _sourceDirectory, _destinationDirectory, _start, _mode, _hour, _minute,
        _isCompress, _backupCount, _failCount);

    private void RunDaily(DateTime now)
    {
        if (!_todayBackupTaskOk && now.Hour == _hour && now.Minute == _minute)
        {
            // Delphi marks the task done before it creates the target or performs I/O;
            // failures therefore do not retry during this date.
            _todayBackupTaskOk = true;
            PerformBackup(now);
        }

        // The source performs date rollover after the time-window attempt. At midnight,
        // a same-callback daily run can be cleared immediately and repeat next second.
        DateOnly today = DateOnly.FromDateTime(now);
        if (_todayDate != today)
        {
            _todayDate = today;
            _todayBackupTaskOk = false;
        }
    }

    private void RunInterval(DateTime now)
    {
        uint sampledTick = _clock.GetTickCount();
        uint elapsed = unchecked(sampledTick - _backupTick);
        uint interval = BackupTaskSchedulePolicy.GetIntervalMilliseconds(_hour, _minute);
        if (elapsed <= interval) return;

        // Delphi samples GetTickCount again when committing the next interval origin.
        _backupTick = _clock.GetTickCount();
        PerformBackup(now);
    }

    private void PerformBackup(DateTime now)
    {
        var target = DataBackupValidation.MapTarget(
            _sourceDirectory, _destinationDirectory, now, _isCompress);
        if (!_operations.DirectoryExists(target.TimestampDirectory))
            _ = _operations.CreateDirectories(target.TimestampDirectory);

        bool succeeded = _isCompress
            ? _operations.ZipDirectory(_sourceDirectory, target.OutputPath)
            : _operations.CopyDirectory(_sourceDirectory, target.OutputPath);
        if (succeeded) _backupCount++;
        else _failCount++;
    }

    private static string IncludeTrailingPathDelimiter(string? directory)
    {
        ArgumentNullException.ThrowIfNull(directory);
        if (directory.Length == 0 || directory[^1] is '\\' or '/') return directory;
        // SysUtils.IncludeTrailingPathDelimiter on the Windows host uses backslash.
        return directory + "\\";
    }
}

/// <summary>
/// Synchronized host-driven port of TBackUpManager's list operations and Run loop. A host
/// timer should call Run on its one-second cadence and map Start to timer enablement.
/// </summary>
public sealed class ActiveDataBackupManager
{
    private readonly object _gate = new();
    private readonly List<ActiveDataBackupTask> _tasks = new();
    private bool _start;

    public bool Start { get { lock (_gate) return _start; } set { lock (_gate) _start = value; } }
    public int Count { get { lock (_gate) return _tasks.Count; } }

    public void Add(ActiveDataBackupTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        lock (_gate) _tasks.Add(task);
    }

    public ActiveDataBackupTask? Find(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        lock (_gate)
            return _tasks.FirstOrDefault(task => CompareText(task.SourceDirectory, source) == 0);
    }

    public bool Delete(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        lock (_gate)
        {
            for (int index = _tasks.Count - 1; index >= 0; index--)
            {
                if (CompareText(_tasks[index].SourceDirectory, source) != 0) continue;
                _tasks.RemoveAt(index);
                return true;
            }
            return false;
        }
    }

    /// <summary>Removes a specific task instance, including when duplicate source paths exist.</summary>
    public bool Remove(ActiveDataBackupTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        lock (_gate)
        {
            for (int index = _tasks.Count - 1; index >= 0; index--)
            {
                if (!ReferenceEquals(_tasks[index], task)) continue;
                _tasks.RemoveAt(index);
                return true;
            }
            return false;
        }
    }

    public void Clear()
    {
        lock (_gate) _tasks.Clear();
    }

    /// <summary>
    /// Runs the task list under the same critical-section boundary as Delphi. A production
    /// host maps Start to its timer's Enabled property and invokes Run from timer callbacks.
    /// </summary>
    public void Run(CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            foreach (ActiveDataBackupTask task in _tasks)
                task.Run(cancellationToken);
        }
    }

    private static int CompareText(string left, string right) =>
        StringComparer.OrdinalIgnoreCase.Compare(left, right);
}
