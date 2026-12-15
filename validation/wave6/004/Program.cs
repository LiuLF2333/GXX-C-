using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
using System.Globalization;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static GlobaSessionGridEntry Entry(string account, int id) =>
    new(account, "10.0.0." + id, id, new DateTime(2020, 1, 2, 3, 4, 5));

var grid = new GlobaSessionGridState();
grid.SetRowCount(1);
grid[0, 0] = "登录帐号";
grid[1, 0] = "IP地址";
grid[2, 0] = "会话ID";
grid[3, 0] = "登录时间";
int formatCalls = 0;
GlobaSessionGridRefreshPolicy.Refresh(grid, [Entry("alpha", 12), Entry("beta", 14)], dt =>
{
    formatCalls++;
    return dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
});
Check(grid.RowCount == 3 && grid.FixedRows == 1, "rowcount becomes session count + header, fixed row is one");
Check(grid[0, 0] == "登录帐号" && grid[0, 1] == "alpha" && grid[1, 1] == "10.0.0.12" && grid[2, 1] == "12" && grid[3, 1] == "2020-01-02", "four fields are projected to row i+1");
Check(formatCalls == 2, "login date conversion is called once per non-nil row");

// TStringGrid cells for nil session pointers are not overwritten by RefShow.
GlobaSessionGridRefreshPolicy.Refresh(grid, [null, Entry("gamma", 15)], _ => "new-date");
Check(grid.RowCount == 3 && grid[0, 1] == "alpha" && grid[1, 1] == "10.0.0.12" && grid[2, 1] == "12", "nil row preserves its old cells");
Check(grid[0, 2] == "gamma" && grid[2, 2] == "15", "following row maps to index + 1");

GlobaSessionGridRefreshPolicy.Refresh(grid, [], _ => throw new InvalidOperationException("must not format"));
Check(grid.RowCount == 1, "empty list leaves only row zero");
Check(grid.FixedRows == 1, "FixedRows is not reset when the grid empties");

var failing = new GlobaSessionGridState();
failing.SetRowCount(3);
bool propagated = false;
try
{
    GlobaSessionGridRefreshPolicy.Refresh(failing, [Entry("ok", 1), Entry("boom", 2)], _ => throw new FormatException("date"));
}
catch (FormatException ex) when (ex.Message == "date") { propagated = true; }
Check(propagated && failing[0, 1] == "ok" && failing[1, 1] == "10.0.0.1" && failing[2, 1] == "1" && failing[3, 1] is null, "date formatter exception propagates after earlier columns and rows have mutated");

Console.WriteLine("GlobaSession RefShow policy checks passed.");





