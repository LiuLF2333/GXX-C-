using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.Common;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.Mirs;

var ini = new MemoryIni();
var host = new FakeHost(ini);
var dlg = new MirsConfigDlg(host);
dlg.Logon("TestServer");
if (MirsConfigDlg.SanitizeUserName("a/b\\c:d*e?f\"g<h>i|j") != "a{b}c;d@e!f~g(h)i-j") throw new Exception("sanitization");
if (!dlg.ConfigFlags[TConfigChecked.ckShowHPLabel] || !dlg.ConfigFlags[TConfigChecked.ckBGMusic]) throw new Exception("defaults");

dlg.Initialize(0, 0, ClientGameVersion.CvHero, true);
ini.WriteInteger("Setup", "Checked0", 0);
ini.WriteBool("Setup", "Checked3", true);
ini.WriteInteger("Protect", "MedicaMode", 99);
ini.WriteInteger("Protect", "Hp1Hp", 35);
ini.WriteInteger("Protect", "Hp1Man", 123);
ini.WriteInteger("Protect", "太阳水HeroHpTime", 789);
dlg.LoadConfig("A/B");
if (!dlg.Enabled || !dlg.IsLoaded || !dlg.ConfigFlags[TConfigChecked.ckFilterExp] || dlg.ConfigFlags[TConfigChecked.ckShowHPLabel]) throw new Exception("load flags/lifecycle");
if (dlg.Settings.MedicaMode != 4 || dlg.Settings.CheckHpPercents[0] != 35 || dlg.Settings.CheckHpValues[0] != 123) throw new Exception("ini bounds/fields");
if (dlg.GetConfigFilePath() != Path.Combine(host.ApplicationDirectory, "Config", "TestServer.A{B.set")) throw new Exception("config path: " + dlg.GetConfigFilePath());
dlg.Settings.FilterMinExp = 10;
if (!dlg.CanFilterExp(5) || dlg.CanFilterExp(20)) throw new Exception("exp filter");
if (!dlg.SelectMedicaMode(4) || dlg.Settings.MedicaMode != 4 || dlg.SelectMedicaMode(5)) throw new Exception("medica mode");
dlg.SetUseSuperMedicaEnabled(true);
if (!dlg.Settings.UseSuperMedicas[4]) throw new Exception("mode specific super-medica flag");
dlg.SetSoundEnabled(true);
if (!host.SoundEnabled) throw new Exception("sound setting");

var a = new TShowItem { sItemName = "红药水" , ItemType = TItemType.i_HPMPDurg };
var b = new TShowItem { sItemName = "太阳水瓶" , ItemType = TItemType.i_HPMPDurg };
var c = new TShowItem { sItemName = "武器" , ItemType = TItemType.i_Weapon };
host.ShowItems.Add(a); host.ShowItems.Add(b); host.ShowItems.Add(c);
if (dlg.RefreshItemList(TItemType.i_HPMPDurg, "红药水").Count != 1) throw new Exception("category/search");
if (dlg.RefreshItemList(TItemType.i_HPMPDurg, "太阳水瓶 extended").Count != 1) throw new Exception("reverse contains legacy search");
if (!dlg.SetItemFlag(a, 2, true) || !a.boPickup || host.SaveItems != 1) throw new Exception("item flag persistence");
if (dlg.FindPickItem("红药水") != true || dlg.FindShowItem("missing")) throw new Exception("item lookups");

dlg.LoadClientConfig(new MirsClientConfigData { BoNotCanUseClientConfig = true, ClientConfigTabSheetVisibles = [true,false,true], UseSuperMedicaItemNames = ["hp", "mp"] });
if (dlg.HandleClientCheckboxClick(TConfigChecked.ckMagicLock, false)) throw new Exception("server restriction");
if (dlg.Settings.SuperMedicaItemNames[0] != "hp" || host.LastHeroVisibility != true || !host.LastVisibleTabs.SequenceEqual([0,2])) throw new Exception("client config mapping");

dlg.SaveConfigFile();
if (!ini.ReadBool("Setup", "Checked3", false) || ini.ReadInteger("Protect", "MedicaMode", 0) != 99) throw new Exception("save flag contract");
if (ini.ReadBool("Protect", "hphBoUse", true)) throw new Exception("item option key layout");
if (host.SentPluginConfig != 1 || host.RepeatCalls == 0) throw new Exception("host callbacks");
dlg.Close();
if (dlg.Enabled || host.Backups != 1 || host.WindowVisible) throw new Exception("close lifecycle");
dlg.Dispose();
Console.WriteLine("Mirs config compatibility checks passed");

sealed class MemoryIni : IMirsIniStore
{
    private readonly Dictionary<(string,string),string> _v = new();
    public bool ReadBool(string s,string k,bool d) => _v.TryGetValue((s,k),out var v) ? (v == "1" || (bool.TryParse(v,out var b) && b)) : d;
    public int ReadInteger(string s,string k,int d) => _v.TryGetValue((s,k),out var v) && int.TryParse(v,out var n) ? n : d;
    public void WriteBool(string s,string k,bool v) => _v[(s,k)] = v.ToString();
    public void WriteInteger(string s,string k,int v) => _v[(s,k)] = v.ToString();
    public void Dispose() { }
}

sealed class FakeHost(MemoryIni ini) : IMirsConfigHost
{
    public string ApplicationDirectory => @"C:\Client";
    public string ServerName { get; set; } = "TestServer";
    public string CharacterName => "";
    public string? CurrentCharacterName { get; set; }
    public bool SoundEnabled { get; set; }
    public bool WindowVisible { get; set; } = true;
    public int SaveItems { get; private set; }
    public int Backups { get; private set; }
    public int SentPluginConfig { get; private set; }
    public int RepeatCalls { get; private set; }
    public uint TickCount { get; set; } = 100;
    public bool LastHeroVisibility { get; private set; }
    public IReadOnlyList<int> LastVisibleTabs { get; private set; } = [];
    public IList<TShowItem> ShowItems { get; } = new List<TShowItem>();
    public IMirsIniStore OpenIni(string path) => ini;
    public void InitializeUi(nint h, byte s, ClientGameVersion v, bool w) { }
    public void LoadHelpFile() { }
    public void RefreshConfiguration(IReadOnlyDictionary<TConfigChecked,bool> f, MirsSettings s) { }
    public void ApplyBackgroundAudio(bool backgroundMusic, bool repeatBackgroundMusic) => RepeatCalls++;
    public void SendPluginConfig(int index) => SentPluginConfig++;
    public void LoadItemFile() { }
    public void SaveItemFile() => SaveItems++;
    public void BackupItemFile() => Backups++;
    public IReadOnlyList<TShowItem> GetDefaultItems(TItemType type) => [];
    public bool ConfirmRestoreItemDefaults() => true;
    public void ShowItemHint(string name, int x, int y) { }
    public void ShowSoundConfigHint() { }
    public void ApplyClientConfig(MirsClientConfigData c, bool hero, IReadOnlyList<int> tabs) { LastHeroVisibility=hero; LastVisibleTabs=tabs; }
    public void RunAutoItemCycle() { }
    public void LogError(string message) { }
}







