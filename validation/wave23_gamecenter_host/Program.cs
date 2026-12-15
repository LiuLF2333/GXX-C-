using GameCenter = GameOfGeeM2.CSharp.GameCenter;
using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

sealed class Clock : IActiveDataBackupClock
{
    public DateTime LocalNow => new(2026, 1, 1, 0, 0, 0);
    public uint GetTickCount() => 1;
}

sealed class Operations : IActiveDataBackupOperations
{
    public bool DirectoryExists(string path) => true;
    public bool CreateDirectories(string path) => true;
    public bool CopyDirectory(string sourceDirectory, string destinationDirectory) => true;
    public bool ZipDirectory(string sourceDirectory, string zipFilePath) => true;
}

sealed class Ini : GameCenter.IGameCenterMainIni
{
    public int ReadInteger(string section, string key, int defaultValue) => defaultValue;
    public bool ReadBool(string section, string key, bool defaultValue) => defaultValue;
    public string ReadString(string section, string key, string defaultValue) => defaultValue;
    public IReadOnlyList<string> ReadSections() => Array.Empty<string>();
    public void WriteInteger(string section, string key, int value) { }
    public void WriteBool(string section, string key, bool value) { }
    public void WriteString(string section, string key, string value) { }
}

sealed class Host : GameCenter.IGameCenterMainHost
{
    public GameCenter.GameCenterConfig Config { get; } = new();
    public GameCenter.IGShareIniReader MainConfigReader => throw new NotSupportedException();
    public IList<GameCenter.GameCenterBackupTask> BackupTasks { get; } = new List<GameCenter.GameCenterBackupTask>();
    public int Refreshes;
    public GameCenter.IGameCenterMainIni OpenIni(string path) => new Ini();
    public void DeleteFile(string path) { }
    public string ExecutableDirectory => AppContext.BaseDirectory;
    public string VersionText => "test";
    public uint GetTickCount() => 1;
    public void AddLog(string message) { }
    public void RefreshConsole() { }
    public void LoadClearConfiguration() { }
    public void ToggleGameServer() { }
    public bool Confirm(string message, string caption) => true;
    public void ClearBackupTasks() => BackupTasks.Clear();
    public void CloseForm() { }
    public void DisposeBackupManager() { }
    public string DatabaseBackupDirectory => "backup";
    public string DatabaseSourceDirectory => "db";
    public string LoginIdSourceDirectory => "id";
    public GameCenter.DatabasePreparationResult PrepareDatabase() => GameCenter.DatabasePreparationResult.Ready;
    public void ShowError(string message, string caption) { }
    public void StartBackupTasks() { }
    public void RefreshBackupTasks() => Refreshes++;
}

static class Program
{
    static void Main()
    {
        var host = new Host();
        host.BackupTasks.Add(new GameCenter.GameCenterBackupTask { SourceDirectory = "src", DestDirectory = "dst", Mode = 1 });
        using var adapter = new GameCenterMainHostBackupAdapter(host, new Clock(), new Operations());
        if (!ReferenceEquals(adapter.BackupTasks, host.BackupTasks)) throw new Exception("rows not forwarded");
        adapter.StartBackupTasks();
        if (host.Refreshes != 1) throw new Exception("start refresh missing");
        if (!adapter.BackupTasks[0].Start) throw new Exception("row was not activated");
        adapter.ClearBackupTasks();
        if (host.BackupTasks.Count != 0 || host.Refreshes != 2) throw new Exception("clear lifecycle mismatch");
        adapter.DisposeBackupManager();
        try { adapter.StartBackupTasks(); throw new Exception("disposed adapter accepted start"); }
        catch (ObjectDisposedException) { }
        Console.WriteLine("GameCenter host backup composition checks passed");
    }
}
