using System.Runtime.InteropServices;
using System.Reflection;
using System.Text;
using GameOfGeeM2.CSharp.DBServer;
using GameOfGeeM2.CSharp.GameCenter;
using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void CheckRunGateList()
{
    uint[] ticks = [uint.MaxValue, 5, 6];
    int tickIndex = 0;
    using var gates = new TRunGateList(() => ticks[tickIndex++], Encoding.Latin1);
    Check(gates.Items(-1) is null && gates.SortItems(0) is null, "empty list access is nil-safe");

    RunGateInfo low = gates.Add(true, "low", 7000, 7100, 2);
    RunGateInfo highA = gates.Add(false, "high-a", 7001, 7101, 9);
    RunGateInfo highB = gates.Add(true, "high-b", 7002, 7102, 9);
    Check(low.LastResponseTick == uint.MaxValue && highA.LastResponseTick == 5 && !highA.IsConnect,
        "Add initializes response tick and zero-valued connection flag");
    gates.DoSort();
    Check(gates.SnapshotSortedItems().Select(x => x.IP).SequenceEqual(["high-b", "high-a", "low"]),
        "descending quicksort preserves Delphi exchange order for ties");
    Check(ReferenceEquals(gates.Items(0), low) && ReferenceEquals(gates.SortItems(0), highB),
        "sorted view shares rows without reordering the source list");

    gates.Clear();
    Check(gates.Count == 0 && gates.SortItems(0) is null && tickIndex == 3,
        "Clear empties both lists without sampling the clock");
    Check(RunGateInfoShortString.TruncateIp("1234567890123éZ", Encoding.UTF8) == "1234567890123é",
        "ShortString[15] truncates by encoded byte length at a scalar boundary");
}

static void CheckRoleEditorModel()
{
    var human = new HumanRoleData();
    Check(human.Magics.Length == 48 && human.Equipment.Length == 30 &&
          human.JewelryBoxItems.Length == 6 && human.GodBlessItems.Length == 12 &&
          human.FengHaoItems.Length == 60 && human.StorageItems.Length == 196 &&
          human.UValues.Length == 500 && human.TValues.Length == 500,
        "role-editor projection retains the source record array capacities");
    object nativeRecord = new();
    human.NativeRecord = nativeRecord;
    Check(ReferenceEquals(human.NativeRecord, nativeRecord),
        "role editor keeps an opaque full-fidelity persistence record");
    Check(typeof(RoleDataEditForm).GetMethod("ShowRoleDataEdit") is not null,
        "role editor exposes its modal entry point");

    var persistence = new RecordingRoleDataPersistence();
    var dialogs = new RecordingRoleDataEditDialogs();
    var services = new RoleDataEditServices { Persistence = persistence, BinaryCodec = new UnusedRoleDataCodec(), Dialogs = dialogs };
    human.Account = "account";
    human.CharacterName = "character";
    human.Level = 7;
    human.UValues[0] = 11;
    human.TValues[0] = "before";
    var constructor = typeof(RoleDataEditForm).GetConstructor(
        BindingFlags.Instance | BindingFlags.NonPublic,
        binder: null,
        types: [typeof(int), typeof(RoleCharacterData), typeof(RoleDataEditServices)],
        modifiers: null) ?? throw new InvalidOperationException("role form constructor missing");
    using var form = (RoleDataEditForm)constructor.Invoke([42, human, services]);

    var text = (Dictionary<string, TextBox>)(typeof(RoleDataEditForm)
        .GetField("_text", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!);
    text["CurrentMap"].Text = "  map-name  ";
    text["Gold"].Text = "123456";
    text["HomeY"].Text = "51";
    var numbers = (Dictionary<string, NumericUpDown>)(typeof(RoleDataEditForm)
        .GetField("_numbers", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!);
    numbers["Level"].Value = 9;
    Check(numbers["Level"].Maximum == ushort.MaxValue,
        "role editor level control enforces the Delphi Word maximum");
    var uGrid = (DataGridView)typeof(RoleDataEditForm)
        .GetField("_uGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!;
    var tGrid = (DataGridView)typeof(RoleDataEditForm)
        .GetField("_tGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!;
    uGrid.Rows[0].Cells[1].Value = "77";
    tGrid.Rows[0].Cells[1].Value = "after";
    typeof(RoleDataEditForm).GetMethod("SaveClicked", BindingFlags.Instance | BindingFlags.NonPublic)!
        .Invoke(form, [null, EventArgs.Empty]);

    Check(persistence.SavedId == 42 && ReferenceEquals(persistence.SavedHuman, human),
        "role editor saves the edited human record by its requested id");
    Check(human.CurrentMap == "map-name" && human.Level == 9 && human.Gold == 123456 && human.HomeY == 51,
        "role editor trims and maps text edits to the corresponding human fields");
    Check(human.UValues[0] == 77 && human.TValues[0] == "after",
        "role editor copies variable-grid edits into the record before save");
    Check(dialogs.Messages.Single().Message == "角色数据保存成功！！！",
        "role editor reports the persistence result through its dialog boundary");
}

static void CheckSingleInstancePolicy()
{
    Check(Marshal.SizeOf<InstanceInfo>() == (IntPtr.Size == 8 ? 12 : 8),
        "packed shared instance record matches Delphi layout");

    var platform = new FakeMappingPlatform();
    using (var first = new CheckPrevious(platform))
    {
        Check(!first.RestoreIfRunning((nint)100, applicationPath: @"C:\apps\Game.exe"),
            "first process is admitted");
        Check(platform.Read(@"C:appsGame.exe").RunCounter == 1,
            "first process records its handle and counter");

        using (var second = new CheckPrevious(platform))
        {
            Check(!second.RestoreIfRunning((nint)200, maxInstances: 2, applicationPath: @"C:\apps\Game.exe"),
                "second process is admitted below the limit");
            Check(platform.Read(@"C:appsGame.exe") is { PreviousHandle: (nint)200, RunCounter: 2 },
                "admitted process replaces the previous handle and increments the count");
        }

        Check(platform.Read(@"C:appsGame.exe").RunCounter == 1,
            "admitted process shutdown decrements exactly one slot");
        using var blocked = new CheckPrevious(platform);
        Check(blocked.RestoreIfRunning((nint)300, applicationPath: @"C:\apps\Game.exe"),
            "instance at the limit activates the prior window");
        Check(platform.RestoreCount == 1 && platform.ForegroundCount == 1,
            "existing-window branch restores minimized window and foregrounds it");
    }
    Check(platform.Read(@"C:appsGame.exe").RunCounter == 0,
        "original admitted instance shutdown releases its slot");
}

static void CheckBackupSlices()
{
    DateTime at = new(2026, 7, 9, 3, 4, 0);
    Check(DataBackupValidation.FormatTimestampDirectory(at) == "2026-7-9. 3- 4",
        "active DataBackUp timestamp uses Delphi width-two space padding");
    Check(DataBackupValidation.GetLastDirectoryName("C:/Realm/Data/", at) == "Data",
        "backup target leaf accepts both slash delimiters");
    Check(DataBackupValidation.MapTarget("C:\\Realm\\Data", "D:\\Archives", at, true).OutputPath ==
          "D:\\Archives\\2026-7-9. 3- 4\\Data.ZIP",
        "compressed active-backup target assembly");

    BackupTaskScheduleState state = new(1, DateOnly.FromDateTime(at), false, 1000);
    var before = BackupTaskSchedulePolicy.OnRun(state, at, 1000u + 3_600_000u, 1, 0);
    var after = BackupTaskSchedulePolicy.OnRun(state, at, 1001u + 3_600_000u, 1, 0);
    Check(!before.ShouldRun && after.ShouldRun,
        "active DataBackUp mode-one schedule uses strict greater-than and an hour interval");

    var directory = DataBackupCopyDirectoryPolicy.ProjectEntry("C:\\src", "D:\\dst", "child", 0x10);
    Check(directory.IsDirectory && directory.ChildSourceDirectory == "C:\\src\\child" &&
          directory.ChildDestinationDirectory == "D:\\dst\\child",
        "active DataBackUp recursive directory projection");
    var file = DataBackupCopyDirectoryPolicy.ProjectEntry("C:\\src", "D:\\dst", "file", 0x80);
    Check(!file.IsDirectory && file.CopySourceFileName == "file" &&
          file.CopyDestinationFilePath == "D:\\dst\\file",
        "active DataBackUp file-copy projection");

    Check(DataBackupRestorePolicy.MapFilePath("C:\\Data\\a", "C:\\Data\\", "D:\\B\\") ==
          "D:\\B\\a" && DataBackupRestorePolicy.SourceCopyFlags ==
          (BackupShellCopyFlags.NoConfirmation | BackupShellCopyFlags.NoErrorUi),
        "legacy DataBackUp1 path mapping and shell-copy flags");

    var traversal = new FakeTraversalHost([
        new BackupSearchEntry("root.txt", 0),
        new BackupSearchEntry(".", 0x10),
        new BackupSearchEntry("child", 0x10),
        new BackupSearchEntry("nested.txt", 0)
    ]);
    var files = new List<string>();
    BackupFileTraversalPolicy.SearchFiles("C:\\root", files, traversal);
    Check(files.SequenceEqual(["C:\\root\\root.txt", "C:\\root\\child\\nested.txt"]) &&
          traversal.ClosedCount == 2 && traversal.MessagePumpCount == 2,
        "legacy DataBackUp1 recursive traversal, filtering, cleanup, and message pumping");

    var registry = new BackupJobRegistry(new MonitorCriticalSectionAdapter(), new FakeBackupJobs());
    var first = new Job("C:\\data");
    var duplicate = new Job("c:\\DATA");
    registry.AddObjectToList(first);
    registry.AddObjectToList(duplicate);
    Check(ReferenceEquals(registry.FindObject("C:\\Data"), first),
        "legacy backup manager finds the first case-insensitive duplicate");
    Check(registry.DeleteObject("C:\\Data") && registry.Count == 1 && duplicate.Disposed,
        "legacy backup manager deletes and disposes the last matching duplicate");
}

CheckRunGateList();
CheckRoleEditorModel();
CheckSingleInstancePolicy();
CheckBackupSlices();
Console.WriteLine("Wave13 manifest_026 Release checks passed.");

public sealed class RunGateInfo
{
    public bool Enabled { get; set; }
    public string IP { get; set; } = string.Empty;
    public ushort Port { get; set; }
    public ushort DBPort { get; set; }
    public int Level { get; set; }
    public uint LastResponseTick { get; set; }
    public bool IsConnect { get; set; }
}

sealed class FakeMappingPlatform : IInstanceMappingPlatform
{
    private readonly Dictionary<string, InstanceInfo> _states = new(StringComparer.Ordinal);
    public int RestoreCount { get; private set; }
    public int ForegroundCount { get; private set; }

    public InstanceInfo Read(string name) => _states[name];

    public IInstanceMapping CreateOrOpen(string name, int byteLength, out bool alreadyExists)
    {
        alreadyExists = _states.ContainsKey(name);
        if (!alreadyExists) _states.Add(name, default);
        return new FakeMapping(_states, name);
    }

    public IInstanceMapping? Open(string name, int byteLength) =>
        _states.ContainsKey(name) ? new FakeMapping(_states, name) : null;

    public bool IsIconic(nint windowHandle) => true;
    public void Restore(nint windowHandle) => RestoreCount++;
    public void SetForeground(nint windowHandle) => ForegroundCount++;

    private sealed class FakeMapping(Dictionary<string, InstanceInfo> states, string name) : IInstanceMapping
    {
        public InstanceInfo Read() => states[name];
        public void Write(InstanceInfo info) => states[name] = info;
        public void Dispose() { }
    }
}

sealed class FakeTraversalHost(IReadOnlyList<BackupSearchEntry> entries) : IBackupFileTraversalHost
{
    private readonly Stack<(IReadOnlyList<BackupSearchEntry> Entries, int Cursor)> _searches = new();
    private readonly Dictionary<string, IReadOnlyList<BackupSearchEntry>> _entriesByWildcard =
        new(StringComparer.Ordinal)
        {
            ["C:\\root\\*.*"] = entries.Take(3).ToArray(),
            ["C:\\root\\child\\*.*"] = entries.Skip(3).ToArray()
        };
    public int ClosedCount { get; private set; }
    public int MessagePumpCount { get; private set; }
    public bool StopSearch => false;

    public int FindFirst(string wildcardPath, int attributes, out BackupSearchEntry entry)
    {
        IReadOnlyList<BackupSearchEntry> current = _entriesByWildcard.GetValueOrDefault(wildcardPath) ?? [];
        _searches.Push((current, 0));
        if (current.Count == 0) { entry = default; return 1; }
        entry = current[0];
        _searches.Pop();
        _searches.Push((current, 1));
        return 0;
    }

    public int FindNext(ref BackupSearchEntry entry)
    {
        if (_searches.Count == 0) return 1;
        var search = _searches.Pop();
        if (search.Cursor >= search.Entries.Count)
        {
            _searches.Push(search);
            return 1;
        }
        entry = search.Entries[search.Cursor];
        _searches.Push((search.Entries, search.Cursor + 1));
        return 0;
    }

    public void FindClose(ref BackupSearchEntry entry) { ClosedCount++; _searches.Pop(); }
    public void ProcessMessages() => MessagePumpCount++;
}

sealed class Job(string source)
{
    public string Source { get; } = source;
    public bool Disposed { get; set; }
}

sealed class FakeBackupJobs : IBackupJobObjectAdapter
{
    public string SourceDirectory(object backupJob) => ((Job)backupJob).Source;
    public uint GetTickCount() => 42;
    public void SetBackupTick(object backupJob, uint tick) { }
    public bool CompareText(string left, string right) => StringComparer.OrdinalIgnoreCase.Equals(left, right);
    public void Dispose(object? backupJob) { if (backupJob is Job job) job.Disposed = true; }
}

sealed class RecordingRoleDataPersistence : IRoleDataPersistence
{
    public int SavedId { get; private set; }
    public HumanRoleData? SavedHuman { get; private set; }
    public HeroRoleData? SavedHero { get; private set; }

    public bool SaveHuman(int id, HumanRoleData data)
    {
        SavedId = id;
        SavedHuman = data;
        return true;
    }

    public bool SaveHero(int id, HeroRoleData data)
    {
        SavedId = id;
        SavedHero = data;
        return true;
    }
}

sealed class RecordingRoleDataEditDialogs : IRoleDataEditDialogs
{
    public List<(string Message, string Caption)> Messages { get; } = [];

    public DialogResult ShowSaveFileDialog(IWin32Window? owner, string fileName, out string path)
    {
        path = string.Empty;
        return DialogResult.Cancel;
    }

    public DialogResult ShowOpenFileDialog(IWin32Window? owner, string fileName, out string path)
    {
        path = string.Empty;
        return DialogResult.Cancel;
    }

    public void ShowMessage(IWin32Window? owner, string message, string caption, MessageBoxButtons buttons, MessageBoxIcon icon) =>
        Messages.Add((message, caption));
}

sealed class UnusedRoleDataCodec : IRoleDataBinaryCodec
{
    public void Write(Stream destination, RoleDataKind kind, RoleCharacterData data) =>
        throw new NotSupportedException("Binary codec is not used in this check.");

    public RoleCharacterData Read(Stream source, RoleDataKind kind) =>
        throw new NotSupportedException("Binary codec is not used in this check.");
}
