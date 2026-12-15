using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var line = new TDxLine
{
    VirtualRect = new Rectangle(10, 20, 200, 12),
    VisibleRect = new Rectangle(10, 20, 200, 12)
};
Require(!line.AutoSize && !line.Floating && !line.DrawBorder, "constructor defaults");
Require(line.Width == 200 && line.Height == 12 && line.Style == DxLineStyle.None, "default geometry/style");
Require(line.LineColor.Up.Color == 0x00808080 && line.LineColor.Disabled.Color == 0x00808080,
    "Delphi clGray is preserved as a TColor value");
Require(line.InRange(10, 20) && line.InRange(210, 32), "Delphi inclusive right/bottom hit-test edges");
Require(!line.InRange(9, 20) && !line.InRange(211, 32), "outside points rejected");

bool hit = true;
line.OnInRealArea = (_, x, y) => { Require(x == 100 && y == 6, "real-area callback uses virtual-relative coordinates"); return hit; };
Require(line.InRange(110, 26), "callback may keep a hit");
hit = false;
Require(!line.InRange(110, 26), "callback may reject a hit");

var canvas = new RecordingCanvas();
DxControl.Canvas = canvas;
line.Designing = true;
line.Style = DxLineStyle.Horizontal;
line.LineColor.Up.Color = 0x00112233;
line.PaintHook = () => canvas.PaintHookCalled++;
line.Paint();
Require(canvas.PaintHookCalled == 1, "DoPaint runs before line primitive drawing");
Require(canvas.Frames.Count == 1 && canvas.Frames[0] ==
    (line.VirtualRect, line.VirtualRect, line.VisibleRect, line.BorderColor.Up.Color),
    "designer frame uses base BorderColor and preserves clip rectangles");
Require(canvas.Lines.Count == 1 && canvas.Lines[0] ==
    (new Point(10, 25), new Point(210, 25), 0x00112233), "horizontal endpoints, odd center, and active color");

canvas.Lines.Clear();
line.Style = DxLineStyle.Vertical;
line.Enabled = false;
line.Paint();
Require(canvas.Lines.Single() == (new Point(109, 20), new Point(109, 32), line.LineColor.Disabled.Color),
    "vertical endpoints and disabled state color");

canvas.Lines.Clear();
line.Enabled = true;
line.MouseDowned = true;
line.Style = DxLineStyle.Circle;
line.Paint();
Require(canvas.Circles.Single() == (110, 26, 100, line.LineColor.Down.Color), "circle center/radius and pressed color");

canvas.Lines.Clear();
line.MouseDowned = false;
line.MouseMoveed = true;
line.Style = DxLineStyle.Triangle;
line.Paint();
Require(canvas.Lines.SequenceEqual(new[]
{
    (new Point(109, 20), new Point(10, 32), line.LineColor.Hot.Color),
    (new Point(109, 20), new Point(210, 32), line.LineColor.Hot.Color),
    (new Point(10, 32), new Point(210, 32), line.LineColor.Hot.Color)
}), "triangle vertex order and hot color");

int draws = canvas.Lines.Count + canvas.Circles.Count;
line.VisibleRect = new Rectangle(10, 20, 0, 12);
line.Paint();
Require(draws == canvas.Lines.Count + canvas.Circles.Count, "empty visible bounds skip painting");

Console.WriteLine("DxLine compatibility checks passed.");

sealed class RecordingCanvas : IDxLineCanvas
{
    public int PaintHookCalled;
    public List<(Rectangle Destination, Rectangle Virtual, Rectangle Visible, int Color)> Frames { get; } = new();
    public List<(Point Start, Point End, int Color)> Lines { get; } = new();
    public List<(int X, int Y, int Radius, int Color)> Circles { get; } = new();
    public void FrameRect(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, int color) =>
        Frames.Add((destination, virtualRect, visibleRect, color));
    public void Line(Point start, Point end, int color) => Lines.Add((start, end, color));
    public void Circle(int centerX, int centerY, int radius, int color) => Circles.Add((centerX, centerY, radius, color));
}
