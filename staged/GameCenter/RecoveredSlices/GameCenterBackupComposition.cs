namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

using GameCenter = GameOfGeeM2.CSharp.GameCenter;

/// <summary>
/// Composition boundary used by a concrete GameCenter main-form host.  The Delphi form owns
/// the persisted <c>BackList.txt</c> rows while <see cref="ActiveDataBackupWinFormsHost"/>
/// owns the one-second timer and active task objects.  This adapter keeps those two lists in
/// sync and exposes the three lifecycle operations required by
/// <see cref="GameCenter.IGameCenterMainHost"/>.
/// </summary>
public sealed class GameCenterBackupComposition : IDisposable
{
    private readonly IList<GameCenter.GameCenterBackupTask> _rows;
    private readonly IActiveDataBackupClock _clock;
    private readonly IActiveDataBackupOperations _operations;
    private ActiveDataBackupWinFormsHost? _active;
    private bool _disposed;

    public GameCenterBackupComposition(
        IList<GameCenter.GameCenterBackupTask> rows,
        IActiveDataBackupClock clock,
        IActiveDataBackupOperations operations)
    {
        _rows = rows ?? throw new ArgumentNullException(nameof(rows));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _operations = operations ?? throw new ArgumentNullException(nameof(operations));
    }

    /// <summary>True after the composition has enabled the Delphi-compatible timer.</summary>
    public bool Started => _active?.Start ?? false;

    /// <summary>Returns the active adapter, creating it lazily on the owning UI thread.</summary>
    public ActiveDataBackupWinFormsHost EnsureCreated()
    {
        VerifyUsable();
        return _active ??= new ActiveDataBackupWinFormsHost(_rows, _clock, _operations);
    }

    /// <summary>
    /// Synchronizes rows loaded or edited by <c>GMain</c> with active tasks.  Existing task
    /// objects retain their schedule counters; newly added rows are attached and removed rows
    /// are detached.  The operation intentionally uses row identity, matching the Delphi
    /// object-list semantics used by add/edit/delete handlers.
    /// </summary>
    public void Synchronize()
    {
        VerifyUsable();
        ActiveDataBackupWinFormsHost active = EnsureCreated();
        var desired = new HashSet<GameCenter.GameCenterBackupTask>(
            _rows, ReferenceEqualityComparer.Instance);

        foreach (GameCenter.GameCenterBackupTask row in active.Tasks.ToArray())
        {
            if (!desired.Contains(row))
                _ = active.Remove(row);
        }

        foreach (GameCenter.GameCenterBackupTask row in _rows)
        {
            if (active.Tasks.Any(candidate => ReferenceEquals(candidate, row)))
                active.Update(row);
            else
                active.Add(row);
        }
    }

    /// <summary>Enables the form-owned one-second timer after synchronizing persisted rows.</summary>
    public void Start()
    {
        Synchronize();
        EnsureCreated().Start = true;
    }

    /// <summary>Stops timer callbacks while retaining active task objects and counters.</summary>
    public void Stop()
    {
        VerifyUsable();
        if (_active is not null) _active.Start = false;
    }

    /// <summary>Stops and removes all active tasks, then clears the persisted row list.</summary>
    public void Clear()
    {
        VerifyUsable();
        if (_active is not null)
        {
            _active.Start = false;
            _active.Clear();
        }
        _rows.Clear();
    }

    public void Dispose()
    {
        if (_disposed) return;
        VerifyUsable();
        _disposed = true;
        _active?.Dispose();
        _active = null;
    }

    private void VerifyUsable() => ObjectDisposedException.ThrowIf(_disposed, this);
}
