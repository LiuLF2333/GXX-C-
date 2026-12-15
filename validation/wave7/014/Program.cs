using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// Non-left clicks are ignored, even when Shift is present.
var host = new HeaderHost { SortColumn = 3, SortDirection = PakHeaderSortDirection.Descending };
host.Events.Clear();
Wave7_014_PakHeaderClick.Execute(host, new(PakHeaderMouseButton.Other, Wave7_014_PakHeaderClick.ShiftKeyMask, 7));
Check(host.Events.Count == 0 && host.SortColumn == 3 && host.SortDirection == PakHeaderSortDirection.Descending,
    "non-left mouse click has no effects");

// A plain left click clears the column, does not sort, and leaves direction untouched.
Wave7_014_PakHeaderClick.Execute(host, new(PakHeaderMouseButton.Left, 0, 7));
Check(host.SortColumn == Wave7_014_PakHeaderClick.NoColumn, "left click without exactly Shift clears SortColumn");
Check(host.SortDirection == PakHeaderSortDirection.Descending, "clearing SortColumn preserves current direction");
Check(host.Events.SequenceEqual(["column:-1"]), "plain click only assigns the no-column sentinel");

// Exact set comparison: Shift plus another modifier is handled by the plain-click branch.
host.SortColumn = 3;
host.Events.Clear();
Wave7_014_PakHeaderClick.Execute(host, new(PakHeaderMouseButton.Left, Wave7_014_PakHeaderClick.ShiftKeyMask | 2, 7));
Check(host.SortColumn == -1 && host.Events.SequenceEqual(["column:-1"]),
    "Shift combined with another modifier is not the exact [ssShift] set");

// Shift-click on a new column sets column before ascending direction before SortTree.
host.SortColumn = Wave7_014_PakHeaderClick.NoColumn;
host.SortDirection = PakHeaderSortDirection.Descending;
host.Events.Clear();
Wave7_014_PakHeaderClick.Execute(host, new(PakHeaderMouseButton.Left, Wave7_014_PakHeaderClick.ShiftKeyMask, 4));
Check(host.SortColumn == 4 && host.SortDirection == PakHeaderSortDirection.Ascending,
    "new Shift-sorted column resets direction to ascending");
Check(host.Events.SequenceEqual(["column:4", "direction:Ascending", "sort:4:Ascending:False"]),
    "new column assignments and SortTree keep source order and DoInit=False");

// Repeated clicks on a column toggle direction, while changing column resets ascending.
host.Events.Clear();
Wave7_014_PakHeaderClick.Execute(host, new(PakHeaderMouseButton.Left, 1, 4));
Check(host.SortDirection == PakHeaderSortDirection.Descending, "same column toggles ascending to descending");
Check(host.Events.SequenceEqual(["direction:Descending", "sort:4:Descending:False"]), "toggle precedes SortTree");
host.Events.Clear();
Wave7_014_PakHeaderClick.Execute(host, new(PakHeaderMouseButton.Left, 1, 9));
Check(host.SortColumn == 9 && host.SortDirection == PakHeaderSortDirection.Ascending,
    "different column resets sort direction");
Check(host.Events.SequenceEqual(["column:9", "direction:Ascending", "sort:9:Ascending:False"]),
    "different-column setter order is retained");

// The Delphi event is not exception-shielded: property/SortTree failures propagate and stop later effects.
host = new HeaderHost { SortColumn = 2, SortDirection = PakHeaderSortDirection.Ascending, ThrowOnDirection = true };
host.Events.Clear();
bool directionFailure = false;
try { Wave7_014_PakHeaderClick.Execute(host, new(PakHeaderMouseButton.Left, 1, 2)); }
catch (InvalidOperationException ex) when (ex.Message == "direction") { directionFailure = true; }
Check(directionFailure && host.Events.SequenceEqual(["direction:Descending"]),
    "direction setter failure propagates and prevents SortTree");
host = new HeaderHost { SortColumn = 2, SortDirection = PakHeaderSortDirection.Descending, ThrowOnSort = true };
host.Events.Clear();
bool sortFailure = false;
try { Wave7_014_PakHeaderClick.Execute(host, new(PakHeaderMouseButton.Left, 1, 2)); }
catch (InvalidOperationException ex) when (ex.Message == "sort") { sortFailure = true; }
Check(sortFailure && host.Events.SequenceEqual(["direction:Ascending", "sort:2:Ascending:False"]),
    "SortTree failure propagates after direction update");

Console.WriteLine("Wave7_014 Pak header click checks passed.");

sealed class HeaderHost : IPakHeaderClickHost
{
    private int _sortColumn;
    private PakHeaderSortDirection _sortDirection;
    public List<string> Events { get; } = [];
    public bool ThrowOnDirection { get; init; }
    public bool ThrowOnSort { get; init; }
    public int SortColumn
    {
        get => _sortColumn;
        set { Events.Add($"column:{value}"); _sortColumn = value; }
    }
    public PakHeaderSortDirection SortDirection
    {
        get => _sortDirection;
        set
        {
            Events.Add($"direction:{value}");
            if (ThrowOnDirection) throw new InvalidOperationException("direction");
            _sortDirection = value;
        }
    }
    public void SortTree(int column, PakHeaderSortDirection direction, bool initialize)
    {
        Events.Add($"sort:{column}:{direction}:{initialize}");
        if (ThrowOnSort) throw new InvalidOperationException("sort");
    }
}

