namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Pure event rules from AttackSabukWallConfig's guild picker. The Delphi
/// handler copies the selected list text only for an in-range index and
/// otherwise clears the edit control; the "all guilds" toggle inverses its
/// enabled state.
/// </summary>
public static class AttackSabukWallSelectionPolicy
{
    public static string GuildNameForSelection(IReadOnlyList<string>? guildNames, int itemIndex)
    {
        if (guildNames is null || itemIndex < 0 || itemIndex >= guildNames.Count)
            return string.Empty;
        return guildNames[itemIndex];
    }

    public static bool GuildNameEditorEnabled(bool allGuildsChecked) => !allGuildsChecked;
}
