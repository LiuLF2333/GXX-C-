using System.Buffers.Binary;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var data = new byte[96];
data[4] = 3;
BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(8, 4), 0x00123456);
var tree = new FakeTree(data);
var canvas = new FakeCanvas
{
    PenStyle = HintPenStyle.Other,
    PenColor = 17,
    BrushStyle = HintBrushStyle.Other,
    BrushColor = 23
};
var images = new FakeImages(13, 9);
var cell = new HintPaintRect(10, 20, 50, 42);
canvas.ResetEvents();

TfrmGUI_vstItemHintAfterCellPaint.Execute(tree, "node", canvas, images, 6, cell);
Assert(tree.Calls.SequenceEqual(new[] { "get:node" }), "tree node data is fetched before dispatch");
Assert(images.Events.SequenceEqual(new[] { "draw:23,26,3,True" }), "check image centered and drawn enabled");
Assert(canvas.Events.Count == 0, "image column does not paint through canvas");

tree.Calls.Clear();
images.Events.Clear();
TfrmGUI_vstItemHintAfterCellPaint.Execute(tree, "node", canvas, images, 4, cell);
var expectedRect = new HintPaintRect(20, 23, 40, 39);
var innerRect = new HintPaintRect(22, 25, 38, 37);
var expectedColorEvents = new[]
{
    $"PenStyle={HintPenStyle.Solid}",
    $"PenColor={TfrmGUI_vstItemHintAfterCellPaint.SwatchBorderColor}",
    $"BrushStyle={HintBrushStyle.Clear}",
    $"Rectangle:{expectedRect}",
    $"PenStyle={HintPenStyle.Clear}",
    $"BrushColor={unchecked((int)0x00123456)}",
    $"BrushStyle={HintBrushStyle.Solid}",
    $"FillRect:{innerRect}",
    $"PenStyle={HintPenStyle.Other}",
    "PenColor=17",
    $"BrushStyle={HintBrushStyle.Other}",
    "BrushColor=23"
};
Assert(canvas.Events.SequenceEqual(expectedColorEvents), "colored swatch draw order, geometry and restore order");
Assert(canvas.PenStyle == HintPenStyle.Other && canvas.PenColor == 17 &&
       canvas.BrushStyle == HintBrushStyle.Other && canvas.BrushColor == 23,
    "color swatch restores canvas state");

canvas.ResetEvents();
canvas.PenStyle = HintPenStyle.Clear;
canvas.PenColor = 101;
canvas.BrushStyle = HintBrushStyle.Solid;
canvas.BrushColor = 102;
canvas.ResetEvents();
BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(8, 4), TfrmGUI_vstItemHintAfterCellPaint.ClNone);
TfrmGUI_vstItemHintAfterCellPaint.Execute(tree, "node", canvas, images, 4, cell);
var hatchOuter = new HintPaintRect(20, 23, 40, 39);
var hatchInner = new HintPaintRect(22, 25, 38, 37);
var expectedHatchEvents = new[]
{
    $"PenStyle={HintPenStyle.Solid}",
    $"PenColor={TfrmGUI_vstItemHintAfterCellPaint.NoColorPatternColor}",
    $"BrushStyle={HintBrushStyle.Clear}",
    $"Rectangle:{hatchOuter}",
    $"PenColor={TfrmGUI_vstItemHintAfterCellPaint.NoColorPatternColor}",
    $"BrushColor={TfrmGUI_vstItemHintAfterCellPaint.NoColorPatternColor}",
    $"BrushStyle={HintBrushStyle.BDiagonal}",
    $"Rectangle:{hatchInner}",
    $"PenStyle={HintPenStyle.Clear}",
    "PenColor=101",
    $"BrushStyle={HintBrushStyle.Solid}",
    "BrushColor=102"
};
if (!canvas.Events.SequenceEqual(expectedHatchEvents))
    Console.WriteLine("Actual hatch events: " + string.Join(" | ", canvas.Events));
Assert(canvas.Events.SequenceEqual(expectedHatchEvents), "clNone pattern draw order and restore order");

canvas.ResetEvents();
tree.Calls.Clear();
images.Events.Clear();
TfrmGUI_vstItemHintAfterCellPaint.Execute(tree, "node", canvas, images, 3, cell);
Assert(tree.Calls.Count == 1 && canvas.Events.Count == 0 && images.Events.Count == 0,
    "other column still fetches node data but paints nothing");

Console.WriteLine("TfrmGUI.vstItemHintAfterCellPaint compatibility checks passed.");

static void Assert(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException("Failed: " + detail);
}

sealed class FakeTree(byte[] data) : IItemHintTreeData
{
    public List<string> Calls { get; } = new();
    public ReadOnlyMemory<byte> GetNodeData(object node)
    {
        Calls.Add("get:" + node);
        return data;
    }
}

sealed class FakeImages(int width, int height) : IItemHintImageList
{
    public int Width => width;
    public int Height => height;
    public List<string> Events { get; } = new();
    public void Draw(IItemHintCanvas canvas, int x, int y, int imageIndex, bool enabled) =>
        Events.Add($"draw:{x},{y},{imageIndex},{enabled}");
}

sealed class FakeCanvas : IItemHintCanvas
{
    private HintPenStyle penStyle;
    private int penColor;
    private HintBrushStyle brushStyle;
    private int brushColor;
    public List<string> Events { get; } = new();
    public HintPenStyle PenStyle { get => penStyle; set { penStyle = value; Events.Add($"PenStyle={value}"); } }
    public int PenColor { get => penColor; set { penColor = value; Events.Add($"PenColor={value}"); } }
    public HintBrushStyle BrushStyle { get => brushStyle; set { brushStyle = value; Events.Add($"BrushStyle={value}"); } }
    public int BrushColor { get => brushColor; set { brushColor = value; Events.Add($"BrushColor={value}"); } }
    public void Rectangle(HintPaintRect rect) => Events.Add($"Rectangle:{rect}");
    public void FillRect(HintPaintRect rect) => Events.Add($"FillRect:{rect}");
    public void ResetEvents() => Events.Clear();
}
