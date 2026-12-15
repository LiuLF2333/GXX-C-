using GameOfGeeM2.CSharp.ClientHge.DxComponent;

var host = new GridHost
{
    VirtualRect = new DxGridRect(10, 20, 30, 40),
    VisibleRect = new DxGridRect(10, 20, 30, 40)
};
var grid = new TDxImageGrid(host);
grid.ColCount = grid.RowCount = 2;
grid.ColWidth = grid.RowHeight = 10;

Require(grid.InRange(10, 20), "visible top-left corner is included");
Require(grid.InRange(30, 40), "visible right-bottom edges are included like Delphi PointInRect");
Require(!grid.InRange(31, 40) && !grid.InRange(30, 41), "points beyond the inclusive edges are rejected");
Require(grid.GetColRow(20, 30, out int col, out int row) && col == 1 && row == 1,
    "cell arithmetic still maps boundary coordinates using Delphi integer division");

var sourceProgressHost = new ProgressHost { Width = 48, Height = 13 };
var destinationProgressHost = new ProgressHost();
var sourceProgress = new DxImageProgress(sourceProgressHost) { Left = 5, Top = 6 };
sourceProgress.Width = 48;
sourceProgress.Height = 13;
var destinationProgress = new DxImageProgress(destinationProgressHost);
destinationProgress.Assign(sourceProgress);
Require(ReferenceEquals(destinationProgressHost.InheritedStateSource, sourceProgressHost),
    "Assign delegates the inherited state copied in Delphi TDxImageProgress.Assign to its host");
Require(destinationProgress.Left == 5 && destinationProgress.Top == 6 &&
        destinationProgress.Width == 48 && destinationProgress.Height == 13,
    "Assign copies progress control geometry");

Console.WriteLine("wave13 manifest_007 Release checks passed.");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class GridHost : IDxImageGridHost
{
    public DxGridRect VirtualRect { get; set; }
    public DxGridRect VisibleRect { get; set; }
    public void BaseMouseDown(DxGridMouseButton button, DxGridShiftState shift, int x, int y) { }
    public void BaseMouseMove(DxGridShiftState shift, int x, int y) { }
    public void BaseMouseUp(DxGridMouseButton button, DxGridShiftState shift, int x, int y) { }
}
