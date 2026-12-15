using System.Globalization;
using System.IO;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.Common;

namespace GameOfGeeM2.CSharp.ClientHge.GameConfig.Mirs;

public interface IMirsIniStore : IDisposable
{
    bool ReadBool(string section, string key, bool defaultValue);
    int ReadInteger(string section, string key, int defaultValue);
    void WriteBool(string section, string key, bool value);
    void WriteInteger(string section, string key, int value);
}

/// <summary>Relevant client-side options copied from the packed M2 TClientConfig record.</summary>
public sealed class MirsClientConfigData
{
    public bool BoNotCanUseClientConfig { get; init; }
    public bool[] ClientConfigTabSheetVisibles { get; init; } = new bool[8];
    public string[] UseSuperMedicaItemNames { get; init; } = new string[9];
    public Dictionary<TConfigChecked, bool> VisibleOptions { get; init; } = new();
}

/// <summary>
/// Runtime services needed by this settings-dialog slice. The original plugin UI comes from a
/// binary GUI stream; item storage, game globals, and automation are supplied by the client host.
/// </summary>
public interface IMirsConfigHost
{
    string ApplicationDirectory { get; }
    string ServerName { get; }
    string CharacterName { get; }
    string? CurrentCharacterName { get; }
    bool SoundEnabled { get; set; }
    bool WindowVisible { get; set; }
    uint TickCount { get; }
    IMirsIniStore OpenIni(string path);
    void InitializeUi(nint handle, byte screenMode, ClientGameVersion clientVersion, bool windowMode);
    void LoadHelpFile();
    void RefreshConfiguration(IReadOnlyDictionary<TConfigChecked, bool> flags, MirsSettings settings);
    void ApplyBackgroundAudio(bool backgroundMusic, bool repeatBackgroundMusic);
    void SendPluginConfig(int index);
    void LoadItemFile();
    void SaveItemFile();
    void BackupItemFile();
    IList<TShowItem> ShowItems { get; }
    IReadOnlyList<TShowItem> GetDefaultItems(TItemType itemType);
    bool ConfirmRestoreItemDefaults();
    void ShowItemHint(string itemName, int x, int y);
    void ShowSoundConfigHint();
    void ApplyClientConfig(MirsClientConfigData config, bool showHeroControls, IReadOnlyList<int> visibleTabIndexes);
    void RunAutoItemCycle();
    void LogError(string message);
}

/// <summary>
/// Mutable settings state formerly held by MirsConfigDlg's unit global TConfig record.
/// </summary>
public sealed class MirsSettings
{
    public int FilterMinExp { get; set; }
    public int AutoUseMagicTime { get; set; }
    public uint AutoUseMagicTick { get; set; }
    public int MedicaMode { get; set; }
    public bool[] CheckHpIsAutos { get; } = new bool[5];
    public int[] CheckHpPercents { get; } = new int[5];
    public int[] CheckHpValues { get; } = new int[5];
    public bool[] CheckMpIsAutos { get; } = new bool[5];
    public int[] CheckMpPercents { get; } = new int[5];
    public int[] CheckMpValues { get; } = new int[5];
    public bool[] RenewHpIsAutos { get; } = new bool[5];
    public int[] RenewHpPercents { get; } = Enumerable.Repeat(10, 5).ToArray();
    public int[] RenewHpTimes { get; } = Enumerable.Repeat(1000, 5).ToArray();
    public bool[] RenewSpecialHpIsAutos { get; } = new bool[5];
    public int[] RenewSpecialHpPercents { get; } = Enumerable.Repeat(10, 5).ToArray();
    public int[] RenewSpecialHpTimes { get; } = Enumerable.Repeat(1000, 5).ToArray();
    public bool[] RenewMpIsAutos { get; } = new bool[5];
    public int[] RenewMpPercents { get; } = Enumerable.Repeat(10, 5).ToArray();
    public int[] RenewMpTimes { get; } = new int[5];
    public bool[] RenewSpecialMpIsAutos { get; } = new bool[5];
    public int[] RenewSpecialMpPercents { get; } = Enumerable.Repeat(10, 5).ToArray();
    public int[] RenewSpecialMpTimes { get; } = Enumerable.Repeat(1000, 5).ToArray();
    public bool[] UseSuperMedicas { get; } = new bool[5];
    public string[] SuperMedicaItemNames { get; } =
    ["太阳水", "强效太阳水", "万年雪霜", "疗伤药", "疗伤药(任务)", "强效万年雪霜", "强效疗伤药", "超级万年雪霜", "超级疗伤药"];
    public bool[,] SuperMedicaUses { get; } = new bool[5, 9];
    public int[,] SuperMedicaHps { get; } = new int[5, 9];
    public int[,] SuperMedicaHpTimes { get; } = new int[5, 9];
    public int[,] SuperMedicaMps { get; } = new int[5, 9];
    public int[,] SuperMedicaMpTimes { get; } = new int[5, 9];

    public MirsSettings()
    {
        for (int mode = 0; mode < 5; mode++)
        for (int item = 0; item < 9; item++)
        {
            SuperMedicaHpTimes[mode, item] = 500;
            SuperMedicaMpTimes[mode, item] = 500;
        }
    }
}

/// <summary>
/// First-pass behavior port for the Mirs client settings dialog. This unit has no DFM: the Delphi
/// host deserializes a packed GUI stream. This class preserves the settings lifecycle, checkbox
/// state, INI contract and item-filter behavior; full HGE drawing and automatic potion/skill
/// execution remain host/runtime responsibilities.
/// </summary>
public sealed class MirsConfigDlg : IDisposable
{
    private static readonly TConfigChecked[] DefaultTrueFlags =
    [
        TConfigChecked.ckShowHPLabel, TConfigChecked.ckShowUserName, TConfigChecked.ckMagicLock,
        TConfigChecked.ckAutoOrderItem, TConfigChecked.ckNotNeedShift, TConfigChecked.ckAutoPickUpItem,
        TConfigChecked.ckBGMusic, TConfigChecked.ckRepeatBGMusic, TConfigChecked.ckHumShootLightenLockTarget
    ];

    private static readonly string[][] ModeKeys =
    [
        ["BoUseSuperMedica", "RenewHPIsAuto", "RenewHPTime", "RenewHPPercent", "RenewSpecialHPIsAuto", "RenewSpecialHPTime", "RenewSpecialHPPercent", "RenewMPIsAuto", "RenewMPTime", "RenewMPPercent", "RenewSpecialMPIsAuto", "RenewSpecialMPTime", "RenewSpecialMPPercent"],
        ["hBoUseSuperMedica", "RenewHeroNormalHpIsAuto", "RenewHeroNormalHpTime", "RenewHeroNormalHpPercent", "RenewSpecialHeroNormalHpIsAuto", "RenewSpecialHeroNormalHpTime", "RenewSpecialHeroNormalHpPercent", "RenewHeroNormalMpIsAuto", "RenewHeroNormalMpTime", "RenewHeroNormalMpPercent", "RenewSpecialHeroNormalMpIsAuto", "RenewSpecialHeroNormalMpTime", "RenewSpecialHeroNormalMpPercent"],
        ["zBoUseSuperMedica", "RenewzHeroNormalHpIsAuto", "RenewzHeroNormalHpTime", "RenewzHeroNormalHpPercent", "RenewSpecialzHeroNormalHpIsAuto", "RenewSpecialzHeroNormalHpTime", "RenewSpecialzHeroNormalHpPercent", "RenewzHeroNormalMpIsAuto", "RenewzHeroNormalMpTime", "RenewzHeroNormalMpPercent", "RenewSpecialzHeroNormalMpIsAuto", "RenewSpecialzHeroNormalMpTime", "RenewSpecialzHeroNormalMpPercent"],
        ["fBoUseSuperMedica", "RenewfHeroNormalHpIsAuto", "RenewfHeroNormalHpTime", "RenewfHeroNormalHpPercent", "RenewSpecialfHeroNormalHpIsAuto", "RenewSpecialfHeroNormalHpTime", "RenewSpecialfHeroNormalHpPercent", "RenewfHeroNormalMpIsAuto", "RenewfHeroNormalMpTime", "RenewfHeroNormalMpPercent", "RenewSpecialfHeroNormalMpIsAuto", "RenewSpecialfHeroNormalMpTime", "RenewSpecialfHeroNormalMpPercent"],
        ["dBoUseSuperMedica", "RenewdHeroNormalHpIsAuto", "RenewdHeroNormalHpTime", "RenewdHeroNormalHpPercent", "RenewSpecialdHeroNormalHpIsAuto", "RenewSpecialdHeroNormalHpTime", "RenewSpecialdHeroNormalHpPercent", "RenewdHeroNormalMpIsAuto", "RenewdHeroNormalMpTime", "RenewdHeroNormalMpPercent", "RenewSpecialdHeroNormalMpIsAuto", "RenewSpecialdHeroNormalMpTime", "RenewSpecialdHeroNormalMpPercent"]
    ];

    private static readonly string[][] SuperItemKeySuffixes =
    [
        ["BoUse", "Hp", "HpTime", "Mp", "MpTime"],
        ["hBoUse", "HeroHp", "HeroHpTime", "HeroMp", "HeroMpTime"],
        ["zBoUse", "zHeroHp", "zHeroHpTime", "zHeroMp", "zHeroMpTime"],
        ["fBoUse", "fHeroHp", "fHeroHpTime", "fHeroMp", "fHeroMpTime"],
        ["dBoUse", "dHeroHp", "dHeroHpTime", "dHeroMp", "dHeroMpTime"]
    ];

    private readonly IMirsConfigHost _host;
    private readonly Dictionary<TConfigChecked, bool> _flags = Enum.GetValues<TConfigChecked>().ToDictionary(x => x, _ => false);
    private MirsClientConfigData _clientConfig = new();
    private bool _loadControl;
    private bool _loadConfig;
    private bool _disposed;
    private bool _enabled;
    private bool _protectEnabled = true;
    private uint _protectEnabledTick;
    private bool _initialized;
    private string _serverName = string.Empty;
    private string _userName = string.Empty;
    private ClientGameVersion _clientVersion = ClientGameVersion.CvHero;

    public MirsConfigDlg(IMirsConfigHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Settings = new MirsSettings();
        foreach (TConfigChecked flag in DefaultTrueFlags) _flags[flag] = true;
        _protectEnabledTick = _host.TickCount;
    }

    public MirsSettings Settings { get; }
    public bool Enabled { get => _enabled; set { _enabled = value; if (!value) _loadConfig = false; } }
    public bool Visible { get => _host.WindowVisible; set => _host.WindowVisible = value; }
    public bool ProtectEnabled { get => _protectEnabled; set => _protectEnabled = value; }
    public uint ProtectEnabledTick => _protectEnabledTick;
    public bool IsInitialized => _initialized;
    public bool IsLoaded => _loadConfig;
    public ClientGameVersion ClientVersion => _clientVersion;
    public IReadOnlyDictionary<TConfigChecked, bool> ConfigFlags => _flags;
    public IReadOnlyList<TShowItem> VisibleItems { get; private set; } = Array.Empty<TShowItem>();
    public TItemType SelectedItemType { get; private set; } = TItemType.i_All;
    public string SearchText { get; private set; } = string.Empty;

    public static string SanitizeUserName(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value.Replace('/', '{').Replace('\\', '}').Replace(':', ';').Replace('*', '@')
            .Replace('?', '!').Replace('"', '~').Replace('<', '(').Replace('>', ')').Replace('|', '-');
    }

    public void Initialize(nint handle, byte screenMode, ClientGameVersion clientVersion, bool windowMode)
    {
        ThrowIfDisposed();
        _clientVersion = clientVersion;
        _host.InitializeUi(handle, screenMode, clientVersion, windowMode);
        _host.LoadHelpFile();
        _loadControl = true;
        _initialized = true;
    }

    public void Logon(string serverName) => _serverName = serverName ?? string.Empty;

    public void LoadConfig(string characterName)
    {
        ThrowIfDisposed();
        _userName = SanitizeUserName(characterName ?? string.Empty);
        if (_loadControl && !_loadConfig)
        {
            _loadConfig = true;
            _host.LoadItemFile();
            LoadConfigFile();
            RefConfig();
            _host.SendPluginConfig(0);
            RefreshItemList(TItemType.i_All, string.Empty);
            _enabled = true;
        }
    }

    public void Close()
    {
        _enabled = false;
        Visible = false;
        _host.BackupItemFile();
    }

    public void Logout()
    {
        _loadConfig = false;
        _enabled = false;
        SaveConfigFile();
    }

    public void FinalizeDialog() { }

    public void SetProtectEnabled(bool value)
    {
        _protectEnabled = value;
        if (value) _protectEnabledTick = _host.TickCount;
    }

    public void SetSoundEnabled(bool value)
    {
        _host.SoundEnabled = value;
        _host.ShowSoundConfigHint();
    }

    public void SetUseSuperMedicaEnabled(bool value)
    {
        _flags[TConfigChecked.ckUseSuperMedica] = value;
        Settings.UseSuperMedicas[Settings.MedicaMode] = value;
        RefConfig();
    }

    public void SetConfigChecked(TConfigChecked index, bool value)
    {
        if (_flags[index] == value) return;
        _flags[index] = value;
        RefConfig();
        if (index is TConfigChecked.ckHeroAutoShield or TConfigChecked.ckAssistantHeroAutoShield)
            _host.SendPluginConfig(0);
    }

    /// <summary>Checkbox event path: source ignores the click when the server disables client options.</summary>
    public bool HandleClientCheckboxClick(TConfigChecked index, bool value)
    {
        if (_clientConfig.BoNotCanUseClientConfig) return false;
        SetConfigChecked(index, value);
        return true;
    }

    public void RefConfig()
    {
        _host.ApplyBackgroundAudio(_flags[TConfigChecked.ckBGMusic], _flags[TConfigChecked.ckRepeatBGMusic]);
        _host.RefreshConfiguration(new Dictionary<TConfigChecked, bool>(_flags), Settings);
    }

    public void LoadClientConfig(MirsClientConfigData clientConfig)
    {
        _clientConfig = clientConfig ?? throw new ArgumentNullException(nameof(clientConfig));
        for (int i = 0; i < Math.Min(Settings.SuperMedicaItemNames.Length, clientConfig.UseSuperMedicaItemNames.Length); i++)
            Settings.SuperMedicaItemNames[i] = clientConfig.UseSuperMedicaItemNames[i] ?? string.Empty;
        int tabCount = Math.Min(8, clientConfig.ClientConfigTabSheetVisibles.Length);
        var tabs = Enumerable.Range(0, tabCount).Where(i => clientConfig.ClientConfigTabSheetVisibles[i]).ToArray();
        bool showHero = _clientVersion >= ClientGameVersion.CvHero;
        _host.ApplyClientConfig(clientConfig, showHero, tabs);
    }

    public bool CanFilterExp(uint exp) => _flags[TConfigChecked.ckFilterExp] && exp < unchecked((uint)Settings.FilterMinExp);

    /// <summary>Changes the active potion configuration mode shown in the protection page.</summary>
    public bool SelectMedicaMode(int mode)
    {
        if ((uint)mode >= 5 || (_clientVersion < ClientGameVersion.CvHero && mode != 0))
            return false;
        Settings.MedicaMode = mode;
        RefConfig();
        return true;
    }

    public TShowItem? GetShowItem(string itemName) => FindItem(itemName);
    public bool FindShowItem(string itemName) => FindItem(itemName)?.boShowName ?? false;
    public bool FindHintItem(string itemName) => FindItem(itemName)?.boHintMsg ?? false;
    public bool FindPickItem(string itemName) => FindItem(itemName)?.boPickup ?? false;
    public void HintItem(string itemName, int x, int y) => _host.ShowItemHint(itemName, x, y);

    public IReadOnlyList<TShowItem> RefreshItemList(TItemType itemType, string searchText)
    {
        SelectedItemType = itemType;
        SearchText = searchText ?? string.Empty;
        IEnumerable<TShowItem> items = _host.ShowItems;
        if (itemType != TItemType.i_All) items = items.Where(item => item.ItemType == itemType);
        if (SearchText.Length != 0)
        {
            var compare = CultureInfo.CurrentCulture.CompareInfo;
            items = items.Where(item => compare.IndexOf(SearchText, item.sItemName, CompareOptions.IgnoreCase) >= 0 ||
                                        compare.IndexOf(item.sItemName, SearchText, CompareOptions.IgnoreCase) >= 0);
        }
        VisibleItems = items.ToArray();
        return VisibleItems;
    }

    public bool SetItemFlag(TShowItem item, int column, bool value)
    {
        ArgumentNullException.ThrowIfNull(item);
        bool changed = true;
        switch (column)
        {
            case 0: changed = false; break;
            case 1: item.boHintMsg = value; break;
            case 2: item.boPickup = value; break;
            case 3: item.boShowName = value; break;
            default: changed = false; break;
        }
        // The Delphi click handler saves the item database after its column switch,
        // including the item-name column where no item flag changes.
        _host.SaveItemFile();
        return changed;
    }

    public IReadOnlyList<TShowItem> RestoreItemDefaults(TItemType itemType)
    {
        if (!_host.ConfirmRestoreItemDefaults()) return VisibleItems;
        _host.BackupItemFile();
        VisibleItems = _host.GetDefaultItems(itemType).ToArray();
        _host.SaveItemFile();
        return VisibleItems;
    }

    public string GetConfigFilePath()
    {
        string? currentName = _host.CurrentCharacterName;
        if (!string.IsNullOrEmpty(currentName)) _userName = SanitizeUserName(currentName);
        return Path.Combine(_host.ApplicationDirectory, "Config", $"{_serverName}.{_userName}.set");
    }

    public void LoadConfigFile()
    {
        using IMirsIniStore ini = _host.OpenIni(GetConfigFilePath());
        _host.SoundEnabled = ini.ReadBool("Setup", "Sound", _host.SoundEnabled);
        foreach (TConfigChecked flag in Enum.GetValues<TConfigChecked>())
            _flags[flag] = ini.ReadBool("Setup", $"Checked{(byte)flag}", _flags[flag]);
        _flags[TConfigChecked.ckShowRadarActor] = true;
        _flags[TConfigChecked.ckShowRadarNpc] = true;
        _flags[TConfigChecked.ckShowRadarAttackNpc] = true;
        _flags[TConfigChecked.ckShowNpcHPLabel] = true;

        Settings.MedicaMode = Math.Clamp(ini.ReadInteger("Protect", "MedicaMode", Settings.MedicaMode), 0, 4);
        for (int mode = 0; mode < 5; mode++)
        {
            int user = mode + 1;
            Settings.CheckHpIsAutos[mode] = ini.ReadBool("Protect", $"Hp{user}Chk", Settings.CheckHpIsAutos[mode]);
            Settings.CheckHpPercents[mode] = ini.ReadInteger("Protect", $"Hp{user}Hp", Settings.CheckHpPercents[mode]);
            Settings.CheckHpValues[mode] = ini.ReadInteger("Protect", $"Hp{user}Man", Settings.CheckHpValues[mode]);
            Settings.CheckMpIsAutos[mode] = ini.ReadBool("Protect", $"Mp{user}Chk", Settings.CheckMpIsAutos[mode]);
            Settings.CheckMpPercents[mode] = ini.ReadInteger("Protect", $"Mp{user}Hp", Settings.CheckMpPercents[mode]);
            Settings.CheckMpValues[mode] = ini.ReadInteger("Protect", $"Mp{user}Man", Settings.CheckMpValues[mode]);

            string[] keys = ModeKeys[mode];
            Settings.UseSuperMedicas[mode] = ini.ReadBool("Protect", keys[0], Settings.UseSuperMedicas[mode]);
            Settings.RenewHpIsAutos[mode] = ini.ReadBool("Protect", keys[1], Settings.RenewHpIsAutos[mode]);
            Settings.RenewHpTimes[mode] = ini.ReadInteger("Protect", keys[2], Settings.RenewHpTimes[mode]);
            Settings.RenewHpPercents[mode] = ini.ReadInteger("Protect", keys[3], Settings.RenewHpPercents[mode]);
            Settings.RenewSpecialHpIsAutos[mode] = ini.ReadBool("Protect", keys[4], Settings.RenewSpecialHpIsAutos[mode]);
            Settings.RenewSpecialHpTimes[mode] = ini.ReadInteger("Protect", keys[5], Settings.RenewSpecialHpTimes[mode]);
            Settings.RenewSpecialHpPercents[mode] = ini.ReadInteger("Protect", keys[6], Settings.RenewSpecialHpPercents[mode]);
            Settings.RenewMpIsAutos[mode] = ini.ReadBool("Protect", keys[7], Settings.RenewMpIsAutos[mode]);
            Settings.RenewMpTimes[mode] = ini.ReadInteger("Protect", keys[8], Settings.RenewMpTimes[mode]);
            Settings.RenewMpPercents[mode] = ini.ReadInteger("Protect", keys[9], Settings.RenewMpPercents[mode]);
            Settings.RenewSpecialMpIsAutos[mode] = ini.ReadBool("Protect", keys[10], Settings.RenewSpecialMpIsAutos[mode]);
            Settings.RenewSpecialMpTimes[mode] = ini.ReadInteger("Protect", keys[11], Settings.RenewSpecialMpTimes[mode]);
            Settings.RenewSpecialMpPercents[mode] = ini.ReadInteger("Protect", keys[12], Settings.RenewSpecialMpPercents[mode]);

            for (int item = 0; item < 9; item++)
            {
                string prefix = Settings.SuperMedicaItemNames[item];
                string[] suffix = SuperItemKeySuffixes[mode];
                Settings.SuperMedicaUses[mode, item] = ini.ReadBool("Protect", prefix + suffix[0], Settings.SuperMedicaUses[mode, item]);
                Settings.SuperMedicaHps[mode, item] = ini.ReadInteger("Protect", prefix + suffix[1], Settings.SuperMedicaHps[mode, item]);
                Settings.SuperMedicaHpTimes[mode, item] = ini.ReadInteger("Protect", prefix + suffix[2], Settings.SuperMedicaHpTimes[mode, item]);
                Settings.SuperMedicaMps[mode, item] = ini.ReadInteger("Protect", prefix + suffix[3], Settings.SuperMedicaMps[mode, item]);
                Settings.SuperMedicaMpTimes[mode, item] = ini.ReadInteger("Protect", prefix + suffix[4], Settings.SuperMedicaMpTimes[mode, item]);
            }
        }
    }

    public void SaveConfigFile()
    {
        try
        {
            using IMirsIniStore ini = _host.OpenIni(GetConfigFilePath());
            ini.WriteBool("Setup", "Sound", _host.SoundEnabled);
            foreach (TConfigChecked flag in Enum.GetValues<TConfigChecked>())
                ini.WriteBool("Setup", $"Checked{(byte)flag}", _flags[flag]);
            for (int mode = 0; mode < 5; mode++)
            {
                int user = mode + 1;
                ini.WriteBool("Protect", $"Hp{user}Chk", Settings.CheckHpIsAutos[mode]);
                ini.WriteInteger("Protect", $"Hp{user}Hp", Settings.CheckHpPercents[mode]);
                ini.WriteInteger("Protect", $"Hp{user}Man", Settings.CheckHpValues[mode]);
                ini.WriteBool("Protect", $"Mp{user}Chk", Settings.CheckMpIsAutos[mode]);
                ini.WriteInteger("Protect", $"Mp{user}Hp", Settings.CheckMpPercents[mode]);
                ini.WriteInteger("Protect", $"Mp{user}Man", Settings.CheckMpValues[mode]);
                string[] keys = ModeKeys[mode];
                ini.WriteBool("Protect", keys[0], Settings.UseSuperMedicas[mode]);
                ini.WriteBool("Protect", keys[1], Settings.RenewHpIsAutos[mode]);
                ini.WriteInteger("Protect", keys[2], Settings.RenewHpTimes[mode]);
                ini.WriteInteger("Protect", keys[3], Settings.RenewHpPercents[mode]);
                ini.WriteBool("Protect", keys[4], Settings.RenewSpecialHpIsAutos[mode]);
                ini.WriteInteger("Protect", keys[5], Settings.RenewSpecialHpTimes[mode]);
                ini.WriteInteger("Protect", keys[6], Settings.RenewSpecialHpPercents[mode]);
                ini.WriteBool("Protect", keys[7], Settings.RenewMpIsAutos[mode]);
                ini.WriteInteger("Protect", keys[8], Settings.RenewMpTimes[mode]);
                ini.WriteInteger("Protect", keys[9], Settings.RenewMpPercents[mode]);
                ini.WriteBool("Protect", keys[10], Settings.RenewSpecialMpIsAutos[mode]);
                ini.WriteInteger("Protect", keys[11], Settings.RenewSpecialMpTimes[mode]);
                ini.WriteInteger("Protect", keys[12], Settings.RenewSpecialMpPercents[mode]);
                for (int item = 0; item < 9; item++)
                {
                    string prefix = Settings.SuperMedicaItemNames[item];
                    string[] suffix = SuperItemKeySuffixes[mode];
                    ini.WriteBool("Protect", prefix + suffix[0], Settings.SuperMedicaUses[mode, item]);
                    ini.WriteInteger("Protect", prefix + suffix[1], Settings.SuperMedicaHps[mode, item]);
                    ini.WriteInteger("Protect", prefix + suffix[2], Settings.SuperMedicaHpTimes[mode, item]);
                    ini.WriteInteger("Protect", prefix + suffix[3], Settings.SuperMedicaMps[mode, item]);
                    ini.WriteInteger("Protect", prefix + suffix[4], Settings.SuperMedicaMpTimes[mode, item]);
                }
            }
        }
        catch (Exception ex)
        {
            _host.LogError("[Exception] TMirsConfigDlg::SaveConfigFile");
            _host.LogError(ex.Message);
        }
    }

    /// <summary>Source event typo: MP percentage edits update CheckHpPercents.</summary>
    public void SetCheckPercent(bool hp, int mode, int percent)
    {
        if ((uint)mode >= 5) throw new ArgumentOutOfRangeException(nameof(mode));
        if (hp) Settings.CheckHpPercents[mode] = percent;
        else Settings.CheckHpPercents[mode] = percent;
    }

    private TShowItem? FindItem(string itemName) => _host.ShowItems.FirstOrDefault(item =>
        CultureInfo.CurrentCulture.CompareInfo.Compare(item.sItemName, itemName, CompareOptions.IgnoreCase) == 0);

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(MirsConfigDlg));
    }

    public void Dispose()
    {
        if (_disposed) return;
        if (_enabled) SaveConfigFile();
        _disposed = true;
    }
}



