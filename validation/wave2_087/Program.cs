using GameOfGeeM2.CSharp.ClientHge.GameConfig.MirReturn;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new FakeHost { CurrentUserName = "a/b:c*d?e\"f<g>h|i\\j" };
var lists = new MirReturnNameListSettings(host, "TestServer");
Check(MirReturnNameListSettings.SanitizeUserName(host.CurrentUserName) == "a{b;c@d!e~f(g)h-i}j", "username map");
Check(lists.GetBossFilePath().EndsWith("TestServer.a{b;c@d!e~f(g)h-i}j.Boss.set", StringComparison.Ordinal), "user-specific boss path");

Check(!lists.AddBoss(), "empty boss rejected");
lists.SetBossEditText("  Dragon  ");
Check(lists.AddBoss(), "boss add");
Check(host.Writes[^1].Path.EndsWith(".Boss.set", StringComparison.Ordinal), "save after add");
lists.SetBossEditText("dragon");
Check(!lists.AddBoss() && host.Messages[^1] == "Boss名已存在，添加失败", "case-insensitive duplicate");
lists.SelectBoss(0);
lists.SetBossEditText("Red Dragon");
Check(lists.ModifyBoss() && lists.BossNames[0] == "Red Dragon", "selected rename");
lists.SetBossEditText("Mage");
Check(lists.AddBoss(), "second distinct boss");
lists.SelectBoss(0);
lists.SetBossEditText("Mage");
Check(!lists.ModifyBoss() && host.Writes.Count == 3, "duplicate rename rejected without saving");
Check(lists.DeleteSelectedBoss() && lists.BossNames.SequenceEqual(new[] { "Mage" }), "delete selected");
lists.SelectBoss(0);
Check(lists.DeleteSelectedBoss() && lists.BossNames.Count == 0, "delete final selected boss");
Check(host.Writes[^1].Lines.Length == 0 && host.BossText == string.Empty, "empty Delphi TStringList.Text");

host.Files[lists.GetGJMonsterFilePath()] = new[] { "Rat", "Boar" };
lists.LoadGJMonsterList();
Check(lists.GJMonsterNames.SequenceEqual(new[] { "Rat", "Boar" }), "load list");
Check(lists.SelectedGJMonsterIndex == -1 && !lists.GJMonsterModifyEnabled, "load resets selection and buttons");
lists.SelectGJMonster(1);
Check(lists.GJMonsterEditText == "Boar" && lists.GJMonsterDeleteEnabled, "selection copies text");
lists.SetGJMonsterEditText(" rat ");
Check(!lists.ModifyGJMonster(), "other case-insensitive duplicate rejected");
lists.SetGJMonsterEditText("Wolf");
Check(lists.ModifyGJMonster() && host.GjMonsterText == "Rat\r\nWolf\r\n", "modify persists complete text");
Check(lists.DeleteSelectedGJMonster() && lists.GJMonsterNames.SequenceEqual(new[] { "Rat" }), "monster delete");

var medical = new MirReturnMedicalSettings();
Check(medical.SetMedicalModeFromConfig(-12) == 0 && medical.SetMedicalModeFromConfig(99) == 4, "mode clamps to five slots");
medical.SetMedicalModeFromConfig(2);
medical.CheckHpPercent[2] = 110;
medical.CheckMpPercent[2] = 99;
medical.SetAutoCheckPercent(true, medical.CheckHpPercent[2], medical.CheckMpPercent[2]);
Check(medical.CheckHpPercent[2] == 50 && medical.CheckMpPercent[2] == 99, "auto check cap only values greater than 99");
medical.RenewHpPercent[2] = 100;
medical.RenewMpPercent[2] = 101;
medical.RenewSpecialHpPercent[2] = 120;
medical.RenewSpecialMpPercent[2] = 99;
medical.SetAutoRenewPercent(true);
Check(medical.RenewHpPercent[2] == 50 && medical.RenewMpPercent[2] == 50 && medical.RenewSpecialHpPercent[2] == 30 && medical.RenewSpecialMpPercent[2] == 99, "renew fallback values");
medical.SuperMedicineHpPercent[2, 8] = 100;
medical.SuperMedicineMpPercent[2, 0] = 102;
medical.SetAutoSuperMedicinePercent(true);
Check(medical.SuperMedicineHpPercent[2, 8] == 50 && medical.SuperMedicineMpPercent[2, 0] == 50, "nine medicine values normalize");
Check(medical.SuperMedicineHpPercent[1, 8] == 0, "other modes remain isolated");

var clientHost = new FakeHost { IsInitialized = false };
var clientSettings = new MirReturnClientSettings(clientHost);
Check(clientSettings.GetChecked("ckShowHPLabel") && clientSettings.GetChecked("ckNearHint"), "constructor defaults true");
Check(!clientSettings.GetChecked("ckShowUserName") && !clientSettings.GetChecked("unlisted"), "other preferences default false");
Check(clientSettings.SetChecked("ckShowHPLabel", false) && clientHost.RefreshCount == 0, "refresh suppressed before initialized");
clientHost.IsInitialized = true;
Check(clientSettings.SetChecked("ckShowHPLabel", true) && clientHost.RefreshCount == 1, "change refreshes initialized form");
Check(!clientSettings.SetChecked("ckShowHPLabel", true) && clientHost.RefreshCount == 1, "same value does not refresh");

Console.WriteLine("MirReturn settings behavior checks passed.");

sealed class FakeHost : IMirReturnConfigHost
{
    public string ApplicationDirectory { get; set; } = Path.Combine(Path.GetTempPath(), "MirReturn");
    public string CurrentUserName { get; set; } = string.Empty;
    public string PluginUserName { get; set; } = string.Empty;
    public bool IsInitialized { get; set; }
    public Dictionary<string, string[]> Files { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<(string Path, string[] Lines)> Writes { get; } = new();
    public List<string> Messages { get; } = new();
    public string BossText { get; private set; } = string.Empty;
    public string GjMonsterText { get; private set; } = string.Empty;
    public int RefreshCount { get; private set; }
    public void EnsureDirectory(string path) { }
    public bool FileExists(string path) => Files.ContainsKey(path);
    public IReadOnlyList<string> ReadLines(string path) => Files[path];
    public void WriteLines(string path, IReadOnlyList<string> lines)
    {
        var copy = lines.ToArray();
        Writes.Add((path, copy));
        Files[path] = copy;
    }
    public void SetBossListText(string text) => BossText = text;
    public void SetGJMonsterListText(string text) => GjMonsterText = text;
    public void ShowMessage(string text) => Messages.Add(text);
    public void RefConfig() => RefreshCount++;
}
