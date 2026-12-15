using System.Threading;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>
/// A concrete WinForms timer and task-list bridge for the active DataBackUp service.
/// It is suitable for a GameCenter form host to compose with its INI/UI adapters; it does
/// not choose filesystem or archive providers. Like the original VCL TTimer, task execution
/// is synchronous on the UI thread and can block that thread during backup I/O.
/// </summary>
public sealed class ActiveDataBackupWinFormsHost : IDisposable
{
    private readonly int _ownerThreadId;
    private readonly ActiveDataBackupManager _manager = new();
    private readonly IActiveDataBackupClock _clock;
    private readonly IActiveDataBackupOperations _operations;
    private readonly List<GameCenter.GameCenterBackupTask> _rows;
    private readonly Dictionary<GameCenter.GameCenterBackupTask, ActiveDataBackupTask> _taskByRow =
        new(ReferenceEqualityComparer.Instance);
    private readonly System.Windows.Forms.Timer _timer;
    private bool _disposed;

    public ActiveDataBackupWinFormsHost(
        IEnumerable<GameCenter.GameCenterBackupTask> tasks,
        IActiveDataBackupClock clock,
        IActiveDataBackupOperations operations)
    {
        ArgumentNullException.ThrowIfNull(tasks);
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _operations = operations ?? throw new ArgumentNullException(nameof(operations));
        _ownerThreadId = Environment.CurrentManagedThreadId;
        _rows = tasks.ToList();
        _timer = new System.Windows.Forms.Timer { Interval = 1000, Enabled = false };
        _timer.Tick += OnTimerTick;

        foreach (GameCenter.GameCenterBackupTask row in _rows)
            AddTaskCore(row);
    }

    /// <summary>
    /// Creates a host adapter with the parameterized system filesystem/ZIP providers. The
    /// caller still supplies task rows with source and destination paths from its configuration.
    /// </summary>
    public ActiveDataBackupWinFormsHost(
        IEnumerable<GameCenter.GameCenterBackupTask> tasks,
        IActiveDataBackupClock clock)
        : this(tasks, clock, new SystemActiveDataBackupOperations())
    {
    }

    public IReadOnlyList<GameCenter.GameCenterBackupTask> Tasks
    {
        get { VerifyUsable(); return _rows.AsReadOnly(); }
    }

    public bool Start
    {
        get { VerifyUsable(); return _manager.Start; }
        set
        {
            VerifyUsable();
            _manager.Start = value;
            _timer.Enabled = value;
        }
    }

    public int Interval => _timer.Interval;

    /// <summary>Adds a row and its active scheduled task in one operation.</summary>
    public void Add(GameCenter.GameCenterBackupTask row)
    {
        VerifyUsable();
        ArgumentNullException.ThrowIfNull(row);
        if (_taskByRow.ContainsKey(row)) throw new ArgumentException("The backup row is already registered.", nameof(row));
        AddTaskCore(row);
        _rows.Add(row);
    }

    /// <summary>Applies edited persisted fields without resetting counters or schedule clocks.</summary>
    public void Update(GameCenter.GameCenterBackupTask row)
    {
        VerifyUsable();
        ArgumentNullException.ThrowIfNull(row);
        if (!_taskByRow.TryGetValue(row, out ActiveDataBackupTask? task))
            throw new ArgumentException("The backup row is not registered.", nameof(row));
        ApplyRow(row, task);
    }

    public bool Remove(GameCenter.GameCenterBackupTask row)
    {
        VerifyUsable();
        ArgumentNullException.ThrowIfNull(row);
        if (!_taskByRow.Remove(row, out ActiveDataBackupTask? task)) return false;
        _ = _manager.Remove(task);
        int index = _rows.FindIndex(candidate => ReferenceEquals(candidate, row));
        if (index >= 0) _rows.RemoveAt(index);
        return true;
    }

    public void Clear()
    {
        VerifyUsable();
        _manager.Clear();
        _taskByRow.Clear();
        _rows.Clear();
    }

    /// <summary>
    /// Explicit timer callback entry, exposed for deterministic host tests. Production callers
    /// should normally let the form-owned timer invoke it through Tick.
    /// </summary>
    public void RunTick()
    {
        VerifyUsable();
        if (!_manager.Start) return;
        _manager.Run();
        foreach ((GameCenter.GameCenterBackupTask row, ActiveDataBackupTask task) in _taskByRow)
        {
            row.BackupCount = task.BackupCount;
            row.FailCount = task.FailCount;
        }
    }

    private void OnTimerTick(object? sender, EventArgs e) => RunTick();

    private void AddTaskCore(GameCenter.GameCenterBackupTask row)
    {
        var task = new ActiveDataBackupTask(_clock, _operations);
        ApplyRow(row, task);
        _manager.Add(task);
        _taskByRow.Add(row, task);
    }

    private static void ApplyRow(GameCenter.GameCenterBackupTask row, ActiveDataBackupTask task)
    {
        // Set Start last: the Delphi constructor leaves its mode callback unassigned until
        // SetMode, so a loaded/added task must configure Mode before it can run.
        task.Start = false;
        task.SourceDirectory = row.SourceDirectory;
        task.DestinationDirectory = row.DestDirectory;
        task.Hour = unchecked((ushort)row.Hour);
        task.Minute = unchecked((ushort)row.Minute);
        task.IsCompress = row.IsCompress;
        task.Mode = unchecked((byte)row.Mode);
        task.Start = row.Start;
    }

    private void VerifyUsable()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (Environment.CurrentManagedThreadId != _ownerThreadId)
            throw new InvalidOperationException("The Delphi-compatible backup timer and list must be used on their owning UI thread.");
    }

    public void Dispose()
    {
        if (_disposed) return;
        VerifyUsable();
        _disposed = true;
        _timer.Enabled = false;
        _timer.Tick -= OnTimerTick;
        _timer.Dispose();
        _manager.Start = false;
        _manager.Clear();
        _taskByRow.Clear();
        _rows.Clear();
    }
}
