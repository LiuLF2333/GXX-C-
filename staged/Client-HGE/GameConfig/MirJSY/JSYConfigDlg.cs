using System;
using System.Collections.Generic;
using GameOfGeeM2.CSharp.ClientHge;

namespace GameOfGeeM2.CSharp.ClientHge.GameConfig.MirJsy;

/// <summary>The client-config dialog's settings snapshot retained by LoadClientConfig.</summary>
public sealed record JsyClientConfig(
    IReadOnlyList<bool> TabVisible,
    uint MinimumEatItemTime,
    bool UseCustomUiAndCustomConfig = false,
    bool HideHeroButton = false);

public readonly record struct JsyHotKey(bool Use, int Key, int Shift);

/// <summary>Storage abstraction for the per-server, per-character TIniFile settings.</summary>
public interface IJsySettingsStore
{
    bool ReadBool(string section, string key, bool defaultValue);
    int ReadInteger(string section, string key, int defaultValue);
    string ReadString(string section, string key, string defaultValue);
    void WriteBool(string section, string key, bool value);
    void WriteInteger(string section, string key, int value);
    void WriteString(string section, string key, string value);
}

/// <summary>
/// Adapter for the form, client state, item database and filesystem. Methods are
/// explicit so a host can bind them to the existing UI/runtime without fake behavior.
/// </summary>
public interface IJSYConfigHost
{
    uint TickCount { get; }
    string ConfigDirectory { get; }
    string ConfigFileName(string serverName, string sanitizedUserName);
    string SanitizeFileName(string value);
    int MinimumEatItemTime { get; }
    int HotKeyCount { get; }
    IReadOnlyDictionary<string, int> DefaultProtectedIntervals { get; }
    IJsySettingsStore OpenSettings(string path);
    bool DirectoryExists(string path);
    void CreateDirectory(string path);
    bool DialogVisible { get; }
    bool DialogCreated { get; }
    bool InitialDuraEnabled { get; }
    void CreateDialog(nint parentHandle);
    void OpenDialog(nint parentHandle);
    void CloseDialog();
    void SaveItemDatabaseBackup();
    void LoadItemDatabase();
    void SaveOrLoadBossList(bool save);
    void SaveOrLoadAfkMonsterList(bool save);
    void SaveOrLoadAfkMagicList(int listIndex, bool save);
    void LoadNotesFile();
    void RefreshDialogFromConfig(IReadOnlyList<bool> checkedValues);
    void ApplyClientConfig(JsyClientConfig config, IReadOnlyList<bool> checkedValues);
    void RefreshSelfMagicList(IReadOnlyList<(string Name, ushort Id, bool AfkList1, bool AfkList2)> rows, int selectedAutoMagicIndex);
    void LoadUnbindItemList(string serverName);
    void RefreshBindItemList();
    void RefreshHotKeyControls(IReadOnlyList<JsyHotKey> hotKeys);
    void ReportSaveError(Exception error);
    bool FindShowItem(string itemName, out bool showName, out bool showHint, out bool pickup);
    void HintItem(string itemName, int x, int y);
}

/// <summary>
/// Behavior port for the JSY configuration plugin. It preserves indexed checkbox
/// defaults and per-character INI lifecycle, while the 6,300-line VCL form, item
/// editor, combat automation and direct actor interactions remain host-integrated.
/// </summary>
public sealed class JSYConfigDlg : IGameConfigDialog
{
    public const string ConfigFilePattern = "Config\\{0}.{1}.set";
    public const string BindItemFileSuffix = ".BindItem.set";
    public const int ConfigCheckedCount = 134;

    private readonly IJSYConfigHost _host;
    private readonly bool[] _configChecked = new bool[ConfigCheckedCount];
    private readonly JsyHotKey[] _hotKeys;
    private readonly Dictionary<string, int> _protectedIntervals = new(StringComparer.Ordinal)
    {
        ["RenewHPTime1"] = 0, ["RenewHPTime2"] = 0, ["RenewMPTime"] = 0,
        ["RenewSpecialTime"] = 0, ["RenewBookTime1"] = 0, ["RenewBookTime2"] = 0,
        ["RenewHeroHPTime1"] = 0, ["RenewHeroHPTime2"] = 0,
        ["RenewHeroMPTime"] = 0, ["RenewHeroSpecialTime"] = 0,
        ["RenewHeroLogOutTime"] = 0, ["RenewLogOutTime"] = 0
    };
    private bool _loadControl;
    private bool _loadConfig;
    private bool _initializeed;
    private bool _enabled;
    private bool _disposed;
    private string _charName = string.Empty;
    private string _userName = string.Empty;
    private string _serverName = string.Empty;
    private nint _handle;
    private JsyClientConfig? _clientConfig;
    private int _volume;
    private int _filterMinimumExperience;
    private int _specialColor;
    private int _colorShowEffect;
    private int _duraMinimum = 1;
    private int _duraTime = 2;
    private string _duraItem = "修复神水";
    private bool _duraEnabled;
    private uint _protectEnabledTick;

    public JSYConfigDlg(IJSYConfigHost host, int hotKeyCount)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        if (hotKeyCount < 0) throw new ArgumentOutOfRangeException(nameof(hotKeyCount));
        _hotKeys = new JsyHotKey[hotKeyCount];
        _protectEnabledTick = host.TickCount;
        _duraEnabled = host.InitialDuraEnabled;
        foreach (var pair in host.DefaultProtectedIntervals)
            if (_protectedIntervals.ContainsKey(pair.Key)) _protectedIntervals[pair.Key] = pair.Value;
        _configChecked[0] = true;   // ckShowHPLabel
        _configChecked[13] = true;  // ckMagicLock
        _configChecked[15] = true;  // ckAutoOrderItem
        _configChecked[18] = true;  // ckNotNeedShift
        _configChecked[14] = true;  // ckPickUpAll
        _configChecked[37] = true;  // ckBGMusic
        _configChecked[38] = true;  // ckRepeatBGMusic
        _configChecked[109] = true; // ckShowRadarPlayer
        _configChecked[110] = true; // ckShowRadarActor
        _configChecked[111] = true; // ckShowRadarNpc
        _configChecked[112] = true; // ckShowRadarAttackNpc
        _configChecked[113] = true; // ckNearHint
        _configChecked[8] = true;   // ckAutoPickUpItem
        _configChecked[95] = true;  // ckAutoDetourPath
        // The source assigns ckShowNpcHPLabel true above, then sets it false later.
        _configChecked[55] = false;
    }

    public bool Initialized => _initializeed;
    public ConfigDialogType DialogType => ConfigDialogType.Jsy;
    public bool Enabled => _enabled;
    public string CharacterName => _charName;
    public string SanitizedUserName => _userName;
    public string ServerName => _serverName;
    public IReadOnlyList<bool> ConfigChecked => Array.AsReadOnly(_configChecked);
    public IReadOnlyList<JsyHotKey> HotKeys => Array.AsReadOnly(_hotKeys);
    public int Volume { get => _volume; set => _volume = value; }
    public int FilterMinimumExperience { get => _filterMinimumExperience; set => _filterMinimumExperience = value; }
    public int SpecialColor { get => _specialColor; set => _specialColor = value; }
    public int ColorShowEffect { get => _colorShowEffect; set => _colorShowEffect = value; }
    public int DuraMinimum { get => _duraMinimum; set => _duraMinimum = value; }
    public int DuraTime { get => _duraTime; set => _duraTime = value; }
    public string DuraItem { get => _duraItem; set => _duraItem = value ?? string.Empty; }
    public bool ProtectEnabled { get; private set; } = true;
    public uint ProtectEnabledSinceTick => _protectEnabledTick;
    public bool DuraEnabled { get => _duraEnabled; set => _duraEnabled = value; }
    public int GetProtectedInterval(string key) => _protectedIntervals[key];
    public void SetProtectedInterval(string key, int value)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!_protectedIntervals.ContainsKey(key)) throw new KeyNotFoundException(key);
        _protectedIntervals[key] = key is "RenewHeroLogOutTime" or "RenewLogOutTime"
            ? value
            : Math.Max(MinimumEatItemTime, value);
    }

    private int MinimumEatItemTime => Math.Max(
        (int)(_clientConfig?.MinimumEatItemTime ?? (uint)Math.Max(_host.MinimumEatItemTime, 0)), 0);

    public void Initialize(nint handle)
    {
        ThrowIfDisposed();
        _handle = handle;
        if (!_loadControl)
        {
            _loadControl = true;
            _protectEnabledTick = _host.TickCount;
            _host.CreateDialog(handle);
        }
        _initializeed = true;
    }

    public void Initialize(nint mainWindowHandle, byte screenMode, ClientGameVersion clientVersion, bool windowMode)
    {
        ScreenMode = screenMode;
        ClientVersion = clientVersion;
        WindowMode = windowMode;
        Initialize(mainWindowHandle);
    }

    public byte ScreenMode { get; private set; }
    public ClientGameVersion ClientVersion { get; private set; } = ClientGameVersion.CvSerial;
    public bool WindowMode { get; private set; } = true;

    public void FinalizeDialog()
    {
        ThrowIfDisposed();
        SaveConfigFile();
        // Source intentionally leaves FInitializeed true.
    }

    public void SetVisible(bool value)
    {
        ThrowIfDisposed();
        if (!_host.DialogCreated) return;
        if (value) _host.OpenDialog(_handle);
        else _host.CloseDialog();
    }

    public bool Visible => _host.DialogCreated && _host.DialogVisible;

    public void Open() { } // source implementation is empty.

    public void Close()
    {
        ThrowIfDisposed();
        _enabled = false;
        _loadConfig = false;
        if (_host.DialogCreated) _host.CloseDialog();
        _host.SaveItemDatabaseBackup();
    }

    public void SetEnabled(bool value)
    {
        _enabled = value;
        if (!value) _loadConfig = false;
    }

    public void SetProtectEnabled(bool value)
    {
        ProtectEnabled = value;
        if (value) _protectEnabledTick = _host.TickCount;
    }

    public bool GetConfigChecked(int index) => _configChecked[index];

    public void SetConfigChecked(int index, bool value)
    {
        if (_configChecked[index] != value)
            _configChecked[index] = value;
    }

    public void LoadClientConfig(JsyClientConfig config)
    {
        ThrowIfDisposed();
        if (config.TabVisible is null) throw new ArgumentException("Tab visibility is required.", nameof(config));
        _clientConfig = config;
        if (_host.DialogCreated)
            _host.ApplyClientConfig(config, Array.AsReadOnly((bool[])_configChecked.Clone()));
    }

    public void Logon(string serverName)
    {
        ThrowIfDisposed();
        _serverName = serverName ?? string.Empty;
        _protectEnabledTick = _host.TickCount;
        EnsureConfigDirectory();
        _host.LoadUnbindItemList(_serverName);
        if (_host.DialogCreated) _host.RefreshBindItemList();
    }

    public void LoadConfig(string charName)
    {
        ThrowIfDisposed();
        _charName = charName ?? string.Empty;
        _userName = _host.SanitizeFileName(_charName);
        if (!_loadControl || _loadConfig) return;

        _loadConfig = true;
        _host.LoadItemDatabase();
        LoadConfigFile();
        _host.RefreshDialogFromConfig(Array.AsReadOnly((bool[])_configChecked.Clone()));
        _enabled = true;
    }

    public void Logout()
    {
        ThrowIfDisposed();
        _loadConfig = false;
        _enabled = false;
        SaveConfigFile();
    }

    public void Dispose()
    {
        if (_disposed) return;
        if (_enabled) SaveConfigFile();
        _disposed = true;
    }

    public bool CanFilterExp(uint exp) => _configChecked[3] && exp < unchecked((uint)_filterMinimumExperience);

    public bool FormKeyDown(ref ushort key) => true;
    public bool FormKeyPress(ref char key) => true;

    public bool FindShowItem(string itemName) =>
        _host.FindShowItem(itemName, out bool showName, out _, out _) && showName;

    public bool FindHintItem(string itemName) =>
        _host.FindShowItem(itemName, out _, out bool showHint, out _) && showHint;

    public bool FindPickItem(string itemName) =>
        _host.FindShowItem(itemName, out _, out _, out bool pickup) && pickup;

    public void HintItem(string itemName, int x, int y) => _host.HintItem(itemName, x, y);

    public void RefreshHotKeys(IReadOnlyList<JsyHotKey> values)
    {
        ThrowIfDisposed();
        if (values.Count != _hotKeys.Length) throw new ArgumentException("Hotkey count differs from the Delphi array.", nameof(values));
        for (int i = 0; i < _hotKeys.Length; i++) _hotKeys[i] = values[i];
        if (_initializeed) _host.RefreshHotKeyControls(Array.AsReadOnly((JsyHotKey[])_hotKeys.Clone()));
    }

    public void RefreshSelfMagicList(IReadOnlyList<(string Name, ushort Id)> selfMagic,
        IReadOnlyList<ushort> afkMagic1, IReadOnlyList<ushort> afkMagic2, int previousAutoMagicIndex)
    {
        ThrowIfDisposed();
        if (!_host.DialogCreated) return;
        // Retain only an index still valid after rebuilding the combo; otherwise the Delphi UI selects -1.
        AutoMagicIndex = previousAutoMagicIndex >= 0 && previousAutoMagicIndex < selfMagic.Count
            ? previousAutoMagicIndex : -1;
        var afk1 = new HashSet<ushort>(afkMagic1);
        var afk2 = new HashSet<ushort>(afkMagic2);
        var rows = new (string Name, ushort Id, bool AfkList1, bool AfkList2)[selfMagic.Count];
        for (int i = 0; i < selfMagic.Count; i++)
            rows[i] = (selfMagic[i].Name, selfMagic[i].Id, afk1.Contains(selfMagic[i].Id), afk2.Contains(selfMagic[i].Id));
        _host.RefreshSelfMagicList(Array.AsReadOnly(rows), AutoMagicIndex);
    }

    public int AutoMagicIndex { get; private set; } = -1;
    public uint LastAutoUseMagicTick { get; set; }

    /// <summary>Pure eligibility/timer part of AutoUseMagic; casting is the host callback.</summary>
    public bool TryAutoUseMagic(bool enabled, bool selfAlive, bool shopStall, int magicCount,
        uint now, uint configuredDelaySeconds, Func<int, bool> castSelectedMagic)
    {
        ArgumentNullException.ThrowIfNull(castSelectedMagic);
        if (!enabled || !selfAlive || shopStall || AutoMagicIndex < 0 || AutoMagicIndex >= magicCount)
            return false;
        uint delay = unchecked(configuredDelaySeconds * 1000U);
        if (unchecked(now - LastAutoUseMagicTick) <= delay) return false;
        LastAutoUseMagicTick = now;
        return castSelectedMagic(AutoMagicIndex);
    }

    public bool TryGetPerCharacterSettingsPath(out string path)
    {
        path = string.Empty;
        if (string.IsNullOrEmpty(_userName)) return false;
        path = _host.ConfigFileName(_serverName, _userName);
        return true;
    }

    public void LoadConfigFile()
    {
        ThrowIfDisposed();
        EnsureConfigDirectory();
        if (string.IsNullOrEmpty(_userName)) return;
        string path = _host.ConfigFileName(_serverName, _userName);
        var ini = _host.OpenSettings(path);

        _volume = ini.ReadInteger("Setup", "Volume", _volume);
        for (int i = 0; i < _configChecked.Length; i++)
            _configChecked[i] = ini.ReadBool("Setup", $"Checked{i}", _configChecked[i]);

        for (int i = 0; i < _hotKeys.Length; i++)
        {
            bool use = ini.ReadBool("Hotkey", $"Use{i}", _hotKeys[i].Use);
            int key = ini.ReadInteger("Hotkey", $"Key{i}", _hotKeys[i].Key);
            int shift = ini.ReadInteger("Hotkey", $"Shift{i}", _hotKeys[i].Shift);
            _hotKeys[i] = new JsyHotKey(use, key, shift);
        }

        _filterMinimumExperience = ini.ReadInteger("Setup", "FilterMinExp", _filterMinimumExperience);
        _specialColor = ini.ReadInteger("Setup", "SpecialColor", _specialColor);
        _colorShowEffect = ini.ReadInteger("Setup", "ColorShowEff", _colorShowEffect);

        // The extensive Protect and GJ key schema is represented as a named snapshot
        // via typed adapter reads in integration; preserve their verified scalar rules here.
        _duraMinimum = Math.Max(ini.ReadInteger("Protect", "RenewDuraMin", _duraMinimum), 1);
        _duraItem = ini.ReadString("Protect", "RenewDuraItemName", _duraItem);
        if (string.IsNullOrWhiteSpace(_duraItem)) _duraItem = "修复神水";
        _duraTime = Math.Max(ini.ReadInteger("Protect", "RenewDuraTime", _duraTime), 2);
        _duraEnabled = ini.ReadBool("Protect", "Dura1Chk", _duraEnabled);
        foreach (string key in _protectedIntervals.Keys.ToArray())
        {
            int defaultValue = _protectedIntervals[key] == 0 ? MinimumEatItemTime : _protectedIntervals[key];
            _protectedIntervals[key] = key is "RenewHeroLogOutTime" or "RenewLogOutTime" ?
                ini.ReadInteger("Protect", key, defaultValue) :
                Math.Max(MinimumEatItemTime, ini.ReadInteger("Protect", key, defaultValue));
        }
        // Player logout protection is intentionally not persisted by this source unit.
        PlayerLogoutProtectionIsPersisted = false;

        if (_host.DialogCreated)
        {
            _host.SaveOrLoadBossList(false);
            _host.SaveOrLoadAfkMonsterList(false);
            _host.SaveOrLoadAfkMagicList(0, false);
            _host.SaveOrLoadAfkMagicList(1, false);
            _host.LoadNotesFile();
        }
    }

    public void SaveConfigFile()
    {
        ThrowIfDisposed();
        EnsureConfigDirectory();
        if (string.IsNullOrEmpty(_userName)) return;
        string path = _host.ConfigFileName(_serverName, _userName);
        var ini = _host.OpenSettings(path);
        try
        {
            ini.WriteInteger("Setup", "Volume", _volume);
            for (int i = 0; i < _configChecked.Length; i++)
                ini.WriteBool("Setup", $"Checked{i}", _configChecked[i]);
            ini.WriteInteger("Setup", "FilterMinExp", _filterMinimumExperience);
            for (int i = 0; i < _hotKeys.Length; i++)
            {
                ini.WriteBool("Hotkey", $"Use{i}", _hotKeys[i].Use);
                ini.WriteInteger("Hotkey", $"Key{i}", _hotKeys[i].Key);
                ini.WriteInteger("Hotkey", $"Shift{i}", _hotKeys[i].Shift);
            }
            ini.WriteInteger("Setup", "ColorShowEff", _colorShowEffect);
            ini.WriteInteger("Setup", "SpecialColor", _specialColor);
            ini.WriteBool("Protect", "Dura1Chk", _duraEnabled);
            ini.WriteInteger("Protect", "RenewDuraMin", _duraMinimum);
            ini.WriteString("Protect", "RenewDuraItemName", _duraItem);
            ini.WriteInteger("Protect", "RenewDuraTime", _duraTime);
            foreach (var pair in _protectedIntervals)
                ini.WriteInteger("Protect", pair.Key, pair.Value);
            // The original does not persist the automatic character-logout protection flag.
            PlayerLogoutProtectionIsPersisted = false;
        }
        catch (Exception error)
        {
            _host.ReportSaveError(error);
        }
    }

    public bool PlayerLogoutProtectionIsPersisted { get; private set; }

    private void EnsureConfigDirectory()
    {
        string directory = _host.ConfigDirectory;
        if (!_host.DirectoryExists(directory)) _host.CreateDirectory(directory);
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
