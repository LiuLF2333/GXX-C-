using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.Common;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.Mir;

var host = new FakeHost();
var settings = new MirConfigSettings();
settings.ConfigChecked[(int)TConfigChecked.ckShowRadarPlayer] = true;
settings.ConfigChecked[(int)TConfigChecked.ckShowRadarActor] = true;
settings.ConfigChecked[(int)TConfigChecked.ckShowRadarNpc] = true;
settings.ConfigChecked[(int)TConfigChecked.ckShowRadarAttackNpc] = true;
var controller = new MirConfigSettingsController(host, settings);

Check(settings.ConfigChecked.Length == 134, "shared checkbox count");
Check(settings.ConfigChecked[(int)TConfigChecked.ckShowHPLabel], "constructor defaults HP label on");
Check(settings.ConfigChecked[(int)TConfigChecked.ckMagicLock], "constructor defaults magic lock on");
Check(settings.ConfigChecked[(int)TConfigChecked.ckNotNeedShift], "constructor defaults no-shift on");
Check(settings.ConfigChecked[(int)TConfigChecked.ckBGMusic] && settings.ConfigChecked[(int)TConfigChecked.ckRepeatBGMusic], "constructor defaults background music on");
Check(settings.ConfigChecked[(int)TConfigChecked.ckAutoPickUpItem], "constructor defaults pickup on");
Check(settings.ConfigChecked[(int)TConfigChecked.ckAutoDetourPath], "constructor defaults detour on");
Check(settings.ConfigChecked[(int)TConfigChecked.ckShowRadarPlayer], "radar flag remains externally initialized");
Check(settings.SoundVolume == 100 && settings.ColorShowEffect == 3 && settings.SpecialColor == 249, "Delphi record scalar defaults");
Check(settings.RenewAutoPercentChecks[0] == false && settings.RenewAutoPercentChecks[4], "renew percentage defaults");
Check(settings.RenewSpecialHpTimes[4] == 3000 && settings.CheckDuraMin[0] == 20 && settings.CheckDuraTime[0] == 30,
    "medicine/durability defaults");
Check(settings.SuperMedicaHpTimes[4, 8] == 500 && settings.SuperMedicaItemNames.Length == 9, "super potion defaults");
Check(controller.GetConfigFilePath() == @"C:\client\Config\MirSrv.Hero_Name.set", "server/character file mapping");
Check(host.PluginUserName == "Hero_Name", "sanitized character stored for plugin list files");

var ini = host.Ini;
ini.SetInt("Setup", "Volume", 73);
ini.SetBool("Setup", "Checked0", false);
ini.SetBool("Setup", "Checked109", false);
ini.SetBool("Setup", "Checked110", true);
ini.SetBool("Setup", "Checked111", false);
ini.SetBool("Setup", "Checked112", true);
ini.SetInt("Setup", "FilterMinExp", 777);
ini.SetInt("Setup", "ColorShowEff", 5);
ini.SetInt("Setup", "SpecialColor", 12);
ini.SetInt("Protect", "MedicaMode", 99);
ini.SetInt("Protect", "RenewHeroNormalHpTime", 4);
ini.SetInt("Protect", "RenewSpecialzHeroNormalMpTime", 0);
ini.SetInt("Protect", "RenewDuraMin", -5);
ini.SetString("Protect", "RenewDuraItemName", "  ");
ini.SetInt("Protect", "RenewDuraTime", 0);
ini.SetInt("Protect", "HeroDodgeHPPercent", -25);
ini.SetInt("Protect", "超级疗伤药zHeroHp", 83);
ini.SetInt("Protect", "超级疗伤药zHeroHpTime", 10);
ini.SetBool("Protect", "超级疗伤药zBoUse", true);
ini.SetInt("GJ", "GJGroupAttackCount", -3);
ini.SetInt("GJ", "GJPlayAttackOption", 4);
ini.SetBool("Hotkey", "Use0", true);
ini.SetInt("Hotkey", "Key0", 0x41);
ini.SetInt("Hotkey", "Shift0", (int)ShiftState.Ctrl);

controller.LoadConfigFile();
Check(settings.SoundVolume == 73 && !settings.ConfigChecked[0] && settings.FilterMinimumExperience == 777, "Setup load");
Check(settings.ColorShowEffect == 5 && settings.SpecialColor == 12, "client effect settings load");
Check(settings.MedicaMode == 4, "MedicaMode clamped to 0..4");
Check(settings.RenewHpTimes[1] == 150, "normal potion time min clamp and correct mode key");
Check(settings.RenewHpPercent[1] == 97, "missing mode percent keeps record default");
Check(settings.RenewSpecialMpTimes[2] == 150, "special potion time lower bound and z mode key");
Check(settings.CheckDuraMin[0] == 1 && settings.CheckDuraValue[0] == MirConfigSettings.DefaultDuraItemName && settings.CheckDuraTime[0] == 2,
    "durability min/name/time fallbacks");
Check(settings.HeroDodgeHpPercent == -25, "hero dodge percentage is not clamped");
Check(settings.SuperMedicaUse[2, 8] && settings.SuperMedicaHp[2, 8] == 83 && settings.SuperMedicaHpTimes[2, 8] == 150,
    "item namespaced z-super-medicine keys");
Check(settings.GroupAttackCount == -3 && settings.PlayAttackOption == 4, "GJ option values are not range-clamped");
Check(settings.Hotkeys[0].Use && settings.Hotkeys[0].Key == 0x41 && settings.Hotkeys[0].Shift == ShiftState.Ctrl, "hotkey read");
Check(host.AppliedVisual.Count == 1 && host.AppliedVisual[0] == (5, 12), "Setup values are mirrored in load order");
Check(host.AppliedGameJob.Count == 1 && host.AppliedGameJob[0] == (-3, 4), "GJ values are mirrored after their INI reads");

controller.SaveConfigFile();
Check(!ini.ReadBool("Setup", "Checked109", true) && ini.ReadBool("Setup", "Checked110", false) &&
      !ini.ReadBool("Setup", "Checked111", true) && ini.ReadBool("Setup", "Checked112", false),
    "all four radar checkbox keys are preserved");
Check(ini.ReadInteger("Protect", "MedicaMode", -1) == 99, "source loads but does not overwrite MedicaMode");
Check(ini.ReadInteger("Protect", "超级疗伤药fHeroHpPercent", -1) == -1, "there is no unexpected f key");
Check(ini.ReadInteger("Protect", "超级疗伤药fHeroHp", -1) == settings.SuperMedicaHp[3, 8], "mode f super-potion key save");
Check(ini.ReadBool("Protect", "超级疗伤药zBoUse", false), "super-medicine use key save");
Check(ini.ReadInteger("Hotkey", "Shift0", 0) == (int)ShiftState.Ctrl, "hotkey key save");
Check(ini.ReadInteger("GJ", "GJGroupAttackCount", 0) == -3, "GJ scalar save");
Check(!ini.Contains("Protect", "AutoUseMagicTime") && settings.AutoUseMagicTime == 0, "UI-only AutoUseMagicTime not persisted by source pair");

controller.SetRenewHpTime(2, 1);
controller.SetRenewMpTime(4, 500);
controller.SetRenewSpecialHpTime(1, 2);
controller.SetSuperMedicaMpTime(0, 0, 1);
controller.SetDurabilityMinimum(0, 0);
controller.SetDurabilityTime(1, 1);
Check(settings.RenewHpTimes[2] == 150 && settings.RenewMpTimes[4] == 500, "renew control minimum interval");
Check(settings.RenewSpecialHpTimes[1] == 150 && settings.SuperMedicaMpTimes[0, 0] == 150, "special and super potion edit bounds");
Check(settings.CheckDuraMin[0] == 1 && settings.CheckDuraTime[1] == 2, "durability edit bounds");

Console.WriteLine("MirConfig INI/default/validation checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + name);
}

sealed class FakeHost : IMirConfigSettingsHost
{
    public string ConfigDirectory => @"C:\client\Config";
    public string ServerName => "MirSrv";
    public string CurrentCharacterName => "Hero/Name";
    public string PluginUserName { get; set; } = "old";
    public int MinimumPotionIntervalMilliseconds => 150;
    public MemoryIni Ini { get; } = new();
    public List<(int Color, int Special)> AppliedVisual { get; } = new();
    public List<(int GroupCount, int PlayAttack)> AppliedGameJob { get; } = new();
    public string SanitizeFileName(string value) => value.Replace('/', '_');
    public void EnsureDirectory(string path) { }
    public IMirConfigSettingsIni OpenIni(string path) => Ini;
    public void ApplyLoadedVisualSettings(int colorShowEffect, int specialColor) => AppliedVisual.Add((colorShowEffect, specialColor));
    public void ApplyLoadedGameJobSettings(MirConfigSettings settings) => AppliedGameJob.Add((settings.GroupAttackCount, settings.PlayAttackOption));
    public void ReportSaveError(string message) => throw new InvalidOperationException(message);
}

sealed class MemoryIni : IMirConfigSettingsIni
{
    private readonly Dictionary<(string Section, string Key), object> _values = new();
    public void SetInt(string section, string key, int value) => _values[(section, key)] = value;
    public void SetBool(string section, string key, bool value) => _values[(section, key)] = value;
    public void SetString(string section, string key, string value) => _values[(section, key)] = value;
    public bool Contains(string section, string key) => _values.ContainsKey((section, key));
    public bool ReadBool(string section, string key, bool defaultValue) =>
        _values.TryGetValue((section, key), out var value) ? value is bool b ? b : Convert.ToInt32(value) != 0 : defaultValue;
    public int ReadInteger(string section, string key, int defaultValue) =>
        _values.TryGetValue((section, key), out var value) ? Convert.ToInt32(value) : defaultValue;
    public string ReadString(string section, string key, string defaultValue) =>
        _values.TryGetValue((section, key), out var value) ? Convert.ToString(value) ?? defaultValue : defaultValue;
    public void WriteBool(string section, string key, bool value) => SetBool(section, key, value);
    public void WriteInteger(string section, string key, int value) => SetInt(section, key, value);
    public void WriteString(string section, string key, string value) => SetString(section, key, value);
    public void Dispose() { }
}
