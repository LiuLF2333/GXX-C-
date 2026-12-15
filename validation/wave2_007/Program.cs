using GameOfGeeM2.CSharp.DBServer;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var host = new FakeHost();
using var form = new TFrmFDBExplore(host);
Check(form.Timer1.Enabled && form.Timer1.Interval == 2500, "FormCreate timer setup");
Check(form.CkLv1.Checked && form.CkLv7.Checked && form.CkLv14.Checked, "DFM checkbox defaults");
Check(form.ClearIndex == 0 && form.ClearCount == 0 && form.ClearItemIndexCount == 0, "clear counters reset");

form.EdFind.Text = "  hero  ";
form.SearchByName();
Check(host.Db.LastSearch == "hero" && form.ListBox1.Items.Count == 2 && form.ListBox2.Items[1]?.ToString() == "8", "search and parallel index list");
Check(host.Db.OpenExCount == 1 && host.Db.CloseCount == 1, "search open/close");

form.ListBox1.SelectedIndex = 1;
host.ConfirmResult = false;
form.BtnDelClick();
Check(host.Db.DeleteCalls.Count == 0, "delete cancellation");
host.ConfirmResult = true;
form.BtnDelClick();
Check(host.Db.DeleteCalls.SequenceEqual([8]), "selected result index deletion");
Check(host.Db.CloseCount == 2, "delete closes database");

host.ConfirmResult = true;
form.BtnRebuildClick();
Check(host.Db.RebuildCount == 1 && host.Information.Last() == "数据库重建完成！！！", "confirmed rebuild");
form.BtnBlankCountClick();
Check(form.ListBox1.Items.Count == 0 && form.ListBox2.Items.Count == 0, "clear both result lists");

form.BtnAutoCleanClick();
Check(host.AutoClearEnabled && form.BtnAutoClean.Text == "自动清理", "enable auto clean caption");
host.Db.Rows.Clear();
host.Db.Rows.Add(new HumDataInfo { Name = "Expired", CreateDate = new DateTime(2020, 1, 1), Level = 1 });
host.Db.Rows.Add(new HumDataInfo { Name = "keep" });
host.Now = new DateTime(2025, 5, 15);
form.Timer1Timer();
Check(host.Db.DeleteCalls.Last() == 0 && host.DeletedOnline.SequenceEqual(["Expired"]), "expired record deletion and online cleanup");
Check(form.ClearIndex == 1 && form.ClearCount == 1 && form.ClearRecordCount == 2, "auto-clean scan counters advance");

form.Timer1Timer(); // index 1 scans the remaining row
form.Timer1Timer(); // next tick wraps the index to zero
var young = new HumDataInfo { CharacterName = "Young", CreateDate = host.Now, Level = 100 };
young.HumItems.Add(new HumItem(11, 77));
young.HumItems.Add(new HumItem(12, 88));
young.HumAddItems.Add(new HumItem(13, 77));
young.BagItems.Add(new HumItem(14, 77));
young.StorageItems.Add(new HumItem(15, 77));
host.Db.Rows.Clear(); host.Db.Rows.Add(young);
host.ClearMakeIndexes.Add(77);
form.Timer1Timer(); // wraps (index 1 >= count)
form.Timer1Timer(); // scans record 0
Check(young.HumItems[0].Index == 0 && young.HumItems[1].Index == 12, "item index clearing preserves unrelated item");
Check(young.HumAddItems[0].Index == 0 && young.BagItems[0].Index == 0 && young.StorageItems[0].Index == 0, "all inventory groups scanned");
Check(host.LogLines.Count == 4 && form.ClearItemIndexCount == 4, "clear log count");
Check(host.LogLines.Take(4).Select(line => line.Split('\t')[1]).SequenceEqual(["15", "14", "13", "11"]), "legacy item traversal order in log");

form.BtnAutoCleanClick();
Check(!host.AutoClearEnabled && form.BtnAutoClean.Text == "已停止清理", "disable auto clean caption");

var date = TFrmFDBExplore.GetDateTime(new DateTime(2024, 3, 5), 1, 6);
Check(date == new DateTime(2024, 1, 27), "legacy month/day subtraction fallback");

host.CopyRequest = new HumCopyRequest("src", "dest", "user");
host.NewCharacterResult = false;
form.BtnCopyNewClick();
Check(host.CopyCalls == 0, "copy-new creation failure short-circuit");
host.NewCharacterResult = true;
form.BtnCopyNewClick();
Check(host.CopyCalls == 1 && host.Information.Last().Contains("src -> dest", StringComparison.Ordinal), "copy-new success");

form.FormDestroy();
Check(!form.Timer1.Enabled, "FormDestroy stops timer");
Console.WriteLine("FDBexpl behavior checks passed.");

sealed class FakeDb : IHumDataExplorerDatabase
{
    public List<HumDataInfo> Rows { get; } = [];
    public List<int> DeleteCalls { get; } = [];
    public int OpenCount { get; private set; }
    public int OpenExCount { get; private set; }
    public int CloseCount { get; private set; }
    public int RebuildCount { get; private set; }
    public string LastSearch { get; private set; } = "";
    public int Count => Rows.Count;
    public bool Open() { OpenCount++; return true; }
    public bool OpenEx() { OpenExCount++; return true; }
    public void Close() => CloseCount++;
    public IReadOnlyList<(string Name, int RecordIndex)> Find(string characterName)
    {
        LastSearch = characterName;
        return [("first", 4), ("second", 8)];
    }
    public int Get(int index, out HumDataInfo record) { record = Rows[index]; return index; }
    public void Delete(int index) { DeleteCalls.Add(index); if (index >= 0 && index < Rows.Count) Rows.RemoveAt(index); }
    public void Update(int index, HumDataInfo record) => Rows[index] = record;
    public void Rebuild() => RebuildCount++;
}

sealed class FakeHost : IFDBexplHost
{
    public FakeDb Db { get; } = new();
    public IHumDataExplorerDatabase HumDataDB => Db;
    public int TimerInterval => 2500;
    public bool AutoClearEnabled { get; set; }
    public IReadOnlyList<HumAutoCleanLimit> AutoCleanLimits { get; } = [
        new(true, 1, 0, 1), new(true, 7, 0, 1), new(true, 14, 0, 4)];
    public HashSet<int> ClearMakeIndexes { get; } = [];
    public bool IsClearMakeIndex(int makeIndex) => ClearMakeIndexes.Contains(makeIndex);
    public bool ConfirmResult { get; set; }
    public List<string> Information { get; } = [];
    public string? RequestNewCharacterName() => "requested";
    public HumCopyRequest? CopyRequest { get; set; }
    public HumCopyRequest? RequestCopyRecord() => CopyRequest;
    public List<string> DeletedOnline { get; } = [];
    public void DeleteOnlineCharacter(string characterName) => DeletedOnline.Add(characterName);
    public bool NewCharacterResult { get; set; }
    public int CopyCalls { get; private set; }
    public bool NewCharacterData(string name, int a, int b, int c, bool flag) => NewCharacterResult;
    public bool CopyHumanData(string sourceName, string destinationName, string userId) { CopyCalls++; return true; }
    public List<string> LogLines { get; private set; } = [];
    public List<string> ReadClearItemLog() => [.. LogLines];
    public void SaveClearItemLog(IReadOnlyList<string> newestFirstLines) => LogLines = [.. newestFirstLines];
    public DateTime Now { get; set; } = new(2025, 5, 31);
    public bool Confirm(string message) => ConfirmResult;
    public void ShowInformation(string message) => Information.Add(message);
}
