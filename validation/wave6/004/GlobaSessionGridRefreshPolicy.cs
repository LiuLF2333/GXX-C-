namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Display fields read from Common/Grobal2.TGlobaSessionInfo by RefShow.</summary>
public sealed record GlobaSessionGridEntry(string Account, string IpAddress, int SessionId, DateTime LoginTime);

/// <summary>A small mutable TStringGrid projection used for behavior checks.</summary>
public sealed class GlobaSessionGridState
{
    private readonly List<string[]> _rows = [];

    public int RowCount => _rows.Count;
    public int FixedRows { get; set; } = 1;
    public string this[int column, int row]
    {
        get => _rows[row][column];
        set => _rows[row][column] = value;
    }

    internal void SetRowCount(int count)
    {
        while (_rows.Count > count) _rows.RemoveAt(_rows.Count - 1);
        while (_rows.Count < count) _rows.Add(new string[4]);
    }
}

/// <summary>
/// Ports TfrmGlobaSession.RefShow's exact grid mutation order. It resizes first,
/// only assigns FixedRows when data exists, and leaves cells untouched for nil
/// session pointers. Those details matter on refresh after an entry is removed.
/// </summary>
public static class GlobaSessionGridRefreshPolicy
{
    public static void Refresh(GlobaSessionGridState grid, IReadOnlyList<GlobaSessionGridEntry?> sessions,
        Func<DateTime, string> formatLoginTime)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(formatLoginTime);

        grid.SetRowCount(sessions.Count + 1);
        if (grid.RowCount > 1)
            grid.FixedRows = 1;

        for (int i = 0; i < sessions.Count; i++)
        {
            GlobaSessionGridEntry? item = sessions[i];
            if (item is null) continue;
            grid[0, i + 1] = item.Account;
            grid[1, i + 1] = item.IpAddress;
            grid[2, i + 1] = item.SessionId.ToString(System.Globalization.CultureInfo.CurrentCulture);
            grid[3, i + 1] = formatLoginTime(item.LoginTime);
        }
    }
}
