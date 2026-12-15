namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>VCL InputQuery boundary used by MonsterConfig's Ctrl+F list handler.</summary>
public interface IMonsterConfigNamePrompt
{
    bool TryInput(string title, string prompt, out string value);
}

/// <summary>The exact TListBox members read/written by ListBoxMonsterListKeyDown.</summary>
public interface IMonsterConfigNameList
{
    int Count { get; }
    string GetItem(int index);
    int SelectedIndex { set; }
}

/// <summary>
/// Focused port of TfrmMonsterConfig.ListBoxMonsterListKeyDown's Ctrl+F branch.
/// It does not trim or case-fold the query and leaves selection untouched when the
/// dialog is cancelled, the query is empty, or no exact match exists.
/// </summary>
public static class MonsterConfigSelectedPolicy
{
    public const ushort FindKey = (ushort)'F';
    public const string FindTitle = "人形怪查找";
    public const string FindPrompt = "输入人形怪名称:";

    /// <summary>
    /// Returns true only when the source handler consumes Ctrl+F. The key is cleared
    /// before opening InputQuery, matching the Delphi event's observable ordering.
    /// </summary>
    public static bool HandleFindHumanoid(ref ushort key, bool controlDown,
        IMonsterConfigNamePrompt? prompt, IMonsterConfigNameList? monsters)
    {
        if (key != FindKey || !controlDown)
            return false;

        key = 0;
        ArgumentNullException.ThrowIfNull(prompt);
        ArgumentNullException.ThrowIfNull(monsters);

        if (!prompt.TryInput(FindTitle, FindPrompt, out string name))
            return true;
        if (name.Length == 0)
            return true;

        for (int index = 0; index < monsters.Count; index++)
        {
            if (string.Equals(monsters.GetItem(index), name, StringComparison.Ordinal))
            {
                monsters.SelectedIndex = index;
                break;
            }
        }

        return true;
    }
}
