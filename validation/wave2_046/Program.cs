using GameOfGeeM2.CSharp.ClientHge.DxComponent.Memo;
using System.Drawing;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new TestHost();
var memo = new TDxChatMemo(host);
var clicks = new List<(string Text, int Flag)>();
memo.ItemClick += (text, flag, _) => clicks.Add((text, flag));
memo.Resize(60, 36);
memo.SetItemHeight(12);
memo.Add("hello world", 1, 2);
Check(memo.Count == 1 && memo.DrawLineCount >= 2, "width wrapping should create multiple draw rows");

memo.Clear();
memo.Resize(300, 36);
memo.Add("plain {item/42} tail", 1, 2);
Check(memo.DrawLineCount >= 1, "item line should be laid out");
Check(memo.PointerMove(61, 0), "item token hit test");
memo.PointerDown(61, 0);
Check(clicks.Count == 1 && clicks[0].Flag == 42, "item click callback");

memo.AddTop("top", 3, 4, 5);
Check(memo.TopCount == 1 && memo.DrawTopLineCount == 1, "top line");
Check(memo.GetVisibleRows().First().ExpireTick == 5100,
    "pinned line timeout is specified in source seconds and converted to millisecond ticks");
memo.AutoScroll = true;
memo.Add("new", 1, 2);
Check(memo.Position >= 0 && memo.MaxValue >= memo.Position, "autoscroll bounds");

memo.DeleteTop(0);
Check(memo.TopCount == 0, "delete top");
memo.Delete(0);
Check(memo.Count == 1, "delete normal source line");

memo.SetLines(["a", "b"]);
Check(memo.Count == 2 && memo.Position >= 0, "set lines rebuilds and keeps scroll in range");
memo.Clear();
Check(memo.Count == 0 && memo.TopCount == 0 && memo.DrawLineCount == 0, "clear");

Console.WriteLine("DxMemo compatibility checks passed.");

sealed class TestHost : IDxMemoHost
{
    public TestRenderer Renderer { get; } = new();
    IDxMemoRenderer IDxMemoHost.Renderer => Renderer;
    public List<(string Text, int Flag)> Clicks { get; } = [];
    public uint TickCount => 100;
    public int ColorIndexToColor(int colorIndex) => colorIndex;
    public bool FileExists(string fileName) => false;
    public IReadOnlyList<string> ReadAllLines(string fileName) => [];
    public sealed class TestRenderer : IDxMemoRenderer
    {
        public int MeasureText(string fontName, int fontSize, string text) => text.Length * 10;
        public void DrawToken(DxMemoDrawLine row, DxMemoToken token, Rectangle bounds, Rectangle visibleBounds, bool selected, bool fontBackTransparent) { }
    }
}
