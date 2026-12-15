using System.Text;

string root = FindRepositoryRoot();
string stagedPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "staged", "GameCenter", "GMain.cs");
string delphiPath = Path.Combine(root, "GameOfGeeM2", "GameCenter", "GMain.pas");
string projectPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "GameCenter.Port.csproj");

string staged = File.ReadAllText(stagedPath, Encoding.UTF8);
string delphi = File.ReadAllText(delphiPath, Encoding.Default);
string project = File.ReadAllText(projectPath, Encoding.UTF8);

CheckProjectDoesNotCompileGeneratedArtifacts(project);
CheckFormSurface(staged);
CheckInitializationOrder(staged);
CheckBackListPersistence(staged, delphi);
CheckStartupTimer(staged, delphi);
CheckCloseAndDispose(staged, delphi);

Console.WriteLine("GameCenter config lifecycle checks passed.");

static void CheckProjectDoesNotCompileGeneratedArtifacts(string project)
{
    Require(project.Contains("<EnableDefaultCompileItems>false</EnableDefaultCompileItems>", StringComparison.Ordinal),
        "GameCenter.Port disables implicit compile items");
    Require(project.Contains("<Compile Include=", StringComparison.Ordinal),
        "GameCenter.Port enumerates staged sources explicitly");
    Require(!project.Contains("**\\*.cs", StringComparison.Ordinal) &&
            !project.Contains("**/*.cs", StringComparison.Ordinal),
        "GameCenter.Port has no recursive generated-source include");
}

static void CheckFormSurface(string staged)
{
    foreach (string member in new[]
    {
        "public sealed class GameCenterMainForm : Form",
        "public bool Initialize()",
        "public bool StartService()",
        "public void LoadBackList()",
        "public void SaveBackList()",
        "public bool OnStartupTimer()",
        "public bool CanClose()",
        "public void OnCloseTimer()",
        "protected override void Dispose(bool disposing)"
    })
        Require(staged.Contains(member, StringComparison.Ordinal), "form exposes " + member);
}

static void CheckInitializationOrder(string staged)
{
    string initialize = Slice(staged, "public bool Initialize()", "    public bool StartService()");
    Require(initialize.Contains("OpenIni(backConfigPath)", StringComparison.Ordinal), "startup opens BackConfig.txt");
    Require(initialize.Contains("ReadBool(\"Setup\", \"AutoStart\", false)", StringComparison.Ordinal),
        "startup reads Setup/AutoStart with a false default");
    Require(Ordered(initialize, "_host.Config.LoadConfig", "_host.LoadClearConfiguration", "LoadBackList()", "_host.RefreshBackupTasks()", "StartService()",
        "_host.RefreshConsole()"),
        "startup order loads config, clear settings, backup list/view, service, then refreshes console");
    Require(initialize.Contains("Array.Fill(ClearServerOptionsChecked, true)", StringComparison.Ordinal),
        "startup enables all ClearServer options after service start");
}

static void CheckBackListPersistence(string staged, string delphi)
{
    string load = Slice(staged, "public void LoadBackList()", "    /// <summary>Rewrites the task list");
    string save = Slice(staged, "public void SaveBackList()", "    /// <summary>Handles the 100 ms");
    foreach (string key in new[] { "Source", "Save", "Hour", "Min", "BackMode", "GetBack", "IsCompress" })
    {
        Require(load.Contains(key, StringComparison.Ordinal), "load reads BackList key " + key);
        Require(save.Contains(key, StringComparison.Ordinal), "save writes BackList key " + key);
        Require(delphi.Contains(key, StringComparison.Ordinal), "Delphi source contains BackList key " + key);
    }

    Require(load.Contains("source.Length == 0 || destination.Length == 0", StringComparison.Ordinal),
        "incomplete BackList entries are skipped");
    Require(load.Contains("ReadInteger(section, \"Hour\", 0)", StringComparison.Ordinal) &&
            load.Contains("ReadInteger(section, \"Min\", 0)", StringComparison.Ordinal) &&
            load.Contains("ReadInteger(section, \"BackMode\", 0)", StringComparison.Ordinal),
        "BackList numeric fields preserve Delphi zero defaults");
    Require(load.Contains("ReadBool(section, \"GetBack\", true)", StringComparison.Ordinal) &&
            load.Contains("ReadBool(section, \"IsCompress\", true)", StringComparison.Ordinal),
        "BackList boolean fields preserve Delphi true defaults");
    Require(save.Contains("_host.DeleteFile(file)", StringComparison.Ordinal) &&
            save.Contains("i.ToString(System.Globalization.CultureInfo.InvariantCulture)", StringComparison.Ordinal),
        "save deletes the old file and uses invariant numeric sections");
    Require(delphi.Contains("DeleteFile(ExtractFilePath(ParamStr(0)) + 'BackList.txt')", StringComparison.Ordinal),
        "Delphi source deletes BackList.txt before writing");
}

static void CheckStartupTimer(string staged, string delphi)
{
    string timer = Slice(staged, "public bool OnStartupTimer()", "    /// <summary>Implements FormCloseQuery");
    Require(Ordered(timer, "StartTimerEnabled = false", "_host.PrepareDatabase()"),
        "startup timer disables itself before database preparation");
    Require(timer.Contains("DatabasePreparationResult.FailedWithError", StringComparison.Ordinal) &&
            timer.Contains("_host.ShowError(\"数据库异常无法启动！！！\", \"提示信息\")", StringComparison.Ordinal) &&
            timer.Contains("_host.CloseForm()", StringComparison.Ordinal),
        "database error path reports and closes the form");
    Require(Ordered(timer, "_host.BackupTasks.Add(CreateDefaultTask(_host.DatabaseSourceDirectory))",
        "_host.BackupTasks.Add(CreateDefaultTask(_host.LoginIdSourceDirectory))", "SaveBackList()"),
        "empty task list receives the two Delphi default tasks before saving");
    Require(timer.Contains("_host.RefreshBackupTasks()", StringComparison.Ordinal),
        "default backup rows refresh the host view before persistence");
    Require(timer.Contains("if (AutoStartChecked) _host.StartBackupTasks();", StringComparison.Ordinal),
        "AutoStart starts backup tasks after database readiness");
    Require(delphi.Contains("TimerStart.Enabled := False", StringComparison.Ordinal) &&
            delphi.Contains("if chkAutoStart.Checked then", StringComparison.Ordinal),
        "Delphi source contains the same startup timer and AutoStart boundaries");
}

static void CheckCloseAndDispose(string staged, string delphi)
{
    string close = Slice(staged, "public bool CanClose()", "    /// <summary>Matches TimerCloseTimer");
    string closeTimer = Slice(staged, "public void OnCloseTimer()", "    protected override void Dispose");
    string dispose = Slice(staged, "protected override void Dispose(bool disposing)", "    private void Log");
    Require(close.Contains("StartStatus == 2", StringComparison.Ordinal) &&
            close.Contains("_host.ToggleGameServer()", StringComparison.Ordinal),
        "close query asks to stop a running game server");
    Require(close.Contains("_host.Config.HeroDatabaseOk", StringComparison.Ordinal) &&
            close.Contains("_host.Confirm(\"是否确认关闭控制台 ?\", \"确认信息\")", StringComparison.Ordinal),
        "close query confirms when the hero database is ready");
    Require(close.Contains("_host.BackupTasks.Count > 0", StringComparison.Ordinal) &&
            close.Contains("CloseTimerEnabled = true", StringComparison.Ordinal),
        "close query starts deferred backup cleanup when tasks remain");
    Require(Ordered(closeTimer, "_host.ClearBackupTasks()", "_host.CloseForm()"),
        "close timer clears tasks before closing on a later tick");
    Require(dispose.Contains("_host.DisposeBackupManager()", StringComparison.Ordinal) &&
            dispose.Contains("_disposed = true", StringComparison.Ordinal),
        "form disposal is idempotent and releases the backup manager");
    Require(delphi.Contains("procedure TfrmMain.FormCloseQuery", StringComparison.Ordinal) &&
            delphi.Contains("procedure TfrmMain.TimerCloseTimer", StringComparison.Ordinal),
        "Delphi source contains close-query and deferred-close handlers");
}

static string Slice(string source, string startMarker, string endMarker)
{
    int start = source.IndexOf(startMarker, StringComparison.Ordinal);
    int end = source.IndexOf(endMarker, start < 0 ? 0 : start, StringComparison.Ordinal);
    Require(start >= 0 && end > start, $"source contains section {startMarker}");
    return source[start..end];
}

static bool Ordered(string source, params string[] markers)
{
    int previous = -1;
    foreach (string marker in markers)
    {
        int index = source.IndexOf(marker, previous + 1, StringComparison.Ordinal);
        if (index < 0) return false;
        previous = index;
    }
    return true;
}

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static string FindRepositoryRoot()
{
    foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
    {
        DirectoryInfo? current = new DirectoryInfo(start);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "GameOfGeeM2", "CSharpPort", "staged", "GameCenter", "GMain.cs")))
                return current.FullName;
            current = current.Parent;
        }
    }
    throw new DirectoryNotFoundException("Could not locate the workspace root containing GameCenter/GMain.cs.");
}
