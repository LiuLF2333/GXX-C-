using GameOfGeeM2.CSharp.M2Engine.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Models the Delphi SortOnlineList IP/area key locals. They are initialized
/// once per sort call, then only assigned for players or heroes with a master;
/// a masterless hero therefore reuses the previous row's key.
/// </summary>
public static class Wave9_079_OnlineHumanSortKeyCarryPolicy
{
    public static IReadOnlyList<string> IpKeys(IEnumerable<OnlineHumanEntry> entries) =>
        Carry(entries, static entry => entry.Kind == OnlineHumanKind.Player
            ? entry.LoginIp
            : entry.Master?.LoginIp);

    public static IReadOnlyList<string> AreaKeys(IEnumerable<OnlineHumanEntry> entries) =>
        Carry(entries, static entry => entry.Kind == OnlineHumanKind.Player
            ? entry.LocalArea
            : entry.Master?.LocalArea);

    private static IReadOnlyList<string> Carry(
        IEnumerable<OnlineHumanEntry> entries,
        Func<OnlineHumanEntry, string?> valueWhenAssigned)
    {
        ArgumentNullException.ThrowIfNull(entries);
        string current = string.Empty;
        var keys = new List<string>();
        foreach (OnlineHumanEntry entry in entries)
            keys.Add(valueWhenAssigned(entry) is { } next ? current = next : current);
        return keys;
    }
}
