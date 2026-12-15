using System.Diagnostics;
using System.Text;

namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>INI reads used by the original GameCenter GShare.LoadConfig routine.</summary>
public interface IGShareIniReader
{
    string ReadString(string section, string key, string defaultValue);
    int ReadInteger(string section, string key, int defaultValue);
    bool ReadBool(string section, string key, bool defaultValue);
}

/// <summary>Native process boundary; callers should implement this with Process/Win32 as needed.</summary>
public interface IGameCenterProcessHost
{
    uint Start(string commandLine, string currentDirectory, out GameProcessInformation processInformation);
    bool Terminate(nint processHandle, out int lastError);
    void Sleep(uint milliseconds);
}

public readonly record struct GameProcessInformation(nint ProcessHandle, nint ThreadHandle,
    uint ProcessId = 0, uint ThreadId = 0);

public interface IGameCenterWindowMessageHost
{
    void SendCopyData(ulong windowHandle, uint windowParameter, ReadOnlyMemory<byte> ansiPayload);
}

public sealed class GameProgram
{
    public bool GetStart { get; set; }
    public bool Restart { get; set; }
    public bool Minimize { get; set; }
    public byte StartStatus { get; set; }
    public string ProgramFile { get; set; } = string.Empty;
    public string Directory { get; set; } = string.Empty;
    public nint ProcessHandle { get; set; }
    public nint ThreadHandle { get; set; }
    public uint ProcessId { get; set; }
    public uint ThreadId { get; set; }
    public ulong MainFormHandle { get; set; }
    public int MainFormX { get; set; }
    public int MainFormY { get; set; }
}

public sealed class RunGateConfig
{
    public bool GetStart { get; set; }
    public string GateAddress { get; set; } = "0.0.0.0";
    public int GatePort { get; set; }
    public int DbPort { get; set; }
}

/// <summary>
/// Port of the active configuration surface in GameCenter/GShare.pas. The legacy unit is
/// primarily a global-variable bag shared by the VCL control panel. This managed equivalent
/// groups those values but preserves the active Config.ini section/key names, defaults,
/// eight-gateway port mappings, and the original RunProgram/StopProgram return behavior.
/// Database, VCL, process handles, and WM_COPYDATA are explicit host boundaries.
/// </summary>
public sealed class GameCenterConfig
{
    public const int MaxRunGateCount = 8;
    public const string DefaultGameName = "BmM2";
    public const string DefaultNoticeUrl = "http://www.13m2.com";
    public const string CaptionResource = "引擎控制台";
    public const string GameListResource = "BmM2|BmM2|127.0.0.1|7000|http://www.13m2.com";
    public const string VersionResource = "软件名称: BmM2反外挂数据引擎控制台";
    public const string ConfigFile = @".\Config.ini";
    public string GameName { get; set; } = DefaultGameName;
    public string GameDirectory { get; set; } = @"D:\MirServer\";
    public string ExternalIpAddress { get; set; } = "192.168.0.1";
    public string ExternalNetComIpAddress { get; set; } = "192.168.100.1";
    public string AllIpAddress { get; set; } = "0.0.0.0";
    public string LocalIpAddress { get; set; } = "127.0.0.1";
    public string LocalIpAddress1 { get; set; } = "127.0.0.2";
    public bool EmbeddedWindow { get; set; }
    public bool UseSqliteDb { get; set; }
    public string HeroDbName { get; set; } = "HeroDB";
    public string SqliteDbName { get; set; } = @"D:\MirServer\Mud2\DB\BmM2.db";
    public int StopTimeout { get; set; } = 10_000;
    public int DataSaveDbType { get; set; }
    public string DataSaveDbServer { get; set; } = string.Empty;
    public int DataSaveDbPort { get; set; } = 3306;
    public string DataSaveDbUser { get; set; } = string.Empty;
    public string DataSaveDbPassword { get; set; } = string.Empty;
    public string DataSaveDatabase { get; set; } = string.Empty;
    public int EditionId { get; set; }
    public int AreaId { get; set; }
    public bool DoubleLineMode { get; set; }
    public bool DynamicIpMode { get; set; }
    public int AutoStartDelayTime { get; set; } = 60;
    public bool AutoStartServer { get; set; }
    public string OldGameDirectory { get; set; } = string.Empty;
    public bool HeroDatabaseOk { get; set; }
    public int FormIndex { get; set; }
    public string StartGameButtonText { get; set; } = "启动游戏服务器(&S)";
    public string StopGameButtonText { get; set; } = "停止游戏服务器(&T)";
    public string CancelStartButtonText { get; set; } = "中止启动游戏服务器(&T)";
    public string CancelStopButtonText { get; set; } = "中止停止游戏服务器(&T)";
    public int LimitOnlineUser { get; set; } = 10_000;

    // These values are exposed because the original unit is a shared global state bag.
    // Most are consumed by UI/other units rather than LoadConfig in this file.
    public string DbServerProgramFile { get; set; } = "DBServer.exe";
    public string DbServerDirectory { get; set; } = "DBServer\\";
    public string DbServerConfigFile { get; set; } = "dbsrc.ini";
    public string DbServerAddress { get; set; } = "127.0.0.1";
    public string DbServerIdsAddress { get; set; } = "127.0.0.1";
    public int DbServerIdsPort { get; set; } = 5600;
    public int DbServerConfigInterval { get; set; } = 1000;
    public int DbServerConfigLevel1 { get; set; } = 1;
    public int DbServerConfigLevel2 { get; set; } = 7;
    public int DbServerConfigLevel3 { get; set; } = 14;
    public int DbServerConfigDay1 { get; set; } = 7;
    public int DbServerConfigDay2 { get; set; } = 62;
    public int DbServerConfigDay3 { get; set; } = 124;
    public string DbServerConfigDirectory { get; set; } = "FDB\\";
    public string DbServerConfigIdDirectory { get; set; } = "FDB\\";
    public string DbServerConfigHumanDirectory { get; set; } = "FDB\\";
    public string DbServerConfigFeeDirectory { get; set; } = "FDB\\";
    public string DbServerConfigBackupDirectory { get; set; } = "Backup\\";
    public string DbServerConfigConnectDirectory { get; set; } = "Connection\\";
    public string DbServerConfigLogDirectory { get; set; } = "Log\\";
    public string DbServerMapFile { get; set; } = "Mir200\\Envir\\MapInfo.txt";
    public bool DbServerViewHackMessages { get; set; }
    public string DbServerAddressTableFile { get; set; } = "!addrtable.txt";
    public string DbServerGateListFile { get; set; } = "!GateList.ini";
    public string DbServerServerInfoFile { get; set; } = "!serverinfo.txt";
    public bool DbServerDisableAutoGame { get; set; }

    public string LoginServerProgramFile { get; set; } = "LoginSrv.exe";
    public string LoginServerDirectory { get; set; } = "LoginSrv\\";
    public string LoginServerConfigFile { get; set; } = "Logsrv.ini";
    public string LoginServerAddress { get; set; } = "127.0.0.1";
    public int LoginServerReadyServers { get; set; }
    public bool LoginServerEnableMakingId { get; set; } = true;
    public bool LoginServerEnableTrial { get; set; }
    public bool LoginServerTestServer { get; set; } = true;
    public string LoginServerIdDirectory { get; set; } = "IDDB\\";
    public string LoginServerFeedIdList { get; set; } = "FeedIDList.txt";
    public string LoginServerFeedIpList { get; set; } = "FeedIPList.txt";
    public string LoginServerCountLogDirectory { get; set; } = "CountLog\\";
    public string LoginServerWebLogDirectory { get; set; } = "GameWFolder\\";
    public string LoginServerCharacterLogDirectory { get; set; } = "ChrLog\\";
    public string LoginServerIdLogDirectory { get; set; } = "IDLogDir\\";
    public string LoginServerAddressTableFile { get; set; } = "!addrtable.txt";
    public string LoginServerServerAddressFile { get; set; } = "!serveraddr.txt";
    public string LoginServerUserLimitFile { get; set; } = "!UserLimit.txt";

    public string LogServerProgramFile { get; set; } = "LogDataServer.exe";
    public string LogServerDirectory { get; set; } = "LogServer\\";
    public string LogServerConfigFile { get; set; } = "LogData.ini";
    public string LogServerBaseDirectory { get; set; } = "BaseDir\\";
    public string LogServerAddress { get; set; } = "127.0.0.1";

    public string M2ServerProgramFile { get; set; } = "M2Server.exe";
    public string M2ServerDirectory { get; set; } = "Mir200\\";
    public string M2ServerConfigFile { get; set; } = "!setup.txt";
    public string M2ServerAbuseFile { get; set; } = "!abuse.txt";
    public string M2ServerRunAddressFile { get; set; } = "!runaddr.txt";
    public string M2ServerServerTableFile { get; set; } = "!servertable.txt";
    public int M2ServerNumber { get; set; }
    public int M2ServerIndex { get; set; }
    public bool M2ServerVenture { get; set; }
    public bool M2ServerTest { get; set; } = true;
    public bool M2ServerServiceMode { get; set; }
    public bool M2ServerNonPk { get; set; }
    public string M2ServerAddress { get; set; } = "127.0.0.1";
    public string M2ServerBaseDirectory { get; set; } = "Share\\";
    public string M2ServerGuildDirectory { get; set; } = "GuildBase\\Guilds\\";
    public string M2ServerGuildFile { get; set; } = "GuildBase\\Guildlist.txt";
    public string M2ServerVentureDirectory { get; set; } = "ShareV\\";
    public string M2ServerConsoleLogDirectory { get; set; } = "ConLog\\";
    public string M2ServerLogDirectory { get; set; } = "Log\\";
    public string M2ServerCastleDirectory { get; set; } = "Castle\\";
    public string M2ServerEnvironmentDirectory { get; set; } = "Envir\\";
    public string M2ServerMapDirectory { get; set; } = "Map\\";
    public string M2ServerNoticeDirectory { get; set; } = "Notice\\";
    public string M2ServerBoxDirectory { get; set; } = "Envir\\Boxs\\";
    public string M2ServerCastleFile { get; set; } = "Castle\\List.txt";

    public string LoginGateProgramFile { get; set; } = "LoginGate.exe";
    public string LoginGateDirectory { get; set; } = "LoginGate\\";
    public string LoginGateConfigFile { get; set; } = "Config.ini";
    public string LoginGateServerAddress { get; set; } = "127.0.0.1";
    public string LoginGateServerAddress1 { get; set; } = "127.0.0.2";
    public string LoginGateAddress { get; set; } = "0.0.0.0";
    public int LoginGateShowLogLevel { get; set; } = 3;
    public int LoginGateMaxConnectionsPerIp { get; set; } = 20;
    public int LoginGateBlockMethod { get; set; }
    public int LoginGateKeepConnectionTimeout { get; set; } = 60_000;
    public string SelGateProgramFile { get; set; } = "SelGate.exe";
    public string SelGateDirectory { get; set; } = "SelGate\\";
    public string SelGateConfigFile { get; set; } = "Config.ini";
    public string SelGateAddress { get; set; } = "127.0.0.1";
    public string SelGateGateAddress { get; set; } = "0.0.0.0";
    public string SelGateGateAddress1 { get; set; } = "0.0.0.0";
    public int SelGateShowLogLevel { get; set; } = 3;
    public int SelGateMaxConnectionsPerIp { get; set; } = 20;
    public int SelGateBlockMethod { get; set; }
    public int SelGateKeepConnectionTimeout { get; set; } = 60_000;
    public string RunGateProgramFile { get; set; } = "RunGate.exe";
    public string RunGateRegistrationKey { get; set; } = "ABCDEFGHIJKL";
    public string RunGateDirectory { get; set; } = "RunGate\\";
    public string RunGateDirectoryFormat { get; set; } = "RunGate%d\\";
    public string RunGateAddressTableFile { get; set; } = "!addrtable.txt";

    public int DbServerMainFormX { get; set; }
    public int DbServerMainFormY { get; set; } = 326;
    public int DbServerGatePort { get; set; } = 5100;
    public int DbServerPort { get; set; } = 6000;
    public bool DbServerGetStart { get; set; } = true;
    public bool DbServerGetMinimize { get; set; } = true;

    public int M2ServerMainFormX { get; set; } = 560;
    public int M2ServerMainFormY { get; set; }
    public int M2ServerTestLevel { get; set; } = 1;
    public int M2ServerTestGold { get; set; }
    public int M2ServerGatePort { get; set; } = 5000;
    public int M2ServerMessagePort { get; set; } = 4900;
    public bool M2ServerGetStart { get; set; } = true;
    public bool M2ServerGetMinimize { get; set; } = true;

    public int LoginGateMainFormX { get; set; }
    public int LoginGateMainFormY { get; set; }
    public bool LoginGateGetStart { get; set; } = true;
    public bool LoginGateGetMinimize { get; set; } = true;
    public int LoginGatePort { get; set; } = 7000;
    public int SelGateMainFormX { get; set; }
    public int SelGateMainFormY { get; set; } = 163;
    public int SelGatePort { get; set; } = 7100;
    public int SelGatePort1 { get; set; } = 7101;
    public bool SelGateGetStart { get; set; } = true;
    public bool SelGateGetStart1 { get; set; }
    public bool SelGateGetMinimize { get; set; } = true;
    public bool SelGateMultiThread { get; set; } = true;

    public bool RunGateGetStart { get; set; } = true;
    public bool RunGateGetMinimize { get; set; } = true;
    public bool RunGateMultiThread { get; set; }
    public int RunGateCount { get; set; } = 3;
    public int RunGateServerPort { get; set; } = 5000;
    public int RunGateDbPortMultiThread { get; set; } = 27201;
    public RunGateConfig[] RunGates { get; } = CreateRunGates();

    public int LoginServerMainFormX { get; set; } = 251;
    public int LoginServerMainFormY { get; set; }
    public int LoginServerGatePort { get; set; } = 5500;
    public int LoginServerPort { get; set; } = 5600;
    public int LoginServerControlPort { get; set; }
    public bool LoginServerGetStart { get; set; } = true;
    public bool LoginServerGetMinimize { get; set; } = true;
    public int LogServerMainFormX { get; set; } = 251;
    public int LogServerMainFormY { get; set; } = 239;
    public bool LogServerGetStart { get; set; } = true;
    public bool LogServerGetMinimize { get; set; } = true;
    public int LogServerPort { get; set; } = 10_000;

    public int StopTick { get; set; }
    public bool IsEmbeddedWindow { get => EmbeddedWindow; set => EmbeddedWindow = value; }

    public GameProgram DbServer { get; } = new() { ProgramFile = "DBServer.exe", Directory = "DBServer\\" };
    public GameProgram LoginServer { get; } = new() { ProgramFile = "LoginSrv.exe", Directory = "LoginSrv\\" };
    public GameProgram LogServer { get; } = new() { ProgramFile = "LogDataServer.exe", Directory = "LogServer\\" };
    public GameProgram M2Server { get; } = new() { ProgramFile = "M2Server.exe", Directory = "Mir200\\" };
    public GameProgram LoginGate { get; } = new() { ProgramFile = "LoginGate.exe", Directory = "LoginGate\\" };
    public GameProgram SelGate { get; } = new() { ProgramFile = "SelGate.exe", Directory = "SelGate\\" };
    public GameProgram[] RunGatePrograms { get; } = Enumerable.Range(0, MaxRunGateCount)
        .Select(i => new GameProgram { ProgramFile = "RunGate.exe", Directory = i == 0 ? "RunGate\\" : $"RunGate{i}\\" })
        .ToArray();
    public bool RunGate1GetStart { get; set; } = true;
    public bool RunGate2GetStart { get; set; } = true;
    public bool RunGate3GetStart { get; set; } = true;
    public bool RunGate4GetStart { get; set; } = true;
    public bool RunGate5GetStart { get; set; } = true;
    public bool RunGate6GetStart { get; set; } = true;
    public bool RunGate7GetStart { get; set; } = true;

    public void LoadConfig(IGShareIniReader ini)
    {
        ArgumentNullException.ThrowIfNull(ini);
        EmbeddedWindow = ini.ReadBool("GameConf", "EmbeddedWindow", EmbeddedWindow);
        StopTimeout = ini.ReadInteger("GameConf", "dwStopTimeOut", StopTimeout);
        GameDirectory = ini.ReadString("GameConf", "GameDirectory", GameDirectory);
        UseSqliteDb = ini.ReadBool("GameConf", "UseSqliteDB", UseSqliteDb);
        HeroDbName = ini.ReadString("GameConf", "HeroDBName", HeroDbName);
        SqliteDbName = ini.ReadString("GameConf", "SqliteDBName", SqliteDbName);
        DataSaveDbType = ini.ReadInteger("DataSaveDB", "DataSaveDBType", DataSaveDbType);
        DataSaveDbServer = ini.ReadString("DataSaveDB", "DataSaveDBServer", DataSaveDbServer);
        DataSaveDbPort = unchecked((ushort)ini.ReadInteger("DataSaveDB", "DataSaveDBPort", DataSaveDbPort));
        DataSaveDbUser = ini.ReadString("DataSaveDB", "DataSaveDBUser", DataSaveDbUser);
        DataSaveDbPassword = ini.ReadString("DataSaveDB", "DataSaveDBPassword", DataSaveDbPassword);
        DataSaveDatabase = ini.ReadString("DataSaveDB", "DataSaveDataBase", DataSaveDatabase);
        EditionId = ini.ReadInteger("GameConf", "EditionId", EditionId);
        AreaId = ini.ReadInteger("GameConf", "AreaId", AreaId);
        GameName = ini.ReadString("GameConf", "GameName", DefaultGameName);
        ExternalIpAddress = ini.ReadString("GameConf", "ExtIPaddr", ExternalIpAddress);
        ExternalNetComIpAddress = ini.ReadString("GameConf", "ExtNetComIPaddr", ExternalNetComIpAddress);
        DoubleLineMode = ini.ReadBool("GameConf", "DoubleLineMode", DoubleLineMode);
        DynamicIpMode = ini.ReadBool("GameConf", "DynamicIPMode", DynamicIpMode);
        AutoStartDelayTime = ini.ReadInteger("GameConf", "AutoStartDelayTime", AutoStartDelayTime);
        AutoStartServer = ini.ReadBool("GameConf", "GetAutoStartServer", AutoStartServer);

        DbServerMainFormX = ini.ReadInteger("DBServer", "MainFormX", DbServerMainFormX);
        DbServerMainFormY = ini.ReadInteger("DBServer", "MainFormY", DbServerMainFormY);
        DbServerGatePort = ini.ReadInteger("DBServer", "GatePort", DbServerGatePort);
        DbServerPort = ini.ReadInteger("DBServer", "ServerPort", DbServerPort);
        DbServerGetStart = ini.ReadBool("DBServer", "GetStart", DbServerGetStart);
        DbServerGetMinimize = ini.ReadBool("DBServer", "GetMinimize", DbServerGetMinimize);
        M2ServerMainFormX = ini.ReadInteger("M2Server", "MainFormX", M2ServerMainFormX);
        M2ServerMainFormY = ini.ReadInteger("M2Server", "MainFormY", M2ServerMainFormY);
        M2ServerTestLevel = ini.ReadInteger("M2Server", "TestLevel", M2ServerTestLevel);
        M2ServerTestGold = ini.ReadInteger("M2Server", "TestGold", M2ServerTestGold);
        M2ServerGatePort = ini.ReadInteger("M2Server", "GatePort", M2ServerGatePort);
        M2ServerMessagePort = ini.ReadInteger("M2Server", "MsgSrvPort", M2ServerMessagePort);
        M2ServerGetStart = ini.ReadBool("M2Server", "GetStart", M2ServerGetStart);
        M2ServerGetMinimize = ini.ReadBool("M2Server", "GetMinimize", M2ServerGetMinimize);
        LoginGateMainFormX = ini.ReadInteger("LoginGate", "MainFormX", LoginGateMainFormX);
        LoginGateMainFormY = ini.ReadInteger("LoginGate", "MainFormY", LoginGateMainFormY);
        LoginGateGetStart = ini.ReadBool("LoginGate", "GetStart", LoginGateGetStart);
        LoginGatePort = ini.ReadInteger("LoginGate", "GatePort", LoginGatePort);
        SelGateMainFormX = ini.ReadInteger("SelGate", "MainFormX", SelGateMainFormX);
        SelGateMainFormY = ini.ReadInteger("SelGate", "MainFormY", SelGateMainFormY);
        SelGatePort = ini.ReadInteger("SelGate", "GatePort", SelGatePort);
        SelGatePort1 = ini.ReadInteger("SelGate", "GatePort1", SelGatePort1);
        SelGateGetStart = ini.ReadBool("SelGate", "GetStart", SelGateGetStart);
        SelGateGetStart1 = ini.ReadBool("SelGate", "GetStart1", SelGateGetStart1);
        SelGateGetMinimize = ini.ReadBool("SelGate", "GetMinimize", SelGateGetMinimize);
        SelGateMultiThread = ini.ReadBool("SelGate", "GetMultiThread", SelGateMultiThread);
        RunGateGetStart = ini.ReadBool("RunGate", "GetStart", RunGateGetStart);
        RunGateGetMinimize = ini.ReadBool("RunGate", "GetMinimize", RunGateGetMinimize);
        RunGateMultiThread = ini.ReadBool("RunGate", "GetMultiThread", RunGateMultiThread);
        RunGateCount = ini.ReadInteger("RunGate", "Count", RunGateCount);

        int[] defaultGatePorts = [7200, 7300, 7400, 7500, 7600, 7700, 7800, 7900];
        int[] defaultDbPorts = [27201, 27301, 27401, 27501, 27601, 27701, 27801, 27901];
        for (var i = 0; i < RunGates.Length; i++)
        {
            RunGates[i].GateAddress = "0.0.0.0"; // LoadConfig overwrites the address; no INI key is read.
            RunGates[i].GatePort = ini.ReadInteger("RunGate", $"GatePort{i + 1}", defaultGatePorts[i]);
            RunGates[i].DbPort = ini.ReadInteger("RunGate", $"DBPort{i + 1}", defaultDbPorts[i]);
            RunGates[i].GetStart = RunGateCount >= i + 1;
        }
        RunGateDbPortMultiThread = ini.ReadInteger("RunGate", "DBPort_MulThread", RunGateDbPortMultiThread);
        // Preserve the original assignment after the gate loop.
        DbServerGateAddress = AllIpAddress;

        LoginServerMainFormX = ini.ReadInteger("LoginServer", "MainFormX", LoginServerMainFormX);
        LoginServerMainFormY = ini.ReadInteger("LoginServer", "MainFormY", LoginServerMainFormY);
        LoginServerGatePort = ini.ReadInteger("LoginServer", "GatePort", LoginServerGatePort);
        LoginServerPort = ini.ReadInteger("LoginServer", "ServerPort", LoginServerPort);
        LoginServerControlPort = ini.ReadInteger("LoginServer", "ControlPort", LoginServerControlPort);
        LoginServerGetStart = ini.ReadBool("LoginServer", "GetStart", LoginServerGetStart);
        LoginServerGetMinimize = ini.ReadBool("LoginServer", "GetMinimize", LoginServerGetMinimize);
        LogServerMainFormX = ini.ReadInteger("LogServer", "MainFormX", LogServerMainFormX);
        LogServerMainFormY = ini.ReadInteger("LogServer", "MainFormY", LogServerMainFormY);
        LogServerGetStart = ini.ReadBool("LogServer", "GetStart", LogServerGetStart);
        LogServerGetMinimize = ini.ReadBool("LogServer", "GetMinimize", LogServerGetMinimize);
        LogServerPort = ini.ReadInteger("LogServer", "Port", LogServerPort);
    }

    public string DbServerGateAddress { get; private set; } = "127.0.0.1";

    public static uint RunProgram(GameProgram program, string handle, uint waitMilliseconds, byte doubleLine,
        IGameCenterProcessHost processHost)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(processHost);
        string commandLine = $"{program.Directory}{program.ProgramFile} {handle} {program.MainFormX} {program.MainFormY} {doubleLine}";
        string currentDirectory = program.Directory;
        uint result = processHost.Start(commandLine, currentDirectory, out var processInformation);
        program.ProcessHandle = processInformation.ProcessHandle;
        program.ThreadHandle = processInformation.ThreadHandle;
        program.ProcessId = processInformation.ProcessId;
        program.ThreadId = processInformation.ThreadId;
        processHost.Sleep(waitMilliseconds);
        return result;
    }

    /// <summary>Preserves the source's unusual behavior: return last error only when termination succeeds.</summary>
    public static int StopProgram(GameProgram program, uint waitMilliseconds, IGameCenterProcessHost processHost)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(processHost);
        bool terminated = processHost.Terminate(program.ProcessHandle, out int lastError);
        // Original assigns GetLastError only after a successful TerminateProcess;
        // that value is stale/undefined on Win32 but is the observable source branch.
        int result = terminated ? lastError : 0;
        processHost.Sleep(waitMilliseconds);
        return result;
    }

    public static void SendProgramMsg(ulong destinationForm, ushort messageId, string message,
        Encoding legacyEncoding, IGameCenterWindowMessageHost host)
    {
        ArgumentNullException.ThrowIfNull(legacyEncoding);
        ArgumentNullException.ThrowIfNull(host);
        byte[] encoded = legacyEncoding.GetBytes(message ?? string.Empty);
        byte[] terminated = new byte[encoded.Length + 1];
        encoded.CopyTo(terminated, 0);
        uint windowParameter = (uint)messageId << 16; // MakeLong(0, messageId)
        host.SendCopyData(destinationForm, windowParameter, terminated);
    }

    private static RunGateConfig[] CreateRunGates()
    {
        int[] gatePorts = [7200, 7300, 7400, 7500, 7600, 7700, 7800, 7900];
        int[] dbPorts = [27201, 27301, 27401, 27501, 27601, 27701, 27801, 27901];
        return Enumerable.Range(0, MaxRunGateCount).Select(i => new RunGateConfig
        {
            GetStart = true,
            GatePort = gatePorts[i],
            DbPort = dbPorts[i]
        }).ToArray();
    }
}

