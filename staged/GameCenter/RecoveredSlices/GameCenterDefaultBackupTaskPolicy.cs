namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

using GameCenter = GameOfGeeM2.CSharp.GameCenter;

/// <summary>
/// Creates the two backup rows that Delphi's <c>TimerStartTimer</c> inserts when
/// BackList.txt is empty. The legacy code builds these values by concatenating
/// the configured game root with DBServer/FDB and LoginSrv/IDDB, and stores both
/// rows under the executable's 数据备份 directory.
/// </summary>
public static class GameCenterDefaultBackupTaskPolicy
{
    public const string BackupDirectoryName = "数据备份";

    public static IReadOnlyList<GameCenter.GameCenterBackupTask> Create(
        GameCenter.GameCenterConfig config,
        string executableDirectory)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(executableDirectory);

        string destination = JoinLegacy(executableDirectory, BackupDirectoryName);
        return new[]
        {
            CreateTask(JoinLegacy(config.GameDirectory, config.DbServerDirectory, config.DbServerConfigDirectory), destination),
            CreateTask(JoinLegacy(config.GameDirectory, config.LoginServerDirectory, config.LoginServerIdDirectory), destination)
        };
    }

    private static GameCenter.GameCenterBackupTask CreateTask(string source, string destination) => new()
    {
        SourceDirectory = source,
        DestDirectory = destination,
        Hour = 6,
        Minute = 0,
        Mode = 1,
        Start = true,
        IsCompress = true
    };

    /// <summary>
    /// Delphi's paths are legacy backslash strings. Preserve an existing slash
    /// and add one only where concatenation would otherwise join two names.
    /// </summary>
    public static string JoinLegacy(params string[] parts)
    {
        if (parts is null || parts.Length == 0) return string.Empty;
        string result = parts[0] ?? string.Empty;
        for (int i = 1; i < parts.Length; i++)
        {
            string part = parts[i] ?? string.Empty;
            if (part.Length == 0) continue;
            if (result.Length > 0 && result[^1] is not ('\\' or '/')) result += '\\';
            result += part.TrimStart('\\', '/');
        }
        return result;
    }
}
