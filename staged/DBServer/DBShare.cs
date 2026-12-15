// Port of GameOfGeeM2/DBServer/DBShare.pas.
// The database server's other Delphi units (RoleDB, PlugIn, TSortStringList, TGStringList,
// VCL sockets and JSocket) are not included here. Their integration points are represented
// by object/delegate members so this unit's configuration, routing, filtering and date logic
// remains independently usable. Bind GameCenterMessageSender to the host's WM_COPYDATA bridge.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.DBServer;

public enum MagicAttr { mtHum, mtHero, mtContinuous, mtDefense, mtAttack }
public enum ProgramType { tDBServer, tLoginSrv, tLogServer, tM2Server, tLoginGate, tLoginGate1, tSelGate, tSelGate1, tRunGate, tRunGate1, tRunGate2, tRunGate3, tRunGate4, tRunGate5, tRunGate6, tRunGate7 }

public sealed class MagicDb { public ushort MagicId { get; set; } public string Name { get; set; } = ""; public MagicAttr Attr { get; set; } }
public sealed class ModuleInfo { public object? Module { get; set; } public string ModuleName { get; set; } = ""; public string Address { get; set; } = ""; public string Buffer { get; set; } = ""; }
public sealed class RunGateInfo { public bool Enabled { get; set; } public string IP { get; set; } = ""; public ushort Port { get; set; } public ushort DBPort { get; set; } public int Level { get; set; } public uint LastResponseTick { get; set; } public bool IsConnect { get; set; } }
public sealed class RouteInfo
{
    public int GateCount { get; set; }
    public string SelectGateIP { get; set; } = "";
    public string[] GameGateIP { get; } = new string[8];
    public int[] GameGatePort { get; } = new int[8];
    public int[] GameGateDBPort { get; } = new int[8];
    public uint[] GameGateConnectTick { get; } = new uint[8];
    public int GameGateDisconnectCount { get; set; } = 1;
    public bool EnabledRunGate2List { get; set; }
    public List<RunGateInfo> RunGate2List { get; } = new();
}
public sealed class RunGateSession { public object? Socket { get; set; } public uint ReceiveTick { get; set; } public string RemoteAddr { get; set; } = ""; public int RemotePort { get; set; } }

public static class DBShare
{
    public const int RUNGATEMAXSESSION = 100, DBSUSETHREAD = 0, MIN_CHAR_NAME_LEN = 4, MAX_CHAR_NAME_LEN = 14;
    public static readonly string g_sUpDateTime = "更新日期: 2025/04/28", g_sProductName = "GxxM2数据库服务器 1.0", g_sProgram = "程序制作: GxxM2", g_sWebSite = "程序网站: http://www.gxxm2.com", g_sProgramName = "DBServer";
    public static string g_sFilePath = "";
    // External Delphi plug-in/database objects are intentionally opaque until their C# ports land.
    public static object? g_PlugInManage, g_RoleDB;
    public static int g_nVersion, g_nHumDataSize;
    public static string g_sDataDBFilePath = @".\FDB\", g_sBackupPath = @".\FDB\", g_sLogPath = @".\Log\";
    public static int g_nServerPort = 6000, g_nGatePort = 5100, g_nIDServerPort = 5600;
    public static string g_sServerAddr = "0.0.0.0", g_sGateAddr = "0.0.0.0", g_sIDServerAddr = "127.0.0.1", g_sServerName = "GeeM2";
    public static string g_sConfFileName = @".\Dbsrc.ini", g_sGateConfFileName = @".\!ServerInfo.txt", g_sGateListFileName = @".\!GateList.ini", g_sServerIPConfFileNmae = @".\!AddrTable.txt", g_sGateIDConfFileName = @".\SelectID.txt", g_sMapFile = "";
    public static bool g_boStartService, g_boRemoteClose, g_boSoftClose, g_boDynamicIPMode, g_boShowQuryChrLog, g_boRefRanking, g_boUseActiveRunGage, g_boShowBlockIPLog, g_boSqliteFastSave;
    public static bool g_boShowLogMsg = true, g_boCanRanking = true, g_boAutoRefRanking = true, g_boCanCreateHuman = true, g_boCanDeleteHuman = true, g_boCanGetBackDeleteHuman = true, g_boForbidNumberName, g_boForbidLetterName, g_boDenyChrName;
    public static int g_nRankingMinLevel = 20, g_nRankingMaxLevel = 500, g_nRankingCount = 100, g_nAutoRefRankingType, g_nRefRankingHour1, g_nRefRankingHour2, g_nRefRankingMinute1 = 5, g_nRefRankingMinute2 = 5, g_nCanDeleteHumanLowLevel = 45, g_nCreateChrNameCount = 20;
    public static int g_nWorkStatus, g_nCreateHumCount, g_nDeleteHumCount, g_nLoadHumCount, g_nSaveHumCount, g_nCreateHeroCount, g_nDeleteHeroCount, g_nLoadHeroCount, g_nSaveHeroCount, g_nDataSaveDBType;
    public static ushort g_wDataSaveDBPort = 3306;
    public static string g_sDataSaveDBServer = "", g_sDataSaveDBUser = "", g_sDataSaveDBPassword = "", g_sDataSaveDataBase = "";
    public static uint g_dwShowModuleTick, g_dwShowMainLogTick, g_dwAutoRefRankingTick, g_dwWorkStatusTick, g_RefRankingTick;
    public static DateTime g_TodayDate = DateTime.MinValue, g_RefDate = DateTime.MinValue;
    public static object? g_HumanRankList, g_WarriorRankList, g_WizardRankList, g_TaoistRankList, g_MasterRankList, g_HeroRankList, g_HeroWarriorRankList, g_HeroWizardRankList, g_HeroTaoistRankList;
    public static object? g_dwGameCenterHandle;
    // This callback is the explicit boundary for the Windows WM_COPYDATA operation in Delphi.
    public static Action<ushort, byte[]>? GameCenterMessageSender { get; set; }
    public static readonly List<string> g_MainLogMsgList = new();
    public static readonly List<string> g_DenyChrNameList = new(), g_ServerIPList = new(), g_FilterNewHumanNameTextList = new(), g_FilterRankingNameTextList = new(), g_FirstName = new(), g_LastName = new(), g_MagicListNames = new(), g_StdItemList = new();
    public static readonly List<(string Name, int Index)> g_MapList = new();
    public static readonly List<(string IP, int Id)> g_GateIDList = new();
    public static readonly List<MagicDb> g_MagicList = new();
    public static readonly List<ModuleInfo> g_ModuleList = new();
    public static readonly RouteInfo[] g_RouteInfo = Enumerable.Range(0, 20).Select(_ => new RouteInfo()).ToArray();
    public static readonly RunGateSession[] SessionRunGateArray = Enumerable.Range(0, RUNGATEMAXSESSION).Select(_ => new RunGateSession()).ToArray();
    private static readonly object LogLock = new(), RankingLock = new();
    private static readonly Random Randomizer = new();
    public static string g_sNowStartServer = "正在启动数据库服务器...", g_sNowStartServerOK = "数据库服务器启动完成...";

    private static uint Tick => unchecked((uint)Environment.TickCount);
    // Delphi's TIniFile and TStringList.SaveToFile use the process Windows
    // ANSI code page for these DBServer configuration files.  .NET's
    // Encoding.UTF8 default would corrupt legacy Chinese/ACP values.
    private static Encoding SystemAnsiEncoding()
    {
        int codePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : Encoding.Default.CodePage;
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        }
        catch (ArgumentException)
        {
            return Encoding.Default;
        }
    }

    private static uint Elapsed(uint then) => unchecked(Tick - then);
    private static bool TryInt(string s, int fallback, out int value) { if (!int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) value = fallback; return value != fallback || int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out _); }
    private static bool ParseInt(string s, int fallback, out int value) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) || (value = fallback) == fallback;
    private static bool IsIp(string value) => IPAddress.TryParse(value, out _);
    private static string[] SplitTokens(string s) => s.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);

    public static void UnLoadMagicList() => g_MagicList.Clear();
    public static void UnLoadStdItemList() => g_StdItemList.Clear();
    public static string GetStdItemName(int nPosition) => nPosition > 0 && nPosition <= g_StdItemList.Count ? g_StdItemList[nPosition - 1] : "";
    public static string GetMagicTypeString(MagicAttr attr) => attr switch { MagicAttr.mtHum => "人物技能", MagicAttr.mtHero => "英雄技能", MagicAttr.mtContinuous => "连击技能", MagicAttr.mtDefense or MagicAttr.mtAttack => "内功技能", _ => "" };
    public static string GetMagicName(ushort id, MagicAttr attr) => g_MagicList.FirstOrDefault(m => m.MagicId == id && m.Attr == attr)?.Name ?? "";
    public static ModuleInfo AddModule(ModuleInfo info) { var found = g_ModuleList.FirstOrDefault(m => ReferenceEquals(m.Module, info.Module)); if (found is not null) { CopyModule(found, info); return found; } var added = new ModuleInfo(); CopyModule(added, info); g_ModuleList.Add(added); return added; }
    public static void RemoveModule(object? module) => g_ModuleList.RemoveAll(m => ReferenceEquals(m.Module, module));
    public static void UpdateModule(ModuleInfo info) => AddModule(info);
    private static void CopyModule(ModuleInfo target, ModuleInfo source) { target.Module = source.Module; target.ModuleName = source.ModuleName; target.Address = source.Address; target.Buffer = source.Buffer; }
    public static object? GetRankingList(int page, int type) => page switch { 0 => type switch { 0 => g_HumanRankList, 1 => g_WarriorRankList, 2 => g_WizardRankList, 3 => g_TaoistRankList, _ => null }, 1 => type switch { 0 => g_HeroRankList, 1 => g_HeroWarriorRankList, 2 => g_HeroWizardRankList, 3 => g_HeroTaoistRankList, _ => null }, 2 => g_MasterRankList, _ => null };
    public static bool CheckServerIP(string ip) => g_ServerIPList.Any(v => string.Equals(ip, v, StringComparison.OrdinalIgnoreCase));
    public static bool LoadChrNameList(string file) { if (!File.Exists(file)) return false; g_DenyChrNameList.Clear(); g_DenyChrNameList.AddRange(File.ReadAllLines(file, SystemAnsiEncoding()).Where(v => !IsDelphiTrimEmpty(v))); return true; }
    private static bool IsDelphiTrimEmpty(string value) { int first = 0, last = value.Length - 1; while (first <= last && value[first] <= '\u0020') first++; while (last >= first && value[last] <= '\u0020') last--; return first > last; }

    // Small BCL-only INI reader/writer. Values and section/key names are ordinal-ignore-case like TIniFile.
    private sealed class Ini
    {
        private readonly string path; private readonly Dictionary<string, Dictionary<string, string>> data = new(StringComparer.OrdinalIgnoreCase);
        public Ini(string file) { path = file; if (File.Exists(file)) { string section = ""; foreach (var raw in File.ReadAllLines(file, SystemAnsiEncoding())) { var line = raw.Trim(); if (line.Length == 0 || line[0] is ';' or '#') continue; if (line[0] == '[' && line.EndsWith(']')) { section = line[1..^1].Trim(); if (!data.ContainsKey(section)) data[section] = new(StringComparer.OrdinalIgnoreCase); continue; } int eq = line.IndexOf('='); if (eq >= 0) { if (!data.ContainsKey(section)) data[section] = new(StringComparer.OrdinalIgnoreCase); data[section][line[..eq].Trim()] = line[(eq + 1)..].Trim(); } } } }
        private string? Get(string s, string k) => data.TryGetValue(s, out var values) && values.TryGetValue(k, out var value) ? value : null;
        public string ReadString(string s, string k, string d) => Get(s, k) ?? d;
        public int ReadInteger(string s, string k, int d) => int.TryParse(Get(s, k), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : d;
        public bool ReadBool(string s, string k, bool d) => bool.TryParse(Get(s, k), out var b) ? b : (int.TryParse(Get(s, k), out var n) ? n != 0 : d);
        private void Put(string s, string k, string v) { if (!data.TryGetValue(s, out var values)) data[s] = values = new(StringComparer.OrdinalIgnoreCase); values[k] = v; }
        public void WriteString(string s, string k, string v) => Put(s, k, v);
        public void WriteInteger(string s, string k, int v) => Put(s, k, v.ToString(CultureInfo.InvariantCulture));
        public void WriteBool(string s, string k, bool v) => Put(s, k, v ? "True" : "False");
        public void EraseSection(string s) => data.Remove(s);
        public IEnumerable<string> ReadSectionValues(string s) => data.TryGetValue(s, out var v) ? v.Select(p => p.Key + "=" + p.Value).ToArray() : Array.Empty<string>();
        public void Save() { var b = new StringBuilder(); foreach (var section in data) { if (section.Key.Length > 0) b.Append('[').Append(section.Key).AppendLine("]"); foreach (var pair in section.Value) b.Append(pair.Key).Append('=').AppendLine(pair.Value); b.AppendLine(); } var dir = Path.GetDirectoryName(Path.GetFullPath(path)); if (dir is not null) Directory.CreateDirectory(dir); File.WriteAllText(path, b.ToString(), SystemAnsiEncoding()); }
        public void Dispose() => Save();
    }

    public static void SaveServerInfo()
    {
        var lines = new List<string>();
        foreach (var r in g_RouteInfo) if (r.GateCount > 0) { var s = new StringBuilder(r.SelectGateIP).Append('\t'); for (int j = 0; j < r.GateCount && j < 8; j++) s.Append(r.GameGateIP[j]).Append('\t').Append(r.GameGatePort[j]).Append('\t'); lines.Add(s.ToString()); }
        File.WriteAllLines(g_sGateConfFileName, lines, SystemAnsiEncoding());
        var ini = new Ini(g_sGateListFileName);
        for (int i = 0; i < g_RouteInfo.Length; i++) { var r = g_RouteInfo[i]; string section = "GateDBPort" + i; ini.EraseSection(section); if (r.GateCount == 0) continue; for (int j = 0; j < r.GateCount && j < 8; j++) ini.WriteInteger(section, (j + 1).ToString(), r.GameGateDBPort[j]); ini.WriteBool("setup", "enable" + i, r.EnabledRunGate2List); ini.WriteInteger("setup", "count" + i, r.GameGateDisconnectCount); string list = "list" + i; ini.EraseSection(list); for (int j = 0; j < r.RunGate2List.Count; j++) { var g = r.RunGate2List[j]; ini.WriteString(list, j.ToString(), $"{(g.Enabled ? 1 : 0)}\t{g.IP}\t{g.Port}\t{g.Level}\t{g.DBPort}"); } }
        ini.Dispose();
    }

    public static void LoadServerInfo()
    {
        foreach (var r in g_RouteInfo) { r.GateCount = 0; r.SelectGateIP = ""; Array.Clear(r.GameGateIP); Array.Clear(r.GameGatePort); Array.Clear(r.GameGateDBPort); Array.Clear(r.GameGateConnectTick); r.GameGateDisconnectCount = 1; r.EnabledRunGate2List = false; r.RunGate2List.Clear(); }
        if (!File.Exists(g_sGateConfFileName)) { try { File.WriteAllText(g_sGateConfFileName, "127.0.0.1 127.0.0.1 7200" + Environment.NewLine, SystemAnsiEncoding()); } catch { } }
        if (File.Exists(g_sGateConfFileName)) { int route = 0; foreach (var raw in File.ReadAllLines(g_sGateConfFileName, SystemAnsiEncoding())) { var line = raw.Trim(); if (line.Length == 0 || line[0] == ';') continue; var tokens = SplitTokens(line); if (tokens.Length < 2 || route >= g_RouteInfo.Length) continue; var r = g_RouteInfo[route++]; r.SelectGateIP = tokens[0]; for (int n = 1, gate = 0; n + 1 < tokens.Length && gate < 8; n += 2, gate++) { r.GameGateIP[gate] = tokens[n]; ParseInt(tokens[n + 1], 0, out r.GameGatePort[gate]); r.GateCount++; } } }
        if (File.Exists(g_sGateListFileName)) { var ini = new Ini(g_sGateListFileName); for (int i = 0; i < g_RouteInfo.Length; i++) { var r = g_RouteInfo[i]; for (int j = 0; j < r.GateCount; j++) r.GameGateDBPort[j] = ini.ReadInteger("GateDBPort" + i, (j + 1).ToString(), 0); r.EnabledRunGate2List = ini.ReadBool("setup", "enable" + i, false); r.GameGateDisconnectCount = ini.ReadInteger("setup", "count" + i, 1); if (r.GameGateDisconnectCount is < 1 or > 8) r.GameGateDisconnectCount = 1; foreach (var entry in ini.ReadSectionValues("list" + i)) { int eq = entry.IndexOf('='); var value = eq >= 0 ? entry[(eq + 1)..] : entry; var p = SplitTokens(value); if (p.Length < 5 || !IsIp(p[1]) || !ParseInt(p[2], 0, out var port) || port is < 1 or > 65535) continue; ParseInt(p[0], 0, out var enabled); ParseInt(p[4], 0, out var dbport); ParseInt(p[3], 0, out var level); r.RunGate2List.Add(new RunGateInfo { Enabled = enabled > 0, IP = p[1], Port = (ushort)port, DBPort = (ushort)Math.Clamp(dbport, 0, 65535), Level = level, LastResponseTick = Tick }); } r.RunGate2List.Sort((a,b) => b.Level.CompareTo(a.Level)); } }
        var conf = new Ini(g_sConfFileName); g_sMapFile = conf.ReadString("Setup", "MapFile", g_sMapFile);
        g_MapList.Clear(); if (File.Exists(g_sMapFile)) foreach (var line in File.ReadLines(g_sMapFile, SystemAnsiEncoding())) { if (!line.StartsWith('[')) continue; int close = line.IndexOf(']'); if (close < 0) continue; var name = line[1..close]; var tokens = SplitTokens(name); int index = tokens.Length > 1 && int.TryParse(tokens[^1], out var parsed) ? parsed : 0; g_MapList.Add((name, index)); }
    }
    public static void LoadGateID() { g_GateIDList.Clear(); if (!File.Exists(g_sGateIDConfFileName)) return; foreach (var line in File.ReadLines(g_sGateIDConfFileName, SystemAnsiEncoding())) { if (line.Length == 0 || line[0] == ';') continue; var p = SplitTokens(line); if (p.Length >= 2 && ParseDelphiInt32OrDefault(p[0], -1) is int id && id >= 0) g_GateIDList.Add((p[1], id)); } }
    private static int ParseDelphiInt32OrDefault(string? text, int fallback)
    {
        ReadOnlySpan<char> value = (text ?? string.Empty).AsSpan();
        while (!value.IsEmpty && value[0] == ' ') value = value[1..];
        if (value.IsEmpty) return fallback;
        bool negative = false;
        if (value[0] is '+' or '-') { negative = value[0] == '-'; value = value[1..]; if (value.IsEmpty || value[0] is '+' or '-') return fallback; }
        bool hexadecimal = false;
        if (value[0] == '$') { hexadecimal = true; value = value[1..]; }
        else if (value.Length >= 2 && value[0] == '0' && value[1] is 'x' or 'X') { hexadecimal = true; value = value[2..]; }
        else if (value[0] is 'x' or 'X') { hexadecimal = true; value = value[1..]; }
        if (value.IsEmpty) return fallback;
        if (hexadecimal)
        {
            if (!uint.TryParse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint raw)) return fallback;
            int signed = unchecked((int)raw);
            return negative ? unchecked(-signed) : signed;
        }
        if (!uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out uint magnitude)) return fallback;
        if (negative) return magnitude <= 0x80000000u ? unchecked((int)-(long)magnitude) : fallback;
        return magnitude <= int.MaxValue ? (int)magnitude : fallback;
    }
    public static int GetGateID(string ip) => g_GateIDList.FirstOrDefault(x => x.IP == ip).Id;
    public static void LoadIPTable() { if (!File.Exists(g_sServerIPConfFileNmae)) { g_ServerIPList.Add("127.0.0.1"); try { File.WriteAllLines(g_sServerIPConfFileNmae, g_ServerIPList, SystemAnsiEncoding()); } catch { } } else { g_ServerIPList.Clear(); try { g_ServerIPList.AddRange(File.ReadAllLines(g_sServerIPConfFileNmae, SystemAnsiEncoding())); } catch { MainOutMessage("加载IP列表文件 " + g_sServerIPConfFileNmae + " 出错！！！"); } } }
    public static string GateRouteIP(string gateIp, ref int port) { port = 0; var r = g_RouteInfo.FirstOrDefault(x => x.SelectGateIP == gateIp); if (r is null || r.GateCount <= 0) return ""; int i = Randomizer.Next(r.GateCount); port = r.GameGatePort[i]; return r.GameGateIP[i]; }
    public static bool CheckActiveRunGate(string gateIp, int port) => SessionRunGateArray.Any(s => s.Socket is not null && string.Equals(s.RemoteAddr, gateIp, StringComparison.OrdinalIgnoreCase) && s.RemotePort == port && Elapsed(s.ReceiveTick) <= 2500);
    public static string GateActiveRouteIP(string gateIp, ref int port)
    {
        port = 0; var r = g_RouteInfo.FirstOrDefault(x => x.SelectGateIP == gateIp); if (r is null) return "";
        var active = Enumerable.Range(0, r.GateCount).Where(i => Elapsed(r.GameGateConnectTick[i]) <= 3000).ToList(); string result = "";
        if (active.Count == 0 && !r.EnabledRunGate2List) return result;
        if (active.Count > 0) { int i = active[Randomizer.Next(active.Count)]; result = r.GameGateIP[i]; port = r.GameGatePort[i]; }
        if (r.EnabledRunGate2List && r.GateCount - active.Count >= r.GameGateDisconnectCount && r.RunGate2List.Count > 0) { int maxLevel = r.RunGate2List[0].Level; var candidates = new List<int>(); for (int i = 0; i < r.RunGate2List.Count; i++) { var g = r.RunGate2List[i]; if (!g.Enabled) continue; if (g.Level == maxLevel) { if (Elapsed(g.LastResponseTick) <= 3000) candidates.Add(i); } else if (candidates.Count > 0) break; else { maxLevel = g.Level; if (Elapsed(g.LastResponseTick) <= 3000) candidates.Add(i); } } if (candidates.Count > 0) { var g = r.RunGate2List[candidates[Randomizer.Next(candidates.Count)]]; result = g.IP; port = g.Port; } }
        return result;
    }
    public static int GetMapIndex(string map) => g_MapList.FirstOrDefault(x => x.Name == map).Index;
    public static void LoadConfig_DataSaveDB() { var c = new Ini(g_sConfFileName); g_nDataSaveDBType = c.ReadInteger("DataSaveDB", "DataSaveDBType", g_nDataSaveDBType); g_sDataSaveDBServer = c.ReadString("DataSaveDB", "DataSaveDBServer", g_sDataSaveDBServer); g_wDataSaveDBPort = (ushort)Math.Clamp(c.ReadInteger("DataSaveDB", "DataSaveDBPort", g_wDataSaveDBPort), 0, 65535); g_sDataSaveDBUser = c.ReadString("DataSaveDB", "DataSaveDBUser", g_sDataSaveDBUser); g_sDataSaveDBPassword = c.ReadString("DataSaveDB", "DataSaveDBPassword", g_sDataSaveDBPassword); g_sDataSaveDataBase = c.ReadString("DataSaveDB", "DataSaveDataBase", g_sDataSaveDataBase); }
    public static void LoadConfig()
    {
        var c = new Ini(g_sConfFileName);
        g_sDataDBFilePath = c.ReadString("DB", "Dir", g_sDataDBFilePath); g_sBackupPath = c.ReadString("DB", "Backup", g_sBackupPath); g_sLogPath = c.ReadString("DB", "LogDir", g_sLogPath);
        g_nServerPort = c.ReadInteger("Setup", "ServerPort", g_nServerPort); g_sServerAddr = c.ReadString("Setup", "ServerAddr", g_sServerAddr); g_nGatePort = c.ReadInteger("Setup", "GatePort", g_nGatePort); g_sGateAddr = c.ReadString("Setup", "GateAddr", g_sGateAddr); g_sIDServerAddr = c.ReadString("Server", "IDSAddr", g_sIDServerAddr); g_nIDServerPort = c.ReadInteger("Server", "IDSPort", g_nIDServerPort); g_sServerName = c.ReadString("Setup", "ServerName", g_sServerName);
        g_boCanCreateHuman = c.ReadBool("Setup", "CanCreateHuman", g_boCanCreateHuman); g_boCanDeleteHuman = c.ReadBool("Setup", "CanDeleteHuman", g_boCanDeleteHuman); g_boCanGetBackDeleteHuman = c.ReadBool("Setup", "CanGetBackDeleteHuman", g_boCanGetBackDeleteHuman); g_nCanDeleteHumanLowLevel = c.ReadInteger("Setup", "CanDeleteHumanLowLevel", g_nCanDeleteHumanLowLevel); g_boForbidNumberName = c.ReadBool("Setup", "ForbidNumberName", g_boForbidNumberName); g_boForbidLetterName = c.ReadBool("Setup", "ForbidLetterName", g_boForbidLetterName); g_boDenyChrName = c.ReadBool("Setup", "DenyChrName", g_boDenyChrName); g_nCreateChrNameCount = c.ReadInteger("Setup", "CreateChrNameCount", g_nCreateChrNameCount);
        if (g_nCreateChrNameCount < 1) { g_nCreateChrNameCount = 1; c.WriteInteger("Setup", "CreateChrNameCount", 1); }
        int dynamic = c.ReadInteger("Setup", "DynamicIPMode", -1); if (dynamic < 0) c.WriteBool("Setup", "DynamicIPMode", g_boDynamicIPMode); else g_boDynamicIPMode = dynamic == 1;
        g_boCanRanking = c.ReadBool("Setup", "CanRanking", g_boCanRanking); g_boAutoRefRanking = c.ReadBool("Setup", "AutoRefRanking", g_boAutoRefRanking); g_nRankingCount = c.ReadInteger("Setup", "gRankingCount", g_nRankingCount); g_nRankingMinLevel = c.ReadInteger("Setup", "RankingMinLevel", g_nRankingMinLevel); g_nRankingMaxLevel = c.ReadInteger("Setup", "RankingMaxLevel", g_nRankingMaxLevel); g_nRefRankingHour1 = c.ReadInteger("Setup", "RefRankingHour1", g_nRefRankingHour1); g_nRefRankingHour2 = c.ReadInteger("Setup", "RefRankingHour2", g_nRefRankingHour2); g_nRefRankingMinute1 = c.ReadInteger("Setup", "RefRankingMinute1", g_nRefRankingMinute1); g_nRefRankingMinute2 = c.ReadInteger("Setup", "RefRankingMinute2", g_nRefRankingMinute2); g_nAutoRefRankingType = c.ReadInteger("Setup", "AutoRefRankingType", g_nAutoRefRankingType); g_boUseActiveRunGage = c.ReadBool("Setup", "UseActiveRunGage", g_boUseActiveRunGage); g_boShowBlockIPLog = c.ReadBool("Setup", "ShowBlockIPLog", g_boShowBlockIPLog);
        int sqliteFastSave = c.ReadInteger("Setup", "SqliteFastSave", -1);
        if (sqliteFastSave < 0) c.WriteBool("Setup", "SqliteFastSave", g_boSqliteFastSave);
        g_boSqliteFastSave = c.ReadBool("Setup", "SqliteFastSave", g_boSqliteFastSave); c.Dispose();
        LoadIPTable(); LoadGateID(); LoadServerInfo(); LoadChrNameList("DenyChrName.txt");
        LoadOrCreate(Path.Combine(g_sFilePath, "FilterNewHumanNameString.txt"), g_FilterNewHumanNameTextList, " ", "\t"); LoadOrCreate(Path.Combine(g_sFilePath, "FilterRankingNameString.txt"), g_FilterRankingNameTextList, "GM", "管理"); LoadOrCreate(Path.Combine(g_sFilePath, "FirstName.txt"), g_FirstName, "姓"); LoadOrCreate(Path.Combine(g_sFilePath, "LastName.txt"), g_LastName, "名");
    }
    private static void LoadOrCreate(string path, List<string> list, params string[] defaults) { if (!File.Exists(path)) { list.AddRange(defaults); File.WriteAllLines(path, list, SystemAnsiEncoding()); } else try { list.Clear(); list.AddRange(File.ReadAllLines(path, SystemAnsiEncoding())); } catch { } }

    public static int GetCodeMsgSize(double x) => unchecked((int)Math.Truncate(x) + (Math.Floor(x) < x ? 1 : 0));
    public static bool CheckDenyChrName(string name) => !g_DenyChrNameList.Any(v => string.Equals(name, v, StringComparison.OrdinalIgnoreCase));
    public static bool CheckFilterNewHumanChrName(string name) { var upper = name.ToUpperInvariant(); return upper.Contains('\u0001') || upper.Contains('\u00ff') || g_FilterNewHumanNameTextList.Any(v => upper.Contains(v.ToUpperInvariant(), StringComparison.Ordinal)); }
    public static bool CheckFilterRankingChrName(string name) => name.Contains('\u0001') || name.Contains('\u00ff') || g_FilterRankingNameTextList.Any(name.Contains);
    public static bool CheckNumberName(string name) => name.Any(c => c is >= '0' and <= '9');
    public static bool CheckLetterName(string name) => name.All(c => char.ToUpperInvariant(c) is >= 'A' and <= 'Z');
    private const string CaseFilter = "ΑΒΓΔΕΖΗΘΙΚΛΜΝΞΟΠΡΣΤΥΦΧΨΩЁАБВГДЕЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯⅠⅡⅢⅣⅤⅥⅦⅧⅨⅩⅪⅫＡＢＣＤＥＦＧＨＩＪＫＬＭＮＯＰＱＲＳＴＵＶＷＸＹＺμńňɑαβγδεζηθικλνξοπρστυφχψωабвгдежзийклмнопрстуфхцчшщъыьэюяёⅰⅱⅲⅳⅴⅵⅶⅷⅸⅹａｂｃｄｅｆｇｈｉｊｋｌｍｎｏｐｑｒｓｔｕｖｗｘｙｚ";
    public static bool CheckCanCaseChar(string name) => !name.Any(CaseFilter.Contains);
    // Delphi AnsiString is code-page-sensitive. This byte overload preserves its original byte-level rule exactly.
    public static bool CheckChrName(ReadOnlySpan<byte> bytes) { byte first = 0; bool two = false; foreach (byte ch in bytes) { if (two) { if (!((first <= 0xF7 && ch >= 0x40 && ch <= 0xFE) || (first > 0xF7 && ch >= 0x40 && ch <= 0xA0))) return false; two = false; } else if (ch >= 0x81 && ch <= 0xFE) { two = true; first = ch; } else if (!(ch is >= (byte)'0' and <= (byte)'9' or >= (byte)'a' and <= (byte)'z' or >= (byte)'A' and <= (byte)'Z')) return false; } return !two; }
    // String overload treats each UTF-16 code unit as its corresponding legacy byte; callers holding encoded data should use the byte overload.
    public static bool CheckChrName(string name) { var bytes = new byte[name.Length]; for (int i=0;i<name.Length;i++) { if (name[i] > 255) return false; bytes[i] = (byte)name[i]; } return CheckChrName(bytes) && CheckCanCaseChar(name); }
    private const string SpecialFilter = " /@?'\"\\.,:;`~!#$%^&*()-_+|[]{}";
    public static bool CheckSpecialChar(string name) => !name.Any(SpecialFilter.Contains);
    public static void MainOutMessage(string message) { if (!g_boShowLogMsg) return; lock (LogLock) g_MainLogMsgList.Add("[" + DateTime.Now.ToString(CultureInfo.CurrentCulture) + "] " + message); }
    public static void SendGameCenterMsg(ushort ident, string message) { if (GameCenterMessageSender is null) throw new InvalidOperationException("Bind GameCenterMessageSender to the host WM_COPYDATA implementation."); GameCenterMessageSender(ident, LegacyAnsiEncoding.GetBytes(message + "\0")); }
    private static Encoding LegacyAnsiEncoding
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return Encoding.Default;
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(checked((int)GetACP()), EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
    public static void InitRouteInfo() { /* RouteInfo owns managed lists and is initialized with the static array. */ }
    public static void FinalRouteInfo() { foreach (var r in g_RouteInfo) r.RunGate2List.Clear(); }
    public static int Date2MyDate(DateTime dt) => dt.Year * 10000 + dt.Month * 100 + dt.Day;
    public static DateTime MyDate2Date(int dt) { if (dt <= 10000000) return DateTime.FromOADate(0); int y = dt / 10000, m = dt / 100 % 100, d = dt % 100; try { return new DateTime(y, m, d); } catch (ArgumentOutOfRangeException) { return DateTime.FromOADate(0); } }
}
