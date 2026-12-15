namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Preserves uCustomMonsterUtils.pas' verbatim
/// <c>g_Config.sSmartMonsterDir + FMonsterName + '.ini'</c> rule.
/// The configured directory is expected to contain its own trailing separator.
/// </summary>
public static class CustomMonsterIniPathPolicy
{
    public static string Build(string? smartMonsterDirectory, string? monsterName) =>
        string.Concat(smartMonsterDirectory, monsterName, ".ini");
}
