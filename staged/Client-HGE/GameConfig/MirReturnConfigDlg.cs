using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge.GameConfig.MirReturn;

/// <summary>
/// Tested settings slice from MirReturnConfigDlg.pas. The Delphi unit is a large
/// DX client plug-in form; rendering, item database, player and game runtime
/// callbacks remain host responsibilities.
/// </summary>
public interface IMirReturnConfigHost
{
    string ApplicationDirectory { get; }
    string CurrentUserName { get; }
    string PluginUserName { get; set; }
    bool IsInitialized { get; }
    bool CanUseClientConfig => true;
    void EnsureDirectory(string path);
    bool FileExists(string path);
    IReadOnlyList<string> ReadLines(string path);
    void WriteLines(string path, IReadOnlyList<string> lines);
    void SetBossListText(string text);
    void SetGJMonsterListText(string text);
    void ShowMessage(string text);
    void RefConfig();
}

public sealed class MirReturnNameListSettings
{
    private readonly IMirReturnConfigHost _host;
    private readonly string _serverName;
    private readonly List<string> _bossNames = new();
    private readonly List<string> _gjMonsterNames = new();

    public MirReturnNameListSettings(IMirReturnConfigHost host, string serverName)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _serverName = serverName ?? string.Empty;
    }

    public IReadOnlyList<string> BossNames => _bossNames;
    public IReadOnlyList<string> GJMonsterNames => _gjMonsterNames;
    public int SelectedBossIndex { get; private set; } = -1;
    public int SelectedGJMonsterIndex { get; private set; } = -1;
    public string BossEditText { get; private set; } = string.Empty;
    public string GJMonsterEditText { get; private set; } = string.Empty;
    public bool BossModifyEnabled { get; private set; }
    public bool BossDeleteEnabled { get; private set; }
    public bool GJMonsterModifyEnabled { get; private set; }
    public bool GJMonsterDeleteEnabled { get; private set; }

    public static string SanitizeUserName(string value)
    {
        var result = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            result.Append(character switch
            {
                '/' => '{',
                '\\' => '}',
                ':' => ';',
                '*' => '@',
                '?' => '!',
                '"' => '~',
                '<' => '(',
                '>' => ')',
                '|' => '-',
                _ => character
            });
        }
        return result.ToString();
    }

    public string GetBossFilePath() => GetPerUserFilePath("Boss.set");
    public string GetGJMonsterFilePath() => GetPerUserFilePath("GjMon.set");

    public void SelectBoss(int index)
    {
        SelectedBossIndex = index;
        if ((uint)index < (uint)_bossNames.Count)
        {
            BossEditText = _bossNames[index];
            BossModifyEnabled = true;
            BossDeleteEnabled = true;
        }
        else
        {
            BossEditText = string.Empty;
            BossModifyEnabled = false;
            BossDeleteEnabled = false;
        }
    }

    public void SetBossEditText(string value) => BossEditText = value ?? string.Empty;

    public bool AddBoss()
    {
        var name = BossEditText.Trim();
        if (name.Length == 0)
        {
            _host.ShowMessage("Boss名不能为空");
            return false;
        }
        if (NameExists(_bossNames, name, -1))
        {
            _host.ShowMessage("Boss名已存在，添加失败");
            return false;
        }
        _bossNames.Add(name);
        SaveBossList();
        return true;
    }

    public bool ModifyBoss()
    {
        var name = BossEditText.Trim();
        if (name.Length == 0)
        {
            _host.ShowMessage("Boss名不能为空");
            return false;
        }
        if (NameExists(_bossNames, name, SelectedBossIndex))
        {
            _host.ShowMessage("Boss名已存在，修改失败");
            return false;
        }
        // The Delphi event indexes the list directly; an invalid selected index raises.
        _bossNames[SelectedBossIndex] = name;
        SaveBossList();
        return true;
    }

    public bool DeleteSelectedBoss()
    {
        if ((uint)SelectedBossIndex >= (uint)_bossNames.Count) return false;
        _bossNames.RemoveAt(SelectedBossIndex);
        BossEditText = string.Empty;
        SaveBossList();
        return true;
    }

    public void LoadBossList()
    {
        var path = PreparePath("Boss.set");
        _bossNames.Clear();
        if (_host.FileExists(path)) _bossNames.AddRange(_host.ReadLines(path));
        SelectedBossIndex = -1;
        BossModifyEnabled = false;
        BossDeleteEnabled = false;
        _host.SetBossListText(ToDelphiText(_bossNames));
    }

    public void SaveBossList()
    {
        var path = PreparePath("Boss.set");
        _host.WriteLines(path, _bossNames.ToArray());
        _host.SetBossListText(ToDelphiText(_bossNames));
    }

    public void SelectGJMonster(int index)
    {
        SelectedGJMonsterIndex = index;
        if ((uint)index < (uint)_gjMonsterNames.Count)
        {
            GJMonsterEditText = _gjMonsterNames[index];
            GJMonsterModifyEnabled = true;
            GJMonsterDeleteEnabled = true;
        }
        else
        {
            GJMonsterEditText = string.Empty;
            GJMonsterModifyEnabled = false;
            GJMonsterDeleteEnabled = false;
        }
    }

    public void SetGJMonsterEditText(string value) => GJMonsterEditText = value ?? string.Empty;

    public bool AddGJMonster()
    {
        var name = GJMonsterEditText.Trim();
        if (name.Length == 0)
        {
            _host.ShowMessage("怪物名不能为空");
            return false;
        }
        if (NameExists(_gjMonsterNames, name, -1))
        {
            _host.ShowMessage("怪物名已存在，添加失败");
            return false;
        }
        _gjMonsterNames.Add(name);
        SaveGJMonsterList();
        return true;
    }

    public bool ModifyGJMonster()
    {
        var name = GJMonsterEditText.Trim();
        if (name.Length == 0)
        {
            _host.ShowMessage("怪物名不能为空");
            return false;
        }
        if (NameExists(_gjMonsterNames, name, SelectedGJMonsterIndex))
        {
            _host.ShowMessage("怪物名已存在，修改失败");
            return false;
        }
        _gjMonsterNames[SelectedGJMonsterIndex] = name;
        SaveGJMonsterList();
        return true;
    }

    public bool DeleteSelectedGJMonster()
    {
        if ((uint)SelectedGJMonsterIndex >= (uint)_gjMonsterNames.Count) return false;
        _gjMonsterNames.RemoveAt(SelectedGJMonsterIndex);
        GJMonsterEditText = string.Empty;
        SaveGJMonsterList();
        return true;
    }

    public void LoadGJMonsterList()
    {
        var path = PreparePath("GjMon.set");
        _gjMonsterNames.Clear();
        if (_host.FileExists(path)) _gjMonsterNames.AddRange(_host.ReadLines(path));
        SelectedGJMonsterIndex = -1;
        GJMonsterModifyEnabled = false;
        GJMonsterDeleteEnabled = false;
        _host.SetGJMonsterListText(ToDelphiText(_gjMonsterNames));
    }

    public void SaveGJMonsterList()
    {
        var path = PreparePath("GjMon.set");
        _host.WriteLines(path, _gjMonsterNames.ToArray());
        _host.SetGJMonsterListText(ToDelphiText(_gjMonsterNames));
    }

    private static bool NameExists(IReadOnlyList<string> names, string candidate, int exceptIndex)
    {
        for (var i = 0; i < names.Count; i++)
            if (i != exceptIndex && string.Equals(candidate, names[i], StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private string GetPerUserFilePath(string suffix)
    {
        var user = _host.CurrentUserName;
        if (!string.IsNullOrEmpty(user)) _host.PluginUserName = SanitizeUserName(user);
        return Path.Combine(_host.ApplicationDirectory, "Config", $"{_serverName}.{_host.PluginUserName}.{suffix}");
    }

    private string PreparePath(string suffix)
    {
        var directory = Path.Combine(_host.ApplicationDirectory, "Config");
        _host.EnsureDirectory(directory);
        return GetPerUserFilePath(suffix);
    }

    private static string ToDelphiText(IReadOnlyList<string> lines) => lines.Count == 0 ? string.Empty : string.Join("\r\n", lines) + "\r\n";
}

/// <summary>Subset of the 0-initialized global TConfig fields used by this slice.</summary>
public sealed class MirReturnMedicalSettings
{
    public const int ModeCount = 5;
    public const int SuperMedicineCount = 9;

    public int MedicalMode { get; private set; }
    public bool[] AutoCheckPercent { get; } = new bool[ModeCount];
    public bool[] AutoRenewPercent { get; } = new bool[ModeCount];
    public bool[] AutoSuperMedicinePercent { get; } = new bool[ModeCount];
    public int[] CheckHpPercent { get; } = new int[ModeCount];
    public int[] CheckMpPercent { get; } = new int[ModeCount];
    public int[] RenewHpPercent { get; } = new int[ModeCount];
    public int[] RenewMpPercent { get; } = new int[ModeCount];
    public int[] RenewSpecialHpPercent { get; } = new int[ModeCount];
    public int[] RenewSpecialMpPercent { get; } = new int[ModeCount];
    public int[,] SuperMedicineHpPercent { get; } = new int[ModeCount, SuperMedicineCount];
    public int[,] SuperMedicineMpPercent { get; } = new int[ModeCount, SuperMedicineCount];

    public int SetMedicalModeFromConfig(int value)
    {
        MedicalMode = Math.Clamp(value, 0, ModeCount - 1);
        return MedicalMode;
    }

    public void SetAutoCheckPercent(bool enabled, int hpInput, int mpInput)
    {
        var mode = MedicalMode;
        AutoCheckPercent[mode] = enabled;
        if (!enabled) return;
        CheckHpPercent[mode] = hpInput;
        CheckMpPercent[mode] = mpInput;
        if (CheckHpPercent[mode] > 99) CheckHpPercent[mode] = 50;
        if (CheckMpPercent[mode] > 99) CheckMpPercent[mode] = 50;
    }

    public void SetAutoRenewPercent(bool enabled)
    {
        var mode = MedicalMode;
        AutoRenewPercent[mode] = enabled;
        if (!enabled) return;
        if (RenewHpPercent[mode] > 99) RenewHpPercent[mode] = 50;
        if (RenewMpPercent[mode] > 99) RenewMpPercent[mode] = 50;
        if (RenewSpecialHpPercent[mode] > 99) RenewSpecialHpPercent[mode] = 30;
        if (RenewSpecialMpPercent[mode] > 99) RenewSpecialMpPercent[mode] = 30;
    }

    public void SetAutoSuperMedicinePercent(bool enabled)
    {
        var mode = MedicalMode;
        AutoSuperMedicinePercent[mode] = enabled;
        if (!enabled) return;
        for (var i = 0; i < SuperMedicineCount; i++)
        {
            if (SuperMedicineHpPercent[mode, i] > 99) SuperMedicineHpPercent[mode, i] = 50;
            if (SuperMedicineMpPercent[mode, i] > 99) SuperMedicineMpPercent[mode, i] = 50;
        }
    }
}

/// <summary>MirReturn form's initial preference values and refresh-on-change contract.</summary>
public sealed class MirReturnClientSettings
{
    private static readonly string[] DefaultTrueKeys =
    {
        "ckShowHPLabel", "ckMagicLock", "ckAutoOrderItem", "ckNotNeedShift", "ckAutoPickUpItem",
        "ckBGMusic", "ckRepeatBGMusic", "ckHumShootLightenLockTarget", "ckNearHint"
    };

    private readonly Dictionary<string, bool> _checked = new(StringComparer.Ordinal);
    private readonly IMirReturnConfigHost? _host;

    public MirReturnClientSettings(IMirReturnConfigHost? host = null)
    {
        _host = host;
        foreach (var key in DefaultTrueKeys) _checked[key] = true;
    }

    public bool GetChecked(string key) => _checked.TryGetValue(key, out var value) && value;

    public bool SetChecked(string key, bool value)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_host?.CanUseClientConfig == false) return false;
        var oldValue = GetChecked(key);
        if (oldValue == value) return false;
        _checked[key] = value;
        if (_host?.IsInitialized == true) _host.RefConfig();
        return true;
    }
}
