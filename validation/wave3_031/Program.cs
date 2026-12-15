using System.Text;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.Mir;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new Host
{
    BindListFilePath = @"C:\game\Config\server-BindItemList.txt",
    NormalProtectItems = ["HP药", "MP药", "小退"]
};
var model = new MirConfigUnbindItems(host, Encoding.UTF8);

host.Files[host.BindListFilePath] = " 1/小红药/绑定药/0 \r\n2/蓝药/大蓝药/0\r\n3/特药/绑定特药/0\r\n3/魔法药/绑定魔药/1\r\n4/书籍/书籍绑定/1\r\n5/毒药/毒药绑定/0\r\n2//\r\nnot-a-type/name/bind/0\r\n";
model.Load();
Check(model.Items.Count == 5, "loader accepts types 1..4, skips malformed rows, and retains duplicates/order");
Check(model.Items[0] == new MirConfigUnbindItem(MirConfigUnbindItemType.Hp, "小红药", "绑定药"), "line trimming and field decoding");
Check(model.Items[3].SpecialMp, "loader parses final special-MP flag");
Check(model.Items[4].Type == MirConfigUnbindItemType.Book && model.Items[4].SpecialMp, "loader reads the flag for every type before save-time normalization");

Check(model.Select(0) == MirConfigUnbindEditResult.Changed && model.GroupItemIndex == 0 && model.DeleteEnabled && model.EditEnabled, "selection populates editor and enables actions");
Check(model.Select(3) == MirConfigUnbindEditResult.Changed && model.GroupItemIndex == 3, "special MP selection maps to special group index");
Check(model.Select(4) == MirConfigUnbindEditResult.Changed && model.GroupItemIndex == 4, "book selection maps to fifth combo entry");

model.ItemNameText = "新书";
model.BindItemNameText = "书名";
model.GroupItemIndex = 4;
Check(model.Add() == MirConfigUnbindEditResult.Changed, "add validates and appends");
Check(model.Items[^1] == new MirConfigUnbindItem(MirConfigUnbindItemType.Book, "新书", "书名"), "poison combo entry maps to persisted Book type");
Check(model.SaveEnabled && !model.DeleteEnabled && model.SelectedIndex == -1, "list rebuild clears selection and enables save");

model.ItemNameText = "特殊 MP";
model.BindItemNameText = string.Empty;
model.GroupItemIndex = 3;
model.Add();
Check(model.Items[^1] == new MirConfigUnbindItem(MirConfigUnbindItemType.Special, "特殊 MP", string.Empty, SpecialMp: true), "book combo entry maps to special-MP record");

int countBeforeEmpty = model.Items.Count;
model.ItemNameText = "";
Check(model.Add() == MirConfigUnbindEditResult.EmptyItemName && model.Items.Count == countBeforeEmpty, "empty item name is rejected without changing list");
Check(host.Messages.Last() == "请输入物品名称！" && host.FocusCount == 1, "empty-name rejection displays message and focuses item name");

model.Select(0);
model.ItemNameText = "changed";
model.BindItemNameText = "bound";
model.GroupItemIndex = 4;
Check(model.EditSelected() == MirConfigUnbindEditResult.Changed, "edit updates selected entry");
Check(model.Items[0] == new MirConfigUnbindItem(MirConfigUnbindItemType.Book, "changed", "bound"), "edit uses same enum mapping as add");

model.Select(1);
Check(model.DeleteSelected() == MirConfigUnbindEditResult.Changed && model.Items.Count == countBeforeEmpty - 1, "delete removes selected record");
Check(model.SaveEnabled, "delete enables save");

model.Save();
string saved = host.Files[host.BindListFilePath];
Check(saved.Contains("4/新书/书名/0\r\n", StringComparison.Ordinal), "book rows save enum and normalize special flag to zero");
Check(saved.Contains("3/特殊 MP//1\r\n", StringComparison.Ordinal), "special-MP rows preserve flag");
Check(saved.EndsWith("\r\n", StringComparison.Ordinal), "list file uses Delphi CRLF/TStringList text terminator");
Check(!model.SaveEnabled && host.EnsuredDirectories.Contains(@"C:\game\Config"), "save creates directory and clears save button");

host.CloseBookProtect = true;
host.CloseLogoutProtect = true;
var disabled = model.RefreshProtectionOptions();
Check(!disabled.Enabled && disabled.HpItems.Count == 0 && disabled.SelectionWasCleared, "both protections closed clears/disables options");
Check(host.ClearedModes.SequenceEqual([host.MedicaMode]), "both-closed branch resets current medicine-mode HP/MP values");

host.CloseBookProtect = true;
host.CloseLogoutProtect = false;
var onlyExit = model.RefreshProtectionOptions();
Check(onlyExit.Enabled && onlyExit.HpItems.SequenceEqual(["小退"]), "close-book branch only permits 小退");

host.CloseBookProtect = false;
host.CloseLogoutProtect = true;
var noLogout = model.RefreshProtectionOptions();
Check(noLogout.HpItems.SequenceEqual(["HP药", "MP药", "changed", "书籍", "新书"]), "close-logout branch excludes 小退 and adds custom books");

host.CloseLogoutProtect = false;
var normal = model.RefreshProtectionOptions();
Check(normal.HpItems.SequenceEqual(["HP药", "MP药", "changed", "书籍", "新书", "小退"]), "normal branch keeps 小退 last after custom books");

Check(MirConfigUnbindItems.TryParseLine("1///药名/0", out var skippedSeparators) && skippedSeparators.ItemName == "药名", "field splitter skips leading delimiters like GetValidStr3_Ex");
Check(!MirConfigUnbindItems.TryParseLine("5/poison//0", out _), "MShare loader rejects persisted type 5");
Check(MirConfigUnbindItems.Serialize([new(MirConfigUnbindItemType.Book, "book", "", true)]) == "4/book//0\r\n", "serializer only stores special-MP flag for Special records");

Console.WriteLine("MirConfigDlg unbind-item and protection-option checks passed.");

sealed class Host : IMirConfigUnbindItemsHost
{
    public required string BindListFilePath { get; init; }
    public Dictionary<string, string> Files { get; } = new(StringComparer.OrdinalIgnoreCase);
    public bool CloseBookProtect { get; set; }
    public bool CloseLogoutProtect { get; set; }
    public int MedicaMode { get; set; } = 2;
    public IReadOnlyList<string> NormalProtectItems { get; set; } = Array.Empty<string>();
    public List<string> Messages { get; } = new();
    public List<string> EnsuredDirectories { get; } = new();
    public List<int> ClearedModes { get; } = new();
    public MirConfigProtectionOptions? CurrentOptions { get; private set; }
    public int FocusCount { get; private set; }
    public bool FileExists(string path) => Files.ContainsKey(path);
    public string ReadAllText(string path, Encoding encoding) => Files[path];
    public void EnsureDirectory(string directory) => EnsuredDirectories.Add(directory);
    public void WriteAllText(string path, string text, Encoding encoding) => Files[path] = text;
    public void ClearCheckValues(int medicaMode) => ClearedModes.Add(medicaMode);
    public void SetProtectionOptions(MirConfigProtectionOptions options) => CurrentOptions = options;
    public void ShowMessage(string text) => Messages.Add(text);
    public void FocusItemName() => FocusCount++;
}
