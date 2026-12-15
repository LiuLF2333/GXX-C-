using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static class Program
{
    static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException("Failed: " + message);
    }

    public static void Main()
    {
        var host = new Host();
        var renderer = new Renderer();
        var grid = new TDxImageGrid(host, renderer);
        Check(grid.ColCount == 8 && grid.RowCount == 5 && grid.ColWidth == 36 && grid.RowHeight == 32, "defaults");
        Check(grid.Width == 288 && grid.Height == 160, "default dimensions");
        grid.ColCount = 3; grid.RowCount = 2; grid.ColWidth = 10; grid.RowHeight = 8;
        Check(grid.Width == 30 && grid.Height == 16, "dimensions follow metrics");
        grid.Resize(10, 20, 999, 999);
        Check(grid.Width == 30 && grid.Height == 16, "resize is metric controlled");
        Check(grid.GetColRow(10, 20, out int c, out int r) && c == 0 && r == 0, "top-left hit");
        Check(grid.GetColRow(19, 27, out c, out r) && c == 0 && r == 0, "cell interior hit");
        Check(grid.GetColRow(20, 28, out c, out r) && c == 1 && r == 1, "cell boundary hit");
        Check(!grid.GetColRow(40, 28, out _, out _), "outside grid hit rejected");
        Check(grid.GetCellRect(1, 1) == new DxGridRect(20, 28, 29, 35), "cell rectangle inclusive right/bottom");

        var moved = new List<(int Col, int Row)>();
        var selected = new List<(int Col, int Row, DxGridMouseButton Button)>();
        grid.OnGridMouseMove = (_, col, row, _) => { moved.Add((col, row)); return true; };
        grid.OnGridSelect = (_, col, row, button, _) => selected.Add((col, row, button));
        grid.OnGridPaint = (_, _, _, _, _) => { };
        grid.MouseMove(DxGridShiftState.Ctrl, 21, 29);
        grid.MouseDown(DxGridMouseButton.Left, DxGridShiftState.None, 21, 29);
        grid.MouseUp(DxGridMouseButton.Left, DxGridShiftState.None, 21, 29);
        Check(moved.Count == 1 && moved[0] == (1, 1), "move callback cell");
        Check(selected.Count == 1 && selected[0] == (1, 1, DxGridMouseButton.Left), "matching down/up selects");
        Check(grid.Col == 1 && grid.Row == 1 && grid.DownPosition == (21, 29), "selection state and down position");
        grid.MouseDown(DxGridMouseButton.Left, DxGridShiftState.None, 11, 21);
        grid.MouseUp(DxGridMouseButton.Left, DxGridShiftState.None, 22, 29);
        Check(selected.Count == 1, "different release cell does not select");
        grid.ClearSelect();
        grid.Paint();
        Check(renderer.PaintBaseCount == 1 && renderer.CellCount == 6 && renderer.ChildCount == 1, "paint callbacks and cell count");
        Check(renderer.DesignCount == 0, "design frames disabled by default");
        grid.Designing = true;
        grid.Paint();
        Check(renderer.DesignCount == 6, "design frame callback per cell");
        Check(host.Calls.SequenceEqual(new[] { "move", "down", "up", "down", "up" }), "base mouse dispatch order");
        Console.WriteLine("DxImageGrid compatibility checks passed.");
    }
}

sealed class Host : IDxImageGridHost
{
    public DxGridRect VirtualRect { get; set; } = new(10, 20, 82, 84);
    public DxGridRect VisibleRect { get; set; } = new(10, 20, 82, 84);
    public List<string> Calls { get; } = new();
    public void BaseMouseDown(DxGridMouseButton button, DxGridShiftState shift, int x, int y) => Calls.Add("down");
    public void BaseMouseMove(DxGridShiftState shift, int x, int y) => Calls.Add("move");
    public void BaseMouseUp(DxGridMouseButton button, DxGridShiftState shift, int x, int y) => Calls.Add("up");
}

sealed class Renderer : IDxImageGridRenderer
{
    public int PaintBaseCount;
    public int CellCount;
    public int DesignCount;
    public int ChildCount;
    public void PaintBase(TDxImageGrid grid) => PaintBaseCount++;
    public void DrawCell(TDxImageGrid grid, int col, int row, DxGridRect cell, DxGridDrawState state) => CellCount++;
    public void DrawDesignCell(TDxImageGrid grid, int col, int row, DxGridRect cell) => DesignCount++;
    public void PaintChildControls(TDxImageGrid grid) => ChildCount++;
}
