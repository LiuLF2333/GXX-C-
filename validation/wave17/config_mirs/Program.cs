using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.Common;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.Mirs;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MirsConfigDlg.pas"));
Check(pascal.Contains("case ACol of", StringComparison.Ordinal) &&
      pascal.Contains("      0: ;", StringComparison.Ordinal) &&
      pascal.Contains("    FileItemDB.SaveToFile;", StringComparison.Ordinal),
    "Pascal saves item DB after dispatch for all columns");

var host = new TestHost();
var dlg = new MirsConfigDlg(host);
var row = new TShowItem { sItemName = "Healing", boHintMsg = false, boPickup = false, boShowName = false };
host.ShowItems.Add(row);
Check(dlg.SetItemFlag(row, 0, false) == false, "name column does not report a flag mutation");
Check(host.Saves == 1, "name-column click still saves the item database");
Check(dlg.SetItemFlag(row, 99, true) == false && host.Saves == 2, "unrecognized column click also follows unconditional save behavior");
Check(dlg.SetItemFlag(row, 1, true) && row.boHintMsg && host.Saves == 3, "hint checkbox mutates and saves");
Check(dlg.SetItemFlag(row, 2, false) && !row.boPickup && host.Saves == 4, "pickup checkbox sets and saves");
Check(dlg.SetItemFlag(row, 3, true) && row.boShowName && host.Saves == 5, "show-name checkbox mutates and saves");
Console.WriteLine("Wave17 Mirs item click persistence checks passed.");

sealed class TestHost : IMirsConfigHost
{
    public string ApplicationDirectory => string.Empty;
    public string ServerName => string.Empty;
    public string CharacterName => string.Empty;
    public string? CurrentCharacterName => null;
    public bool SoundEnabled { get; set; }
    public bool WindowVisible { get; set; }
    public uint TickCount => 0;
    public int Saves { get; private set; }
    public IList<TShowItem> ShowItems { get; } = new List<TShowItem>();
    public IMirsIniStore OpenIni(string path) => throw new NotSupportedException();
    public void InitializeUi(nint handle, byte screenMode, ClientGameVersion clientVersion, bool windowMode) { }
    public void LoadHelpFile() { }
    public void RefreshConfiguration(IReadOnlyDictionary<TConfigChecked, bool> flags, MirsSettings settings) { }
    public void ApplyBackgroundAudio(bool backgroundMusic, bool repeatBackgroundMusic) { }
    public void SendPluginConfig(int index) { }
    public void LoadItemFile() { }
    public void SaveItemFile() => Saves++;
    public void BackupItemFile() { }
    public IReadOnlyList<TShowItem> GetDefaultItems(TItemType itemType) => [];
    public bool ConfirmRestoreItemDefaults() => false;
    public void ShowItemHint(string itemName, int x, int y) { }
    public void ShowSoundConfigHint() { }
    public void ApplyClientConfig(MirsClientConfigData config, bool showHeroControls, IReadOnlyList<int> visibleTabIndexes) { }
    public void RunAutoItemCycle() { }
    public void LogError(string message) { }
}
