using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>A command alias and its NPC script index, as stored by TUserCmds.</summary>
public sealed record UserCommandLocaleEntry(string Name, int ScriptIndex);

/// <summary>
/// Culture-aware behavior for the CompareText calls in UserCmds.pas.
/// Supply the same locale/CompareInfo that the Delphi host uses; no process
/// locale is guessed by this policy.
/// </summary>
public static class UserCommandLocalePolicy
{
    public static int GetFirstIndex(
        IReadOnlyList<UserCommandLocaleEntry> commands,
        string command,
        CompareInfo compareInfo)
    {
        int index = FindFirstPosition(commands, command, compareInfo);
        return index < 0 ? -1 : commands[index].ScriptIndex;
    }

    public static bool Find(
        IReadOnlyList<UserCommandLocaleEntry> commands,
        string command,
        CompareInfo compareInfo) => FindFirstPosition(commands, command, compareInfo) >= 0;

    public static bool DeleteFirst(
        IList<UserCommandLocaleEntry> commands,
        string command,
        CompareInfo compareInfo)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(compareInfo);
        for (int index = 0; index < commands.Count; index++)
        {
            if (!NamesEqual(command, commands[index].Name, compareInfo)) continue;
            commands.RemoveAt(index);
            return true;
        }
        return false;
    }

    private static int FindFirstPosition(
        IReadOnlyList<UserCommandLocaleEntry> commands,
        string command,
        CompareInfo compareInfo)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(compareInfo);

        for (int index = 0; index < commands.Count; index++)
        {
            if (NamesEqual(command, commands[index].Name, compareInfo))
                return index;
        }

        return -1;
    }

    private static bool NamesEqual(string left, string right, CompareInfo compareInfo) =>
        compareInfo.Compare(left, right, CompareOptions.IgnoreCase) == 0;
}
