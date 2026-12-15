using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge.GameConfig.Mir;

/// <summary>
/// Host services used by the boss/monster name-list portion of MirConfigDlg.
/// The original form depends on the DirectX UI and process-wide client globals;
/// this slice keeps those boundaries explicit.
/// </summary>
public interface IMirConfigBossListHost
{
    string RootPath { get; }
    string ServerName { get; }
    string CurrentUserName { get; }
    string PluginUserName { get; set; }
    IReadOnlyList<string> BuiltInBossNames { get; }
    bool FileExists(string path);
    string ReadText(string path, Encoding encoding);
    void EnsureDirectory(string path);
    void WriteText(string path, string text, Encoding encoding);
    void ShowMessage(string text);
    void BossListChanged(string text);
    void MonsterListChanged(string text);
}

public enum MirConfigListEditResult
{
    Changed,
    EmptyName,
    DuplicateName,
    NoSelection
}

/// <summary>
/// Verified behavioral slice of Client-HGE/GameConfig/Mir/MirConfigDlg.pas:
/// editing and persistence of the Boss and GJ monster name lists. Full form
/// construction, DX widgets, timers and game-state handlers remain host concerns.
/// </summary>
public sealed class MirConfigBossLists
{
    public const string BossFilePattern = "Config\\{0}.{1}.Boss.set";
    public const string MonsterFilePattern = "Config\\{0}.{1}.GjMon.set";

    private readonly IMirConfigBossListHost _host;
    private readonly Encoding _encoding;
    private readonly List<string> _bosses = new();
    private readonly List<string> _monsters = new();

    public MirConfigBossLists(IMirConfigBossListHost host, Encoding? legacyEncoding = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _encoding = legacyEncoding ?? CreateSystemAnsiEncoding();
    }

    public IReadOnlyList<string> Bosses => _bosses;
    public IReadOnlyList<string> Monsters => _monsters;
    public int BossSelection { get; private set; } = -1;
    public int MonsterSelection { get; private set; } = -1;
    public string BossEditText { get; set; } = string.Empty;
    public string MonsterEditText { get; set; } = string.Empty;
    public bool BossModifyEnabled { get; private set; }
    public bool BossDeleteEnabled { get; private set; }
    public bool MonsterModifyEnabled { get; private set; }
    public bool MonsterDeleteEnabled { get; private set; }

    public MirConfigListEditResult SelectBoss(int index)
    {
        BossSelection = IsValidIndex(index, _bosses.Count) ? index : -1;
        if (BossSelection >= 0)
        {
            BossEditText = _bosses[BossSelection];
            BossModifyEnabled = BossDeleteEnabled = true;
        }
        else
        {
            BossEditText = string.Empty;
            BossModifyEnabled = BossDeleteEnabled = false;
        }
        return BossSelection >= 0 ? MirConfigListEditResult.Changed : MirConfigListEditResult.NoSelection;
    }

    public MirConfigListEditResult SelectMonster(int index)
    {
        MonsterSelection = IsValidIndex(index, _monsters.Count) ? index : -1;
        if (MonsterSelection >= 0)
        {
            MonsterEditText = _monsters[MonsterSelection];
            MonsterModifyEnabled = MonsterDeleteEnabled = true;
        }
        else
        {
            MonsterEditText = string.Empty;
            MonsterModifyEnabled = MonsterDeleteEnabled = false;
        }
        return MonsterSelection >= 0 ? MirConfigListEditResult.Changed : MirConfigListEditResult.NoSelection;
    }

    public MirConfigListEditResult AddBoss(string? value)
    {
        var name = (value ?? string.Empty).Trim();
        if (name.Length == 0) return EmptyName("BOSS");
        if (ContainsOther(_bosses, name, -1)) return DuplicateName("BOSS", adding: true);
        _bosses.Add(name);
        SaveBosses();
        return MirConfigListEditResult.Changed;
    }

    public MirConfigListEditResult DeleteSelectedBoss()
    {
        if (!IsValidIndex(BossSelection, _bosses.Count)) return MirConfigListEditResult.NoSelection;
        _bosses.RemoveAt(BossSelection);
        BossEditText = string.Empty;
        SaveBosses();
        return MirConfigListEditResult.Changed;
    }

    public MirConfigListEditResult ModifySelectedBoss(string? value)
    {
        var name = (value ?? string.Empty).Trim();
        if (name.Length == 0) return EmptyName("BOSS");
        if (ContainsOther(_bosses, name, BossSelection)) return DuplicateName("BOSS", adding: false);
        if (!IsValidIndex(BossSelection, _bosses.Count)) return MirConfigListEditResult.NoSelection;
        _bosses[BossSelection] = name;
        SaveBosses();
        return MirConfigListEditResult.Changed;
    }

    public MirConfigListEditResult AddMonster(string? value)
    {
        var name = (value ?? string.Empty).Trim();
        if (name.Length == 0) return EmptyName("怪物");
        if (ContainsOther(_monsters, name, -1)) return DuplicateName("怪物", adding: true);
        _monsters.Add(name);
        SaveMonsters();
        return MirConfigListEditResult.Changed;
    }

    public MirConfigListEditResult DeleteSelectedMonster()
    {
        if (!IsValidIndex(MonsterSelection, _monsters.Count)) return MirConfigListEditResult.NoSelection;
        _monsters.RemoveAt(MonsterSelection);
        MonsterEditText = string.Empty;
        SaveMonsters();
        return MirConfigListEditResult.Changed;
    }

    public MirConfigListEditResult ModifySelectedMonster(string? value)
    {
        var name = (value ?? string.Empty).Trim();
        if (name.Length == 0) return EmptyName("怪物");
        if (ContainsOther(_monsters, name, MonsterSelection)) return DuplicateName("怪物", adding: false);
        if (!IsValidIndex(MonsterSelection, _monsters.Count)) return MirConfigListEditResult.NoSelection;
        _monsters[MonsterSelection] = name;
        SaveMonsters();
        return MirConfigListEditResult.Changed;
    }

    public void LoadBosses()
    {
        EnsureConfigDirectory();
        RefreshPluginUserName();
        var path = GetPath(BossFilePattern);
        _bosses.Clear();
        if (_host.FileExists(path)) _bosses.AddRange(ParseLines(_host.ReadText(path, _encoding)));
        if (_bosses.Count == 0) _bosses.AddRange(_host.BuiltInBossNames);
        BossSelection = -1;
        BossModifyEnabled = BossDeleteEnabled = false;
        SyncBossGlobal();
    }

    public void SaveBosses()
    {
        EnsureConfigDirectory();
        RefreshPluginUserName();
        _host.WriteText(GetPath(BossFilePattern), ToDelphiText(_bosses), _encoding);
        SyncBossGlobal();
    }

    public void LoadMonsters()
    {
        EnsureConfigDirectory();
        RefreshPluginUserName();
        var path = GetPath(MonsterFilePattern);
        _monsters.Clear();
        if (_host.FileExists(path)) _monsters.AddRange(ParseLines(_host.ReadText(path, _encoding)));
        MonsterSelection = -1;
        MonsterModifyEnabled = MonsterDeleteEnabled = false;
        SyncMonsterGlobal();
    }

    public void SaveMonsters()
    {
        EnsureConfigDirectory();
        RefreshPluginUserName();
        _host.WriteText(GetPath(MonsterFilePattern), ToDelphiText(_monsters), _encoding);
        SyncMonsterGlobal();
    }

    /// <summary>Called by the main form's keyboard shortcut to add a Boss name.</summary>
    public void AddToBossList(string name)
    {
        if (IndexOf(_bosses, name) < 0)
        {
            _bosses.Add(name);
            SaveBosses();
        }
    }

    public void RemoveFromBossList(string name)
    {
        var index = IndexOf(_bosses, name);
        if (index >= 0)
        {
            _bosses.RemoveAt(index);
            SaveBosses();
        }
    }

    public void AddOrRemoveBossList(string name)
    {
        var index = IndexOf(_bosses, name);
        if (index >= 0) _bosses.RemoveAt(index);
        else _bosses.Add(name);
        SaveBosses();
    }

    public static string SafeFileNamePart(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var result = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            result.Append(ch switch
            {
                '/' => '{', '\\' => '}', ':' => ';', '*' => '@', '?' => '!',
                '"' => '~', '<' => '(', '>' => ')', '|' => '-', _ => ch
            });
        }
        return result.ToString();
    }

    public static string ToDelphiText(IEnumerable<string> lines)
    {
        var materialized = lines.ToArray();
        return materialized.Length == 0 ? string.Empty : string.Join("\r\n", materialized) + "\r\n";
    }

    public static IReadOnlyList<string> ParseLines(string text)
    {
        if (text.Length == 0) return Array.Empty<string>();
        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var parts = normalized.Split('\n');
        if (parts.Length > 0 && parts[^1].Length == 0) Array.Resize(ref parts, parts.Length - 1);
        return parts;
    }

    private string GetPath(string pattern) => System.IO.Path.Combine(
        _host.RootPath,
        string.Format(System.Globalization.CultureInfo.InvariantCulture, pattern, _host.ServerName, _host.PluginUserName));

    private void EnsureConfigDirectory() => _host.EnsureDirectory(System.IO.Path.Combine(_host.RootPath, "Config"));

    private void RefreshPluginUserName()
    {
        if (!string.IsNullOrEmpty(_host.CurrentUserName))
            _host.PluginUserName = SafeFileNamePart(_host.CurrentUserName);
    }

    private void SyncBossGlobal() => _host.BossListChanged(ToDelphiText(_bosses));
    private void SyncMonsterGlobal() => _host.MonsterListChanged(ToDelphiText(_monsters));

    private MirConfigListEditResult EmptyName(string label)
    {
        _host.ShowMessage(label == "BOSS" ? "BOSS名不能为空" : "怪物名不能为空");
        return MirConfigListEditResult.EmptyName;
    }

    private MirConfigListEditResult DuplicateName(string label, bool adding)
    {
        var message = label == "BOSS"
            ? (adding ? "BOSS名已存在，添加失败" : "BOSS名已存在，修改失败")
            : (adding ? "怪物名已存在，添加失败" : "怪物名已存在，修改失败");
        _host.ShowMessage(message);
        return MirConfigListEditResult.DuplicateName;
    }

    private static bool IsValidIndex(int index, int count) => index >= 0 && index < count;

    private static Encoding CreateSystemAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int ansiCodePage = CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        if (ansiCodePage <= 0) ansiCodePage = 936;
        return Encoding.GetEncoding(ansiCodePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    private static bool ContainsOther(IReadOnlyList<string> values, string name, int currentIndex)
    {
        for (var i = 0; i < values.Count; i++)
            if (i != currentIndex && string.Equals(name, values[i], StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
    private static int IndexOf(IReadOnlyList<string> values, string name)
    {
        for (var i = 0; i < values.Count; i++)
            if (string.Equals(values[i], name, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }
}
