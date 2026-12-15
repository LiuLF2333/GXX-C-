using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }

var h = new Host();
var result = BackupTaskAddPolicy.Add(new("  C:\\Data  ", " D:\\Backup ", true, 3, 4, 8, 9, true), h);
Check(result == BackupTaskAddResult.Added, "valid input adds");
Check(h.Events.SequenceEqual(new[]{"contains:C:\\Data", "add", "refresh", "info:增加成功！！！"}), "valid call order");
Check(h.Entry == new BackupTaskEntry("C:\\Data", "D:\\Backup", 3, 4, 0, true, true), "mode one fields");

h = new Host();
Check(BackupTaskAddPolicy.Add(new("", "x", false, 0, 0, 8, 9, false), h) == BackupTaskAddResult.MissingSource, "empty source");
Check(h.Events.SequenceEqual(new[]{"info:请选择数据目录！！！"}), "source short circuit");
h = new Host();
Check(BackupTaskAddPolicy.Add(new("x", "", false, 0, 0, 8, 9, false), h) == BackupTaskAddResult.MissingDestination, "empty destination");
Check(h.Events.SequenceEqual(new[]{"info:请选择备份目录！！！"}), "destination short circuit");
h = new Host { Existing = true };
Check(BackupTaskAddPolicy.Add(new(" x ", "d", false, 0, 0, 8, 9, false), h) == BackupTaskAddResult.DuplicateSource, "duplicate source");
Check(h.Events.SequenceEqual(new[]{"contains:x", "info:此数据目录已经存在！！！"}), "duplicate before mode/add");
h = new Host();
Check(BackupTaskAddPolicy.Add(new("x", "d", false, 1, 2, 8, 9, false), h) == BackupTaskAddResult.Added, "mode two adds");
Check(h.Entry == new BackupTaskEntry("x", "d", 8, 9, 1, true, false), "mode two fields");
Console.WriteLine("BackupTaskAddPolicy checks passed.");

sealed class Host : IBackupTaskAddHost
{
    public bool Existing; public BackupTaskEntry Entry; public List<string> Events { get; } = [];
    public bool ContainsSource(string sourceDirectory) { Events.Add("contains:" + sourceDirectory); return Existing; }
    public void Add(BackupTaskEntry entry) { Entry = entry; Events.Add("add"); }
    public void RefreshView() => Events.Add("refresh");
    public void ShowInfo(string message) => Events.Add("info:" + message);
}
