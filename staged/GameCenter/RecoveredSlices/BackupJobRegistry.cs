namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>Adapter for the explicit TRTLCriticalSection enter/leave contract.</summary>
public interface IDelphiCriticalSectionAdapter
{
    void Enter();
    void Leave();
}

/// <summary>
/// Operations on Delphi TBackUpObject instances. Keeping object access and disposal here
/// preserves the original manager's ownership boundary and permits the host's CompareText
/// semantics to be supplied without normalizing paths in this registry.
/// </summary>
public interface IBackupJobObjectAdapter
{
    string SourceDirectory(object backupJob);
    uint GetTickCount();
    void SetBackupTick(object backupJob, uint tick);
    bool CompareText(string left, string right);
    void Dispose(object? backupJob);
}

/// <summary>
/// Port of DataBackUp1.pas TBackUpManager's AddObjectToList, Clear,
/// ClearStartTick, FindObject, and DeleteObject methods.
///
/// Source behavior: Add always appends (including duplicate source paths); Find scans
/// forward and returns the first matching object; Delete scans backward and disposes/removes
/// the last matching object. All list reads, mutations, tick updates, and Dispose calls occur
/// while the critical section is held, with Leave guaranteed by finally.
/// </summary>
public sealed class BackupJobRegistry
{
    private readonly List<object?> _jobs = new();
    private readonly IDelphiCriticalSectionAdapter _criticalSection;
    private readonly IBackupJobObjectAdapter _objects;

    public BackupJobRegistry(
        IDelphiCriticalSectionAdapter criticalSection,
        IBackupJobObjectAdapter objects)
    {
        _criticalSection = criticalSection ?? throw new ArgumentNullException(nameof(criticalSection));
        _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    }

    /// <summary>Convenience view of the source list count, sampled under the same lock.</summary>
    public int Count
    {
        get
        {
            _criticalSection.Enter();
            try { return _jobs.Count; }
            finally { _criticalSection.Leave(); }
        }
    }

    public void AddObjectToList(object? backupJob)
    {
        _criticalSection.Enter();
        try
        {
            _jobs.Add(backupJob);
        }
        finally
        {
            _criticalSection.Leave();
        }
    }

    public void Clear()
    {
        _criticalSection.Enter();
        try
        {
            for (var index = 0; index < _jobs.Count; index++)
            {
                // Delphi object.Free is nil-safe, so forward nullable list entries to the
                // explicit ownership adapter; concrete TBackUpObject disposal is host-owned.
                _objects.Dispose(_jobs[index]);
            }
            _jobs.Clear();
        }
        finally
        {
            _criticalSection.Leave();
        }
    }

    public void ClearStartTick()
    {
        _criticalSection.Enter();
        try
        {
            for (var index = 0; index < _jobs.Count; index++)
            {
                var backupJob = _jobs[index];
                if (backupJob is null) throw new InvalidOperationException("The source Delphi code would dereference a nil backup-list entry.");
                _objects.SetBackupTick(backupJob, _objects.GetTickCount());
            }
        }
        finally
        {
            _criticalSection.Leave();
        }
    }

    public object? FindObject(string sourceDirectory)
    {
        ArgumentNullException.ThrowIfNull(sourceDirectory);
        object? result = null;
        _criticalSection.Enter();
        try
        {
            for (var index = 0; index < _jobs.Count; index++)
            {
                var job = _jobs[index];
                if (job is null) throw new InvalidOperationException("The source Delphi code would dereference a nil backup-list entry.");
                if (_objects.CompareText(_objects.SourceDirectory(job), sourceDirectory))
                {
                    result = job;
                    break;
                }
            }
        }
        finally
        {
            _criticalSection.Leave();
        }
        return result;
    }

    public bool DeleteObject(string sourceDirectory)
    {
        ArgumentNullException.ThrowIfNull(sourceDirectory);
        var result = false;
        _criticalSection.Enter();
        try
        {
            for (var index = _jobs.Count - 1; index >= 0; index--)
            {
                var job = _jobs[index];
                if (job is null) throw new InvalidOperationException("The source Delphi code would dereference a nil backup-list entry.");
                if (_objects.CompareText(_objects.SourceDirectory(job), sourceDirectory))
                {
                    _objects.Dispose(job);
                    _jobs.RemoveAt(index);
                    result = true;
                    break;
                }
            }
        }
        finally
        {
            _criticalSection.Leave();
        }
        return result;
    }
}

/// <summary>Default adapter for a Windows critical section or a process-local monitor.</summary>
public sealed class MonitorCriticalSectionAdapter : IDelphiCriticalSectionAdapter
{
    private readonly object _gate = new();

    public void Enter() => Monitor.Enter(_gate);
    public void Leave() => Monitor.Exit(_gate);
}
