using System.Globalization;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.Common;

namespace GameOfGeeM2.CSharp.ClientHge.GameConfig.Mir;

/// <summary>Small INI surface used by the configuration portion of MirConfigDlg.</summary>
public interface IMirConfigSettingsIni : IDisposable
{
    bool ReadBool(string section, string key, bool defaultValue);
    int ReadInteger(string section, string key, int defaultValue);
    string ReadString(string section, string key, string defaultValue);
    void WriteBool(string section, string key, bool value);
    void WriteInteger(string section, string key, int value);
    void WriteString(string section, string key, string value);
}

/// <summary>
/// Boundaries for client globals and the file naming/configuration adapter.
    /// The original form mirrors the two Setup appearance values and then GJ
    /// settings to FrmMain at distinct points during INI loading.
/// </summary>
public interface IMirConfigSettingsHost
{
    string ConfigDirectory { get; }
    string ServerName { get; }
    string CurrentCharacterName { get; }
    string PluginUserName { get; set; }
    int MinimumPotionIntervalMilliseconds { get; }
    string SanitizeFileName(string value);
    void EnsureDirectory(string path);
    IMirConfigSettingsIni OpenIni(string path);
    void ApplyLoadedVisualSettings(int colorShowEffect, int specialColor);
    void ApplyLoadedGameJobSettings(MirConfigSettings settings);
    void ReportSaveError(string message);
}

public readonly record struct MirConfigHotkey(bool Use, ushort Key, ShiftState Shift);

/// <summary>
/// The global settings record consumed by MirConfigDlg. Its defaults mirror the
/// Delphi record initializer; settings not owned by LoadConfigFile/SaveConfigFile
/// (for example AutoUseMagicTime and runtime tick counters) are intentionally
/// left outside this persisted slice.
/// </summary>
public sealed class MirConfigSettings
{
    public const int ConfigCheckedCount = 134;
    public const int ModeCount = 5;
    public const int SuperMedicaItemCount = 9;
    public const int HotkeyCount = 16;
    public const string DefaultDuraItemName = "修复神水";

    private static readonly TConfigChecked[] DefaultTrueFlags =
    {
        TConfigChecked.ckShowHPLabel,
        TConfigChecked.ckMagicLock,
        TConfigChecked.ckAutoOrderItem,
        TConfigChecked.ckNotNeedShift,
        TConfigChecked.ckBGMusic,
        TConfigChecked.ckRepeatBGMusic,
        TConfigChecked.ckHumShootLightenLockTarget,
        TConfigChecked.ckNearHint,
        TConfigChecked.ckAutoPickUpItem,
        TConfigChecked.ckAutoDetourPath
    };

    public MirConfigSettings(int soundVolume = 100)
    {
        SoundVolume = soundVolume;
        ConfigChecked = new bool[ConfigCheckedCount];
        foreach (var flag in DefaultTrueFlags) ConfigChecked[(int)flag] = true;

        CheckHpCheckTimes = FilledUnsigned(1000);
        CheckHpUseTimes = FilledUnsigned(10000);
        CheckMpCheckTimes = FilledUnsigned(1000);
        CheckMpUseTimes = FilledUnsigned(10000);
        RenewHpTimes = Filled(1000);
        RenewMpTimes = Filled(1000);
        RenewSpecialHpTimes = new[] { 1000, 3000, 3000, 3000, 3000 };
        RenewSpecialMpTimes = new[] { 1000, 3000, 3000, 3000, 3000 };

        SuperMedicaItemNames = new[]
        {
            "太阳水", "强效太阳水", "万年雪霜", "疗伤药", "疗伤药(任务)",
            "强效万年雪霜", "强效疗伤药", "超级万年雪霜", "超级疗伤药"
        };
        SuperMedicaHpTimes = Matrix(500);
        SuperMedicaMpTimes = Matrix(500);

        CheckDuraMin = Filled(20);
        CheckDuraValue = Enumerable.Repeat(DefaultDuraItemName, ModeCount).ToArray();
        CheckDuraTime = Filled(30);
        NotRushMonsterRange = 7;
        GroupAttackCount = 3;
        Hotkeys = new MirConfigHotkey[HotkeyCount];
    }

    public bool[] ConfigChecked { get; }
    public int SoundVolume { get; set; }
    public int FilterMinimumExperience { get; set; }
    public int ColorShowEffect { get; set; } = 3;
    public int SpecialColor { get; set; } = 249;

    /// <summary>Read from Protect/MedicaMode and clamped to 0..4; source does not save it.</summary>
    public int MedicaMode { get; set; }
    public int HeroDodgeHpPercent { get; set; }

    public bool[] AutoPercentChecks { get; } = new bool[ModeCount];
    public bool[] RenewAutoPercentChecks { get; } = { false, true, true, true, true };
    public bool[] SuperMedicaPercentChecks { get; } = new bool[ModeCount];

    public bool[] CheckHpIsAuto { get; } = new bool[ModeCount];
    public int[] CheckHpPercent { get; } = new int[ModeCount];
    public int[] CheckHpValue { get; } = new int[ModeCount];
    public uint[] CheckHpCheckTimes { get; }
    public uint[] CheckHpUseTimes { get; }
    public bool[] CheckMpIsAuto { get; } = new bool[ModeCount];
    public int[] CheckMpPercent { get; } = new int[ModeCount];
    public int[] CheckMpValue { get; } = new int[ModeCount];
    public uint[] CheckMpCheckTimes { get; }
    public uint[] CheckMpUseTimes { get; }

    public bool[] RenewHpIsAuto { get; } = new bool[ModeCount];
    public int[] RenewHpPercent { get; } = { 10, 97, 97, 97, 97 };
    public int[] RenewHpTimes { get; }
    public bool[] RenewMpIsAuto { get; } = new bool[ModeCount];
    public int[] RenewMpPercent { get; } = { 10, 97, 97, 97, 97 };
    public int[] RenewMpTimes { get; }
    public bool[] RenewSpecialHpIsAuto { get; } = new bool[ModeCount];
    public int[] RenewSpecialHpPercent { get; } = { 10, 88, 88, 88, 88 };
    public int[] RenewSpecialHpTimes { get; }
    public bool[] RenewSpecialMpIsAuto { get; } = new bool[ModeCount];
    public int[] RenewSpecialMpPercent { get; } = { 10, 88, 88, 88, 88 };
    public int[] RenewSpecialMpTimes { get; }

    public bool[] UseSuperMedica { get; } = new bool[ModeCount];
    public string[] SuperMedicaItemNames { get; }
    public bool[,] SuperMedicaUse { get; } = new bool[ModeCount, SuperMedicaItemCount];
    public int[,] SuperMedicaHp { get; } = new int[ModeCount, SuperMedicaItemCount];
    public int[,] SuperMedicaHpTimes { get; }
    public int[,] SuperMedicaMp { get; } = new int[ModeCount, SuperMedicaItemCount];
    public int[,] SuperMedicaMpTimes { get; }

    public bool[] CheckDuraIsAuto { get; } = new bool[ModeCount];
    public int[] CheckDuraMin { get; }
    public string[] CheckDuraValue { get; }
    public int[] CheckDuraTime { get; }
    public MirConfigHotkey[] Hotkeys { get; }

    public int PlayAttackOption { get; set; }
    public int NoRedPoisonOption { get; set; }
    public int NoBluePoisonOption { get; set; }
    public int NoDuFuOption { get; set; }
    public int BagFullOption { get; set; }
    public int NotRushMonsterRange { get; set; }
    public int GroupAttackCount { get; set; }

    /// <summary>
    /// This legacy field is displayed and updated by a UI handler, but this
    /// Delphi LoadConfigFile/SaveConfigFile pair never persists it.
    /// </summary>
    public int AutoUseMagicTime { get; set; }

    private static int[] Filled(int value) => Enumerable.Repeat(value, ModeCount).ToArray();
    private static uint[] FilledUnsigned(uint value) => Enumerable.Repeat(value, ModeCount).ToArray();
    private static int[,] Matrix(int value)
    {
        var result = new int[ModeCount, SuperMedicaItemCount];
        for (int mode = 0; mode < ModeCount; mode++)
            for (int item = 0; item < SuperMedicaItemCount; item++) result[mode, item] = value;
        return result;
    }
}

/// <summary>
/// Configuration/INI behavior slice of Client-HGE/GameConfig/Mir/MirConfigDlg.pas.
/// Boss and GJ name lists, Notes, widgets, and game-runtime handlers are separate
/// units/slices; this controller owns only Mir's shared config INI mapping.
/// </summary>
public sealed class MirConfigSettingsController
{
    public const string ConfigFilePattern = @"Config\{0}.{1}.set";

    private static readonly string[] RenewHpKeys =
    {
        "RenewHP", "RenewHeroNormalHp", "RenewzHeroNormalHp", "RenewfHeroNormalHp", "RenewdHeroNormalHp"
    };
    private static readonly string[] RenewMpKeys =
    {
        "RenewMP", "RenewHeroNormalMp", "RenewzHeroNormalMp", "RenewfHeroNormalMp", "RenewdHeroNormalMp"
    };
    private static readonly string[] RenewSpecialHpKeys =
    {
        "RenewSpecialHP", "RenewSpecialHeroNormalHp", "RenewSpecialzHeroNormalHp", "RenewSpecialfHeroNormalHp", "RenewSpecialdHeroNormalHp"
    };
    private static readonly string[] RenewSpecialMpKeys =
    {
        "RenewSpecialMP", "RenewSpecialHeroNormalMp", "RenewSpecialzHeroNormalMp", "RenewSpecialfHeroNormalMp", "RenewSpecialdHeroNormalMp"
    };
    private static readonly string[] DurabilityKeys =
    {
        "RenewDura", "RenewHeroDura", "RenewzHeroDura", "RenewfHeroDura", "RenewdHeroDura"
    };
    private static readonly string[] SuperUseKeyFormats =
    {
        "{0}BoUse", "{0}hBoUse", "{0}zBoUse", "{0}fBoUse", "{0}dBoUse"
    };
    private static readonly string[] SuperHpKeyFormats =
    {
        "{0}Hp", "{0}HeroHp", "{0}zHeroHp", "{0}fHeroHp", "{0}dHeroHp"
    };
    private static readonly string[] SuperMpKeyFormats =
    {
        "{0}Mp", "{0}HeroMp", "{0}zHeroMp", "{0}fHeroMp", "{0}dHeroMp"
    };

    private readonly IMirConfigSettingsHost _host;
    private readonly MirConfigSettings _settings;

    public MirConfigSettingsController(IMirConfigSettingsHost host, MirConfigSettings? settings = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _settings = settings ?? new MirConfigSettings();
    }

    public MirConfigSettings Settings => _settings;

    public string GetConfigFilePath()
    {
        RefreshCharacterName();
        var fileName = string.Format(CultureInfo.InvariantCulture, "{0}.{1}.set", _host.ServerName, _host.PluginUserName);
        return Path.Combine(_host.ConfigDirectory, fileName);
    }

    public void LoadConfigFile()
    {
        _host.EnsureDirectory(_host.ConfigDirectory);
        using var ini = _host.OpenIni(GetConfigFilePath());

        _settings.SoundVolume = ini.ReadInteger("Setup", "Volume", _settings.SoundVolume);
        for (int i = 0; i < _settings.ConfigChecked.Length; i++)
            _settings.ConfigChecked[i] = ini.ReadBool("Setup", $"Checked{i}", _settings.ConfigChecked[i]);
        _settings.FilterMinimumExperience = ini.ReadInteger("Setup", "FilterMinExp", _settings.FilterMinimumExperience);
        // Both source fields are Byte in the Delphi config record. With the
        // client's range checking disabled, assigning ReadInteger narrows to
        // the low byte instead of retaining an arbitrary Int32 value.
        _settings.ColorShowEffect = unchecked((byte)ini.ReadInteger("Setup", "ColorShowEff", _settings.ColorShowEffect));
        _settings.SpecialColor = unchecked((byte)ini.ReadInteger("Setup", "SpecialColor", _settings.SpecialColor));
        _host.ApplyLoadedVisualSettings(_settings.ColorShowEffect, _settings.SpecialColor);

        // Delphi reads this value but its SaveConfigFile does not write it.
        _settings.MedicaMode = Math.Clamp(ini.ReadInteger("Protect", "MedicaMode", _settings.MedicaMode), 0, 4);
        LoadModeSettings(ini);
        LoadSuperMedicaSettings(ini);
        LoadHotkeys(ini);
        _settings.HeroDodgeHpPercent = ini.ReadInteger("Protect", "HeroDodgeHPPercent", _settings.HeroDodgeHpPercent);
        LoadGameJobSettings(ini);
        _host.ApplyLoadedGameJobSettings(_settings);
    }

    public void SaveConfigFile()
    {
        _host.EnsureDirectory(_host.ConfigDirectory);
        using var ini = _host.OpenIni(GetConfigFilePath());
        try
        {
            ini.WriteInteger("Setup", "Volume", _settings.SoundVolume);
            for (int i = 0; i < _settings.ConfigChecked.Length; i++)
            {
                // Preserve the third-party radar values: the source reads these four
                // CheckedN keys but deliberately does not overwrite them on save.
                if (i is not ((int)TConfigChecked.ckShowRadarPlayer) and
                    not ((int)TConfigChecked.ckShowRadarActor) and
                    not ((int)TConfigChecked.ckShowRadarNpc) and
                    not ((int)TConfigChecked.ckShowRadarAttackNpc))
                    ini.WriteBool("Setup", $"Checked{i}", _settings.ConfigChecked[i]);
            }
            ini.WriteInteger("Setup", "FilterMinExp", _settings.FilterMinimumExperience);
            ini.WriteInteger("Setup", "ColorShowEff", _settings.ColorShowEffect);
            ini.WriteInteger("Setup", "SpecialColor", _settings.SpecialColor);

            SaveModeSettings(ini);
            SaveSuperMedicaSettings(ini);
            SaveHotkeys(ini);
            ini.WriteInteger("Protect", "HeroDodgeHPPercent", _settings.HeroDodgeHpPercent);
            SaveGameJobSettings(ini);
        }
        catch (Exception ex)
        {
            // Delphi traps save exceptions, emits a localized heading and the message.
            _host.ReportSaveError("[Exception] TMirConfigDlg::SaveConfigFile\r\n" + ex.Message);
        }
    }

    public void SetRenewHpTime(int mode, int value) =>
        _settings.RenewHpTimes[ValidateMode(mode)] = Math.Max(_host.MinimumPotionIntervalMilliseconds, value);

    public void SetRenewMpTime(int mode, int value) =>
        _settings.RenewMpTimes[ValidateMode(mode)] = Math.Max(_host.MinimumPotionIntervalMilliseconds, value);

    public void SetRenewSpecialHpTime(int mode, int value) =>
        _settings.RenewSpecialHpTimes[ValidateMode(mode)] = Math.Max(_host.MinimumPotionIntervalMilliseconds, value);

    public void SetRenewSpecialMpTime(int mode, int value) =>
        _settings.RenewSpecialMpTimes[ValidateMode(mode)] = Math.Max(_host.MinimumPotionIntervalMilliseconds, value);

    public void SetSuperMedicaHpTime(int mode, int item, int value) =>
        _settings.SuperMedicaHpTimes[ValidateMode(mode), ValidateItem(item)] = Math.Max(_host.MinimumPotionIntervalMilliseconds, value);

    public void SetSuperMedicaMpTime(int mode, int item, int value) =>
        _settings.SuperMedicaMpTimes[ValidateMode(mode), ValidateItem(item)] = Math.Max(_host.MinimumPotionIntervalMilliseconds, value);

    public void SetDurabilityMinimum(int mode, int value) =>
        _settings.CheckDuraMin[ValidateMode(mode)] = Math.Max(1, value);

    public void SetDurabilityTime(int mode, int value) =>
        _settings.CheckDuraTime[ValidateMode(mode)] = Math.Max(2, value);

    private void LoadModeSettings(IMirConfigSettingsIni ini)
    {
        for (int mode = 0; mode < MirConfigSettings.ModeCount; mode++)
        {
            int oneBased = mode + 1;
            _settings.AutoPercentChecks[mode] = ini.ReadBool("Protect", $"AutoPercents{oneBased}Chk", _settings.AutoPercentChecks[mode]);
            _settings.RenewAutoPercentChecks[mode] = ini.ReadBool("Protect", $"RenewAutoPercents{oneBased}Chk", _settings.RenewAutoPercentChecks[mode]);
            _settings.SuperMedicaPercentChecks[mode] = ini.ReadBool("Protect", $"SuperMedicaPercents{oneBased}Chk", _settings.SuperMedicaPercentChecks[mode]);

            _settings.CheckHpIsAuto[mode] = ini.ReadBool("Protect", $"Hp{oneBased}Chk", _settings.CheckHpIsAuto[mode]);
            _settings.CheckHpPercent[mode] = ini.ReadInteger("Protect", $"Hp{oneBased}Hp", _settings.CheckHpPercent[mode]);
            _settings.CheckHpValue[mode] = ini.ReadInteger("Protect", $"Hp{oneBased}Man", _settings.CheckHpValue[mode]);
            _settings.CheckMpIsAuto[mode] = ini.ReadBool("Protect", $"Mp{oneBased}Chk", _settings.CheckMpIsAuto[mode]);
            _settings.CheckMpPercent[mode] = ini.ReadInteger("Protect", $"Mp{oneBased}Hp", _settings.CheckMpPercent[mode]);
            _settings.CheckMpValue[mode] = ini.ReadInteger("Protect", $"Mp{oneBased}Man", _settings.CheckMpValue[mode]);

            string hp = RenewHpKeys[mode];
            string mp = RenewMpKeys[mode];
            string specialHp = RenewSpecialHpKeys[mode];
            string specialMp = RenewSpecialMpKeys[mode];
            string durability = DurabilityKeys[mode];

            _settings.RenewHpIsAuto[mode] = ini.ReadBool("Protect", hp + "IsAuto", _settings.RenewHpIsAuto[mode]);
            _settings.RenewHpTimes[mode] = Math.Max(_host.MinimumPotionIntervalMilliseconds,
                ini.ReadInteger("Protect", hp + "Time", _settings.RenewHpTimes[mode]));
            _settings.RenewHpPercent[mode] = ini.ReadInteger("Protect", hp + "Percent", _settings.RenewHpPercent[mode]);

            _settings.RenewSpecialHpIsAuto[mode] = ini.ReadBool("Protect", specialHp + "IsAuto", _settings.RenewSpecialHpIsAuto[mode]);
            _settings.RenewSpecialHpTimes[mode] = Math.Max(_host.MinimumPotionIntervalMilliseconds,
                ini.ReadInteger("Protect", specialHp + "Time", _settings.RenewSpecialHpTimes[mode]));
            _settings.RenewSpecialHpPercent[mode] = ini.ReadInteger("Protect", specialHp + "Percent", _settings.RenewSpecialHpPercent[mode]);

            _settings.RenewMpIsAuto[mode] = ini.ReadBool("Protect", mp + "IsAuto", _settings.RenewMpIsAuto[mode]);
            _settings.RenewMpTimes[mode] = Math.Max(_host.MinimumPotionIntervalMilliseconds,
                ini.ReadInteger("Protect", mp + "Time", _settings.RenewMpTimes[mode]));
            _settings.RenewMpPercent[mode] = ini.ReadInteger("Protect", mp + "Percent", _settings.RenewMpPercent[mode]);

            _settings.RenewSpecialMpIsAuto[mode] = ini.ReadBool("Protect", specialMp + "IsAuto", _settings.RenewSpecialMpIsAuto[mode]);
            _settings.RenewSpecialMpTimes[mode] = Math.Max(_host.MinimumPotionIntervalMilliseconds,
                ini.ReadInteger("Protect", specialMp + "Time", _settings.RenewSpecialMpTimes[mode]));
            _settings.RenewSpecialMpPercent[mode] = ini.ReadInteger("Protect", specialMp + "Percent", _settings.RenewSpecialMpPercent[mode]);

            _settings.CheckDuraIsAuto[mode] = ini.ReadBool("Protect", $"Dura{oneBased}Chk", _settings.CheckDuraIsAuto[mode]);
            _settings.CheckDuraMin[mode] = Math.Max(1, ini.ReadInteger("Protect", durability + "Min", _settings.CheckDuraMin[mode]));
            _settings.CheckDuraValue[mode] = ini.ReadString("Protect", durability + "ItemName", _settings.CheckDuraValue[mode]);
            if (string.IsNullOrWhiteSpace(_settings.CheckDuraValue[mode])) _settings.CheckDuraValue[mode] = MirConfigSettings.DefaultDuraItemName;
            _settings.CheckDuraTime[mode] = Math.Max(2, ini.ReadInteger("Protect", durability + "Time", _settings.CheckDuraTime[mode]));

            string useKey = ModeUseSuperMedicaKey(mode);
            _settings.UseSuperMedica[mode] = ini.ReadBool("Protect", useKey, _settings.UseSuperMedica[mode]);
        }
    }

    private void SaveModeSettings(IMirConfigSettingsIni ini)
    {
        for (int mode = 0; mode < MirConfigSettings.ModeCount; mode++)
        {
            int oneBased = mode + 1;
            ini.WriteBool("Protect", $"AutoPercents{oneBased}Chk", _settings.AutoPercentChecks[mode]);
            ini.WriteBool("Protect", $"RenewAutoPercents{oneBased}Chk", _settings.RenewAutoPercentChecks[mode]);
            ini.WriteBool("Protect", $"SuperMedicaPercents{oneBased}Chk", _settings.SuperMedicaPercentChecks[mode]);
            ini.WriteBool("Protect", $"Hp{oneBased}Chk", _settings.CheckHpIsAuto[mode]);
            ini.WriteInteger("Protect", $"Hp{oneBased}Hp", _settings.CheckHpPercent[mode]);
            ini.WriteInteger("Protect", $"Hp{oneBased}Man", _settings.CheckHpValue[mode]);
            ini.WriteBool("Protect", $"Mp{oneBased}Chk", _settings.CheckMpIsAuto[mode]);
            ini.WriteInteger("Protect", $"Mp{oneBased}Hp", _settings.CheckMpPercent[mode]);
            ini.WriteInteger("Protect", $"Mp{oneBased}Man", _settings.CheckMpValue[mode]);

            string hp = RenewHpKeys[mode];
            string mp = RenewMpKeys[mode];
            string specialHp = RenewSpecialHpKeys[mode];
            string specialMp = RenewSpecialMpKeys[mode];
            string durability = DurabilityKeys[mode];
            string[] keys = { hp, specialHp, mp, specialMp };
            bool[] auto = { _settings.RenewHpIsAuto[mode], _settings.RenewSpecialHpIsAuto[mode], _settings.RenewMpIsAuto[mode], _settings.RenewSpecialMpIsAuto[mode] };
            int[] times = { _settings.RenewHpTimes[mode], _settings.RenewSpecialHpTimes[mode], _settings.RenewMpTimes[mode], _settings.RenewSpecialMpTimes[mode] };
            int[] percents = { _settings.RenewHpPercent[mode], _settings.RenewSpecialHpPercent[mode], _settings.RenewMpPercent[mode], _settings.RenewSpecialMpPercent[mode] };
            for (int i = 0; i < keys.Length; i++)
            {
                ini.WriteBool("Protect", keys[i] + "IsAuto", auto[i]);
                ini.WriteInteger("Protect", keys[i] + "Time", times[i]);
                ini.WriteInteger("Protect", keys[i] + "Percent", percents[i]);
            }
            ini.WriteBool("Protect", $"Dura{oneBased}Chk", _settings.CheckDuraIsAuto[mode]);
            ini.WriteInteger("Protect", durability + "Min", _settings.CheckDuraMin[mode]);
            ini.WriteString("Protect", durability + "ItemName", _settings.CheckDuraValue[mode]);
            ini.WriteInteger("Protect", durability + "Time", _settings.CheckDuraTime[mode]);

            string useKey = ModeUseSuperMedicaKey(mode);
            ini.WriteBool("Protect", useKey, _settings.UseSuperMedica[mode]);
        }
    }

    private void LoadSuperMedicaSettings(IMirConfigSettingsIni ini)
    {
        for (int item = 0; item < MirConfigSettings.SuperMedicaItemCount; item++)
        {
            string itemName = _settings.SuperMedicaItemNames[item];
            for (int mode = 0; mode < MirConfigSettings.ModeCount; mode++)
            {
                GetSuperItemKeys(mode, out string useFormat, out string hpFormat, out string hpTimeFormat, out string mpFormat, out string mpTimeFormat);
                _settings.SuperMedicaUse[mode, item] = ini.ReadBool("Protect", string.Format(CultureInfo.InvariantCulture, useFormat, itemName), _settings.SuperMedicaUse[mode, item]);
                _settings.SuperMedicaHp[mode, item] = ini.ReadInteger("Protect", string.Format(CultureInfo.InvariantCulture, hpFormat, itemName), _settings.SuperMedicaHp[mode, item]);
                _settings.SuperMedicaHpTimes[mode, item] = Math.Max(_host.MinimumPotionIntervalMilliseconds,
                    ini.ReadInteger("Protect", string.Format(CultureInfo.InvariantCulture, hpTimeFormat, itemName), _settings.SuperMedicaHpTimes[mode, item]));
                _settings.SuperMedicaMp[mode, item] = ini.ReadInteger("Protect", string.Format(CultureInfo.InvariantCulture, mpFormat, itemName), _settings.SuperMedicaMp[mode, item]);
                _settings.SuperMedicaMpTimes[mode, item] = Math.Max(_host.MinimumPotionIntervalMilliseconds,
                    ini.ReadInteger("Protect", string.Format(CultureInfo.InvariantCulture, mpTimeFormat, itemName), _settings.SuperMedicaMpTimes[mode, item]));
            }
        }
    }

    private void SaveSuperMedicaSettings(IMirConfigSettingsIni ini)
    {
        for (int item = 0; item < MirConfigSettings.SuperMedicaItemCount; item++)
        {
            string itemName = _settings.SuperMedicaItemNames[item];
            for (int mode = 0; mode < MirConfigSettings.ModeCount; mode++)
            {
                GetSuperItemKeys(mode, out string useFormat, out string hpFormat, out string hpTimeFormat, out string mpFormat, out string mpTimeFormat);
                ini.WriteBool("Protect", string.Format(CultureInfo.InvariantCulture, useFormat, itemName), _settings.SuperMedicaUse[mode, item]);
                ini.WriteInteger("Protect", string.Format(CultureInfo.InvariantCulture, hpFormat, itemName), _settings.SuperMedicaHp[mode, item]);
                ini.WriteInteger("Protect", string.Format(CultureInfo.InvariantCulture, hpTimeFormat, itemName), _settings.SuperMedicaHpTimes[mode, item]);
                ini.WriteInteger("Protect", string.Format(CultureInfo.InvariantCulture, mpFormat, itemName), _settings.SuperMedicaMp[mode, item]);
                ini.WriteInteger("Protect", string.Format(CultureInfo.InvariantCulture, mpTimeFormat, itemName), _settings.SuperMedicaMpTimes[mode, item]);
            }
        }
    }

    private void LoadHotkeys(IMirConfigSettingsIni ini)
    {
        for (int i = 0; i < _settings.Hotkeys.Length; i++)
        {
            var current = _settings.Hotkeys[i];
            bool use = ini.ReadBool("Hotkey", "Use" + i.ToString(CultureInfo.InvariantCulture), current.Use);
            int key = ini.ReadInteger("Hotkey", "Key" + i.ToString(CultureInfo.InvariantCulture), current.Key);
            // Source declares nShift without initialization, then uses it as the
            // missing-key fallback. We use the current setting as a deterministic fallback.
            int shift = ini.ReadInteger("Hotkey", "Shift" + i.ToString(CultureInfo.InvariantCulture), (int)current.Shift);
            _settings.Hotkeys[i] = new MirConfigHotkey(use, unchecked((ushort)key), unchecked((ShiftState)shift));
        }
    }

    private void SaveHotkeys(IMirConfigSettingsIni ini)
    {
        for (int i = 0; i < _settings.Hotkeys.Length; i++)
        {
            var hotkey = _settings.Hotkeys[i];
            string suffix = i.ToString(CultureInfo.InvariantCulture);
            ini.WriteBool("Hotkey", "Use" + suffix, hotkey.Use);
            ini.WriteInteger("Hotkey", "Key" + suffix, hotkey.Key);
            ini.WriteInteger("Hotkey", "Shift" + suffix, (int)hotkey.Shift);
        }
    }

    private void LoadGameJobSettings(IMirConfigSettingsIni ini)
    {
        _settings.PlayAttackOption = ini.ReadInteger("GJ", "GJPlayAttackOption", _settings.PlayAttackOption);
        _settings.NoRedPoisonOption = ini.ReadInteger("GJ", "GJNoRedPoisonOption", _settings.NoRedPoisonOption);
        _settings.NoBluePoisonOption = ini.ReadInteger("GJ", "GJNoBluePoisonOption", _settings.NoBluePoisonOption);
        _settings.NoDuFuOption = ini.ReadInteger("GJ", "GJNoDuFuOption", _settings.NoDuFuOption);
        _settings.BagFullOption = ini.ReadInteger("GJ", "GJBagFullOption", _settings.BagFullOption);
        _settings.NotRushMonsterRange = ini.ReadInteger("GJ", "GJNotRushMonRange", _settings.NotRushMonsterRange);
        _settings.GroupAttackCount = ini.ReadInteger("GJ", "GJGroupAttackCount", _settings.GroupAttackCount);
    }

    private void SaveGameJobSettings(IMirConfigSettingsIni ini)
    {
        ini.WriteInteger("GJ", "GJPlayAttackOption", _settings.PlayAttackOption);
        ini.WriteInteger("GJ", "GJNoRedPoisonOption", _settings.NoRedPoisonOption);
        ini.WriteInteger("GJ", "GJNoBluePoisonOption", _settings.NoBluePoisonOption);
        ini.WriteInteger("GJ", "GJNoDuFuOption", _settings.NoDuFuOption);
        ini.WriteInteger("GJ", "GJBagFullOption", _settings.BagFullOption);
        ini.WriteInteger("GJ", "GJNotRushMonRange", _settings.NotRushMonsterRange);
        ini.WriteInteger("GJ", "GJGroupAttackCount", _settings.GroupAttackCount);
    }

    private static void GetSuperItemKeys(int mode, out string use, out string hp, out string hpTime, out string mp, out string mpTime)
    {
        // These format strings mirror Delphi's Format patterns after mapping
        // the legacy `%s` placeholder to .NET's `{0}` placeholder.
        use = SuperUseKeyFormats[mode];
        hp = SuperHpKeyFormats[mode];
        hpTime = hp + "Time";
        mp = SuperMpKeyFormats[mode];
        mpTime = mp + "Time";
    }

    private static string ModeUseSuperMedicaKey(int mode) => mode switch
    {
        0 => "BoUseSuperMedica",
        1 => "hBoUseSuperMedica",
        2 => "zBoUseSuperMedica",
        3 => "fBoUseSuperMedica",
        4 => "dBoUseSuperMedica",
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };

    private void RefreshCharacterName()
    {
        if (!string.IsNullOrEmpty(_host.CurrentCharacterName))
            _host.PluginUserName = _host.SanitizeFileName(_host.CurrentCharacterName);
    }

    private static int ValidateMode(int mode) =>
        mode is >= 0 and < MirConfigSettings.ModeCount ? mode : throw new ArgumentOutOfRangeException(nameof(mode));

    private static int ValidateItem(int item) =>
        item is >= 0 and < MirConfigSettings.SuperMedicaItemCount ? item : throw new ArgumentOutOfRangeException(nameof(item));
}
