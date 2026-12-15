namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>
/// Replays the persisted-file portion of Delphi GMain.btnSetPathClick after the
/// user confirms the operation. File existence and INI persistence stay injected
/// so the exact write order and target paths can be tested without a live server.
/// </summary>
public static class GameCenterPathSetupPolicy
{
    public static void Apply(
        GameCenterConfig config,
        IGameCenterMainIni gameConfig,
        string oldGameDirectory,
        string executableDirectory,
        Func<string, bool> fileExists,
        Func<string, IGameCenterMainIni> openIni)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(gameConfig);
        ArgumentNullException.ThrowIfNull(oldGameDirectory);
        ArgumentNullException.ThrowIfNull(executableDirectory);
        ArgumentNullException.ThrowIfNull(fileExists);
        ArgumentNullException.ThrowIfNull(openIni);

        string appPath = executableDirectory;
        gameConfig.WriteString("GameConf", "GameDirectory", appPath);

        if (config.SqliteDbName.Length > 0)
        {
            config.SqliteDbName = GameCenterBackupPathRebasePolicy.ReplaceGameDirectory(
                config.SqliteDbName, oldGameDirectory, appPath);
            gameConfig.WriteString("GameConf", "SqliteDBName", config.SqliteDbName);
        }

        // Delphi walks every existing ClearServer key, including values that
        // are empty; StringReplace is global and case-insensitive.
        foreach (string key in gameConfig.ReadSectionsForValues("ClearServer"))
        {
            string value = gameConfig.ReadString("ClearServer", key, string.Empty);
            gameConfig.WriteString("ClearServer", key,
                GameCenterBackupPathRebasePolicy.ReplaceGameDirectory(value, oldGameDirectory, appPath));
        }

        string backListPath = appPath + "BackList.txt";
        if (fileExists(backListPath))
        {
            IGameCenterMainIni backList = openIni(backListPath);
            foreach (string section in backList.ReadSections())
            {
                ReplaceNonEmpty(backList, section, "Source", oldGameDirectory, appPath);
                ReplaceNonEmpty(backList, section, "Save", oldGameDirectory, appPath);
            }
        }

        string dbRoot = appPath + config.DbServerDirectory;
        string dbIniPath = dbRoot + config.DbServerConfigFile;
        if (fileExists(dbIniPath))
        {
            IGameCenterMainIni ini = openIni(dbIniPath);
            ini.WriteString("Setup", "MapFile", appPath + config.DbServerMapFile);
            if (config.SqliteDbName.Length > 0)
                ini.WriteString("Setup", "SqliteDBName", config.SqliteDbName);
            ini.WriteString("DB", "Dir", dbRoot + config.DbServerConfigDirectory);
            ini.WriteString("DB", "IdDir", dbRoot + config.DbServerConfigIdDirectory);
            ini.WriteString("DB", "HumDir", dbRoot + config.DbServerConfigHumanDirectory);
            ini.WriteString("DB", "FeeDir", dbRoot + config.DbServerConfigFeeDirectory);
            ini.WriteString("DB", "BackupDir", dbRoot + config.DbServerConfigBackupDirectory);
            ini.WriteString("DB", "ConnectDir", dbRoot + config.DbServerConfigConnectDirectory);
            ini.WriteString("DB", "LogDir", dbRoot + config.DbServerConfigLogDirectory);
        }

        string loginRoot = appPath + config.LoginServerDirectory;
        string loginIniPath = loginRoot + config.LoginServerConfigFile;
        if (fileExists(loginIniPath))
        {
            IGameCenterMainIni ini = openIni(loginIniPath);
            ini.WriteString("DB", "IdDir", loginRoot + config.LoginServerIdDirectory);
            ini.WriteString("DB", "FeedIDList", loginRoot + config.LoginServerFeedIdList);
            ini.WriteString("DB", "FeedIPList", loginRoot + config.LoginServerFeedIpList);
            ini.WriteString("DB", "CountLogDir", loginRoot + config.LoginServerCountLogDirectory);
            ini.WriteString("DB", "WebLogDir", loginRoot + config.LoginServerWebLogDirectory);
            ini.WriteString("DB", "ChrLogDir", loginRoot + config.LoginServerCharacterLogDirectory);
            ini.WriteString("DB", "IDLogDir", loginRoot + config.LoginServerIdLogDirectory);
        }

        string m2Root = appPath + config.M2ServerDirectory;
        string m2IniPath = m2Root + config.M2ServerConfigFile;
        if (fileExists(m2IniPath))
        {
            IGameCenterMainIni ini = openIni(m2IniPath);
            ini.WriteString("Server", "SqliteDBName", config.SqliteDbName);
            ini.WriteString("Share", "BaseDir", m2Root + config.M2ServerBaseDirectory);
            ini.WriteString("Share", "GuildDir", m2Root + config.M2ServerGuildDirectory);
            ini.WriteString("Share", "GuildFile", m2Root + config.M2ServerGuildFile);
            ini.WriteString("Share", "VentureDir", m2Root + config.M2ServerVentureDirectory);
            ini.WriteString("Share", "ConLogDir", m2Root + config.M2ServerConsoleLogDirectory);
            ini.WriteString("Share", "LogDir", m2Root + config.M2ServerLogDirectory);
            ini.WriteString("Share", "PlugDir", m2Root);
            ini.WriteString("Share", "BoxsDir", m2Root + config.M2ServerBoxDirectory);
            ini.WriteString("Share", "CastleDir", m2Root + config.M2ServerCastleDirectory);
            ini.WriteString("Share", "EnvirDir", m2Root + config.M2ServerEnvironmentDirectory);
            ini.WriteString("Share", "MapDir", m2Root + config.M2ServerMapDirectory);
            ini.WriteString("Share", "NoticeDir", m2Root + config.M2ServerNoticeDirectory);
            ini.WriteString("Share", "CastleFile", m2Root + config.M2ServerCastleFile);
        }

        string logRoot = appPath + config.LogServerDirectory;
        string logIniPath = logRoot + config.LogServerConfigFile;
        if (fileExists(logIniPath))
        {
            IGameCenterMainIni ini = openIni(logIniPath);
            ini.WriteString("Setup", "BaseDir", logRoot + config.LogServerBaseDirectory);
        }
    }

    private static void ReplaceNonEmpty(
        IGameCenterMainIni ini, string section, string key,
        string oldGameDirectory, string newGameDirectory)
    {
        string value = ini.ReadString(section, key, string.Empty);
        if (value.Length == 0) return;
        ini.WriteString(section, key,
            GameCenterBackupPathRebasePolicy.ReplaceGameDirectory(value, oldGameDirectory, newGameDirectory));
    }
}

/// <summary>
/// Optional extension implemented by INI adapters that can enumerate keys in a
/// section. Delphi TIniFile.ReadSection returns keys, unlike ReadSections.
/// </summary>
public interface IGameCenterSectionKeyReader
{
    IReadOnlyList<string> ReadSectionKeys(string section);
}

internal static class GameCenterIniSectionKeyReaderExtensions
{
    public static IReadOnlyList<string> ReadSectionsForValues(this IGameCenterMainIni ini, string section)
    {
        if (ini is IGameCenterSectionKeyReader reader) return reader.ReadSectionKeys(section);
        throw new NotSupportedException("The GameCenter INI host must support Delphi ReadSection key enumeration.");
    }
}
