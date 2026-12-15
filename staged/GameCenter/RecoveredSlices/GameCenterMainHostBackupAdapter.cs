using GameCenter = GameOfGeeM2.CSharp.GameCenter;

namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>
/// Decorates a concrete <see cref="GameCenter.IGameCenterMainHost"/> with the active
/// DataBackUp composition.  Delphi's main form invokes backup lifecycle callbacks on its
/// host; this adapter gives those callbacks a concrete one-second timer/task owner while
/// forwarding all unrelated UI and configuration services unchanged.
/// </summary>
public sealed class GameCenterMainHostBackupAdapter : GameCenter.IGameCenterMainHost, IDisposable
{
    private readonly GameCenter.IGameCenterMainHost _inner;
    private readonly GameCenterBackupComposition _backup;
    private bool _disposed;

    public GameCenterMainHostBackupAdapter(
        GameCenter.IGameCenterMainHost inner,
        IActiveDataBackupClock clock,
        IActiveDataBackupOperations operations)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _backup = new GameCenterBackupComposition(_inner.BackupTasks, clock, operations);
    }

    public GameCenter.GameCenterConfig Config => _inner.Config;
    public GameCenter.IGShareIniReader MainConfigReader => _inner.MainConfigReader;
    public GameCenter.IGameCenterMainIni OpenIni(string path) => _inner.OpenIni(path);
    public void DeleteFile(string path) => _inner.DeleteFile(path);
    public string ExecutableDirectory => _inner.ExecutableDirectory;
    public string VersionText => _inner.VersionText;
    public IList<GameCenter.GameCenterBackupTask> BackupTasks => _inner.BackupTasks;
    public uint GetTickCount() => _inner.GetTickCount();
    public void AddLog(string message) => _inner.AddLog(message);
    public void RefreshConsole() => _inner.RefreshConsole();
    public void LoadClearConfiguration() => _inner.LoadClearConfiguration();
    public void ToggleGameServer() => _inner.ToggleGameServer();
    public bool Confirm(string message, string caption) => _inner.Confirm(message, caption);
    public string DatabaseBackupDirectory => _inner.DatabaseBackupDirectory;
    public string DatabaseSourceDirectory => _inner.DatabaseSourceDirectory;
    public string LoginIdSourceDirectory => _inner.LoginIdSourceDirectory;
    public GameCenter.DatabasePreparationResult PrepareDatabase() => _inner.PrepareDatabase();
    public void ShowError(string message, string caption) => _inner.ShowError(message, caption);
    public void CloseForm() => _inner.CloseForm();

    public void RefreshBackupTasks() => _inner.RefreshBackupTasks();

    public void StartBackupTasks()
    {
        VerifyUsable();
        _backup.Start();
        _inner.RefreshBackupTasks();
    }

    public void ClearBackupTasks()
    {
        VerifyUsable();
        _backup.Clear();
        _inner.RefreshBackupTasks();
    }

    public void DisposeBackupManager()
    {
        Dispose();
        _inner.DisposeBackupManager();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _backup.Dispose();
    }

    private void VerifyUsable() => ObjectDisposedException.ThrowIf(_disposed, this);
}
