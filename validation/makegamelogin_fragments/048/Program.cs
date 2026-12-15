using System.Drawing;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var header = new TestHeader(new[] { 0, 100, 200, 317, 400 }, new Point(640, 360));
var popup = new TestPopup();

// Exact Shift+Left opens the popup at ClientToScreen(Columns[3].Left, 3).
bool opened = TfrmGUI_vstItemHintTextHeaderClick.Execute(header,
    new ItemHintTextHeaderHitInfo(ItemHintHeaderShiftState.Shift | ItemHintHeaderShiftState.Left), popup);
Check(opened, "shift-left must open restore menu");
Check(header.RequestedColumns.SequenceEqual(new[] { 3 }), "must read column index 3 only");
Check(header.Tree.RequestedPoints.SequenceEqual(new[] { new Point(317, 3) }), "client popup point must use column left and y=3");
Check(popup.Points.SequenceEqual(new[] { new Point(957, 363) }), "screen-space popup point");

// Non-exact modifiers, other mouse buttons, and other modifier combinations do nothing.
ItemHintHeaderShiftState[] ignored =
{
    ItemHintHeaderShiftState.None,
    ItemHintHeaderShiftState.Shift,
    ItemHintHeaderShiftState.Left,
    ItemHintHeaderShiftState.Shift | ItemHintHeaderShiftState.Left | ItemHintHeaderShiftState.Ctrl,
    ItemHintHeaderShiftState.Shift | ItemHintHeaderShiftState.Right
};
foreach (ItemHintHeaderShiftState shift in ignored)
{
    bool handled = TfrmGUI_vstItemHintTextHeaderClick.Execute(header, new ItemHintTextHeaderHitInfo(shift), popup);
    Check(!handled, $"unexpected popup for shift mask {shift}");
}
Check(header.RequestedColumns.Count == 1 && header.Tree.RequestedPoints.Count == 1 && popup.Points.Count == 1,
    "ignored clicks must not access columns, transform coordinates, or invoke popup");

Console.WriteLine("MakeGameLogin fragment 048 behavior checks passed.");

sealed class TestHeader(int[] columnLefts, Point screenOrigin) : IItemHintTextHeader
{
    public TestTree Tree { get; } = new(screenOrigin);
    public IItemHintTextHeaderTree Treeview => Tree;
    public List<int> RequestedColumns { get; } = new();
    public int GetColumnLeft(int index)
    {
        RequestedColumns.Add(index);
        return columnLefts[index];
    }
}

sealed class TestTree(Point origin) : IItemHintTextHeaderTree
{
    public List<Point> RequestedPoints { get; } = new();
    public Point ClientToScreen(Point point)
    {
        RequestedPoints.Add(point);
        return new Point(point.X + origin.X, point.Y + origin.Y);
    }
}

sealed class TestPopup : IRestoreItemHintTextPopup
{
    public List<Point> Points { get; } = new();
    public void Popup(int screenX, int screenY) => Points.Add(new Point(screenX, screenY));
}
