using GameOfGeeM2.CSharp.ClientHGE;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var window = new DrawScreenHintWindow();
window.Show(98, 48,
    [new("icon", 30, 12, IsItemIconText: true, Alignment: DrawScreenTextAlignment.Right),
     new("short", 12, 15, Alignment: DrawScreenTextAlignment.Center)],
    screenWidth: 100, screenHeight: 60,
    new DrawScreenInsets(4, 3, 5, 2), drawUp: true, drawLeft: true);
Check(window.Width == 33, "Delphi border and row width arithmetic");
Check(window.Height == 27, "Delphi row height and border arithmetic");
Check(window.X == 65 && window.Y == 21, "draw-left/up placement");
Check(window.HintRect == DrawScreenRect.FromXYWH(65, 21, 33, 27), "hint rectangle");
var placements = window.GetPlacements();
Check(placements.Count == 2, "row placement count");
Check(placements[0].LineRect.Left == 57, "right-aligned icon row uses shared icon width and source offsets");
Check(placements[1].LineRect.Left == 70, "centered row uses integer division and right border");

window.SetPosition(-5, -7);
Check(window.HintRect.Left == 0 && window.HintRect.Top == 0, "property setters clamp lower edge");
window.SetPosition(98, 55);
Check(window.HintRect.Right == 131 && window.HintRect.Bottom == 82, "property setters retain Delphi no-upper-clamp behavior");

var renderer = new Renderer();
var drawWindow = new DrawScreenHintWindow();
drawWindow.Show(1, 1,
    [new("first", 20, 10), new("second", 22, 12)],
    200, 100, new DrawScreenInsets(0, 0, 0, 0));
renderer.TopLayerRows.Add("first");
drawWindow.Draw(renderer, 200, 100);
Check(renderer.Events.SequenceEqual(["background", "normal:first", "normal:second", "top:first", "top:second"]),
    "normal rows draw first, special image pass follows over every row");

using var manager = new DrawScreenHintManager();
var oldWindow = manager.Show(0, 0, [new("old", 1, 1)], 100, 100, default);
var currentWindow = manager.Show(0, 0, [new("new", 1, 1)], 100, 100, default);
Check(!oldWindow.Visible && currentWindow.Visible && manager.Count == 2, "new show hides but retains older window until draw");
manager.Draw(new Renderer(), 100, 100);
Check(manager.Count == 1 && ReferenceEquals(manager[0], currentWindow), "draw removes hidden prior windows");
manager.Clear();
Check(manager.Count == 0, "clear removes all hints");

var router = new DrawScreenInputRouter();
router.KeyPress('x');
router.MouseDown(0, 0, 2, 3); // Nil CurrentScene is a no-op.
var scene = new Scene();
router.CurrentScene = scene;
router.KeyPress('a');
router.KeyDown(13, 3);
router.MouseMove(1, 4, 5);
router.MouseDown(2, 3, 6, 7);
Check(scene.Events.SequenceEqual(["press:a", "down:13:3", "move:1:4:5", "mouse:2:3:6:7"]), "scene input forwarding");

Console.WriteLine("DrawScrn hint layout, manager, rendering passes, and input routing checks passed.");

sealed class Renderer : IDrawScreenHintRenderer
{
    public List<string> Events { get; } = new();
    public HashSet<string> TopLayerRows { get; } = new();
    public void DrawBackground(DrawScreenRect hintRect, bool showBackground) => Events.Add("background");
    public void PaintWithoutTopLayerImages(DrawScreenHintRow row, DrawScreenHintPlacement placement, ref bool haveTopLayerImage)
    {
        Events.Add($"normal:{row.Content}");
        haveTopLayerImage |= TopLayerRows.Contains((string?)row.Content ?? "");
    }
    public void PaintTopLayerImages(DrawScreenHintRow row, DrawScreenHintPlacement placement) => Events.Add($"top:{row.Content}");
}

sealed class Scene : IDrawScreenSceneInput
{
    public List<string> Events { get; } = new();
    public void KeyPress(char key) => Events.Add($"press:{key}");
    public void KeyDown(ushort key, uint shiftState) => Events.Add($"down:{key}:{shiftState}");
    public void MouseMove(uint shiftState, int x, int y) => Events.Add($"move:{shiftState}:{x}:{y}");
    public void MouseDown(int button, uint shiftState, int x, int y) => Events.Add($"mouse:{button}:{shiftState}:{x}:{y}");
}
