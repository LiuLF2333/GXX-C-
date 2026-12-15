using System;
using System.Collections.Generic;
using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Managed counterpart of TNationInfo. The Delphi record contains managed
/// strings, so it has no stable wire or disk layout to reproduce.
/// </summary>
public sealed class TNationInfo
{
    public string sName { get; set; } = string.Empty;
    public int nPeoples { get; set; }
    public string sRedHomeMap { get; set; } = string.Empty;
    public int nRedHomeX { get; set; }
    public int nRedHomeY { get; set; }
    public string sHomeMap { get; set; } = string.Empty;
    public int nHomeX { get; set; }
    public int nHomeY { get; set; }
    public string sKingName { get; set; } = string.Empty;
    public int nGold { get; set; }
    public ushort wBuilding { get; set; }
    public ushort wArm { get; set; }
    public ushort wEconomy { get; set; }
    public ushort wPolitics { get; set; }
    public ushort wContribution { get; set; }
    public byte btMaps { get; set; }
}

/// <summary>The player state used by the nation manager.</summary>
public interface INationMember
{
    ushort NationId { get; }
    string NationName { get; set; }
    bool BanNationChat { get; }
    void SendMessage(INationMember source, int messageId, int p1, int p2, int p3, int p4, string text);
}

/// <summary>Subset of TIniFile needed by Nations.pas.</summary>
public interface INationIni : IDisposable
{
    string ReadString(string section, string key, string defaultValue);
    int ReadInteger(string section, string key, int defaultValue);
    void WriteString(string section, string key, string value);
    void WriteInteger(string section, string key, int value);
}

/// <summary>Filesystem, global configuration and logging boundary for the M2 host.</summary>
public interface INationManagerHost
{
    string EnvironmentDirectory { get; }
    string DefaultRedHomeMap { get; }
    int DefaultRedHomeX { get; }
    int DefaultRedHomeY { get; }
    string DefaultHomeMap { get; }
    int DefaultHomeX { get; }
    int DefaultHomeY { get; }
    bool ShowNationMessagePrefix { get; }
    string NationMessagePrefix { get; }
    byte NationMessageForegroundColor { get; }
    byte NationMessageBackgroundColor { get; }
    int NationMessageId { get; }
    bool FileExists(string path);
    void EnsureDirectory(string path);
    bool RenameFile(string source, string destination);
    INationIni OpenIni(string path);
    void Log(string message);
}

/// <summary>
/// Port of the collection/configuration behavior in Nations.pas.
/// MAXNATIONCOUNT is 1000 in the source project's Grobal2.pas.
/// </summary>
public sealed class TNationManage
{
    public const int MAXNATIONCOUNT = 1000;

    private readonly INationManagerHost _host;
    private readonly List<INationMember?>[] _nationMembers = new List<INationMember?>[MAXNATIONCOUNT + 1];
    private readonly TNationInfo[] _nationConfig = new TNationInfo[MAXNATIONCOUNT + 1];
    private int _count;

    public TNationManage(INationManagerHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        for (int i = 1; i <= MAXNATIONCOUNT; i++)
        {
            _nationMembers[i] = new List<INationMember?>();
            _nationConfig[i] = new TNationInfo
            {
                sName = string.Empty,
                nPeoples = 0,
                sRedHomeMap = _host.DefaultRedHomeMap,
                nRedHomeX = _host.DefaultRedHomeX,
                nRedHomeY = _host.DefaultRedHomeY,
                sHomeMap = _host.DefaultHomeMap,
                nHomeX = _host.DefaultHomeX,
                nHomeY = _host.DefaultHomeY,
                sKingName = string.Empty
            };
        }
    }

    public int Count => _count;
    public TNationInfo? this[int index] => Get(index);

    public TNationInfo? Get(int index)
    {
        if (index < 1 || index > MAXNATIONCOUNT || _nationConfig[index].sName.Length == 0)
            return null;
        return _nationConfig[index];
    }

    public TNationInfo? GetNationInfo(string? nationName)
    {
        int index = GetNationIndex(nationName);
        return index == 0 ? null : _nationConfig[index];
    }

    public int GetNationIndex(string? nationName)
    {
        if (string.IsNullOrEmpty(nationName)) return 0;
        for (int i = 1; i <= MAXNATIONCOUNT; i++)
        {
            if (RecoveredSlices.Wave9_083_GroupItemNameComparisonPolicy.NamesEqual(
                    _nationConfig[i].sName, nationName))
                return i;
        }
        return 0;
    }

    public string GetNationName(INationMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        ushort nation = member.NationId;
        if (IsValidNation(nation) && _nationConfig[nation].sName.Length != 0)
        {
            AddMember(member);
            return _nationConfig[nation].sName;
        }
        return string.Empty;
    }

    public void AddMember(INationMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        if (!IsValidNation(member.NationId)) return;
        List<INationMember?> members = _nationMembers[member.NationId];
        if (!members.Exists(value => ReferenceEquals(value, member))) members.Add(member);
    }

    public void DeleteMember(INationMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        if (!IsValidNation(member.NationId)) return;
        List<INationMember?> members = _nationMembers[member.NationId];
        int index = members.FindIndex(value => ReferenceEquals(value, member));
        if (index >= 0) members.RemoveAt(index);
    }

    public bool IsMember(INationMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        return IsValidNation(member.NationId) &&
               _nationMembers[member.NationId].Exists(value => ReferenceEquals(value, member));
    }

    public void SendNationMsg(ushort nation, string message)
    {
        message ??= string.Empty;
        int checkCode = 0;
        try
        {
            if (!IsValidNation(nation)) return;
            if (_host.ShowNationMessagePrefix) message = _host.NationMessagePrefix + message;

            foreach (INationMember? member in _nationMembers[nation])
            {
                checkCode = 3;
                if (member is null) continue;
                checkCode = 4;
                // Preserve the source condition verbatim: messages are sent when BanNationChat is true.
                if (member.BanNationChat)
                {
                    checkCode = 5;
                    member.SendMessage(member, _host.NationMessageId, 0,
                        _host.NationMessageForegroundColor, _host.NationMessageBackgroundColor, 0, message);
                    checkCode = 6;
                }
            }
        }
        catch (Exception exception)
        {
            _host.Log($"[Exceptiion] TNationManage.SendNationMsg CheckCode: {checkCode} Msg = {message}");
            _host.Log(exception.Message);
        }
    }

    public void SaveConfig(ushort nation)
    {
        if (!IsValidNation(nation)) return;
        TNationInfo info = _nationConfig[nation];
        if (info.sName.Length == 0) return;
        string directory = GetNationDirectory();
        _host.EnsureDirectory(directory);
        using INationIni ini = _host.OpenIni(GetNationFile(info.sName));
        WriteNationInfo(ini, info);
    }

    public void SaveConfig()
    {
        for (int i = 1; i <= MAXNATIONCOUNT; i++)
            if (_nationConfig[i].sName.Length != 0)
                SaveConfig((ushort)i);
    }

    public void LoadConfig()
    {
        string namesFile = PathFor("Nations", "Nations.ini");
        if (!_host.FileExists(namesFile)) return;
        using (INationIni ini = _host.OpenIni(namesFile))
        {
            for (int i = 1; i <= MAXNATIONCOUNT; i++)
                _nationConfig[i].sName = ini.ReadString("Names", "NationalNames" + i.ToString(CultureInfo.InvariantCulture), string.Empty).Trim();
        }

        for (int i = 1; i <= MAXNATIONCOUNT; i++)
        {
            TNationInfo info = _nationConfig[i];
            if (info.sName.Length == 0) continue;
            string nationFile = GetNationFile(info.sName);
            if (!_host.FileExists(nationFile)) continue;
            _count++; // The Delphi implementation does not reset FCount on repeated LoadConfig calls.
            using INationIni ini = _host.OpenIni(nationFile);
            info.nPeoples = ini.ReadInteger("Info", "Peoples", 0);
            info.sRedHomeMap = ini.ReadString("Info", "RedHomeMap", _host.DefaultRedHomeMap);
            info.nRedHomeX = ini.ReadInteger("Info", "nRedHomeX", _host.DefaultRedHomeX);
            info.nRedHomeY = ini.ReadInteger("Info", "RedHomeY", _host.DefaultRedHomeY);
            info.sHomeMap = ini.ReadString("Info", "HomeMap", _host.DefaultHomeMap);
            info.nHomeX = ini.ReadInteger("Info", "HomeX", _host.DefaultHomeX);
            info.nHomeY = ini.ReadInteger("Info", "HomeY", _host.DefaultHomeY);
            info.sKingName = ini.ReadString("Info", "King", info.sKingName);
            info.nGold = ini.ReadInteger("Info", "Gold", 0);
            info.wBuilding = unchecked((ushort)ini.ReadInteger("Info", "Building", 0));
            info.wArm = unchecked((ushort)ini.ReadInteger("Info", "Arm", 0));
            info.wEconomy = unchecked((ushort)ini.ReadInteger("Info", "Economy", 0));
            info.wPolitics = unchecked((ushort)ini.ReadInteger("Info", "Politics", 0));
            info.wContribution = unchecked((ushort)ini.ReadInteger("Info", "Contribution", 0));
            info.btMaps = unchecked((byte)ini.ReadInteger("Info", "Maps", info.btMaps));
        }
    }

    public void RenameNationName(ushort nation, string newName)
    {
        newName ??= string.Empty;
        // Source exits even for a rename to the same name because the name is already present.
        if (GetNationIndex(newName) > 0) return;
        if (!IsValidNation(nation)) return;

        TNationInfo info = _nationConfig[nation];
        string oldName = info.sName;
        info.sName = newName;
        foreach (INationMember? member in _nationMembers[nation])
            if (member is not null) member.NationName = newName;

        _host.RenameFile(GetNationFile(oldName), GetNationFile(newName));
        SaveConfig();

        string namesFile = PathFor("Nations", "Nations.ini");
        if (_host.FileExists(namesFile))
        {
            using INationIni ini = _host.OpenIni(namesFile);
            for (int i = 1; i <= MAXNATIONCOUNT; i++)
                ini.WriteString("Names", "NationalNames" + i.ToString(CultureInfo.InvariantCulture), _nationConfig[i].sName);
        }
    }

    private bool IsValidNation(ushort nation) => nation >= 1 && nation <= MAXNATIONCOUNT;
    private string GetNationDirectory() => PathFor("Nations");
    private string GetNationFile(string name) => PathFor("Nations", name + ".ini");

    private string PathFor(params string[] segments)
    {
        string path = _host.EnvironmentDirectory;
        foreach (string segment in segments) path = Path.Combine(path, segment);
        return path;
    }

    private static void WriteNationInfo(INationIni ini, TNationInfo info)
    {
        ini.WriteInteger("Info", "Peoples", info.nPeoples);
        ini.WriteString("Info", "RedHomeMap", info.sRedHomeMap);
        ini.WriteInteger("Info", "nRedHomeX", info.nRedHomeX);
        ini.WriteInteger("Info", "RedHomeY", info.nRedHomeY);
        ini.WriteString("Info", "HomeMap", info.sHomeMap);
        ini.WriteInteger("Info", "HomeX", info.nHomeX);
        ini.WriteInteger("Info", "HomeY", info.nHomeY);
        ini.WriteString("Info", "King", info.sKingName);
        ini.WriteInteger("Info", "Gold", info.nGold);
        ini.WriteInteger("Info", "Building", info.wBuilding);
        ini.WriteInteger("Info", "Arm", info.wArm);
        ini.WriteInteger("Info", "Economy", info.wEconomy);
        ini.WriteInteger("Info", "Politics", info.wPolitics);
        ini.WriteInteger("Info", "Contribution", info.wContribution);
        ini.WriteInteger("Info", "Maps", info.btMaps);
    }
}
