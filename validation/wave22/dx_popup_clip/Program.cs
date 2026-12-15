using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

var host = new Host();
using var menu = new TDxPopupMenu(host, new Renderer());
menu.Items.AddObject("item");
menu.VisibleRect = new Rectangle(200, 80, 10, 20);
menu.VirtualRect = new Rectangle(10, 80, 150, 40);
var text = menu.BuildPaintPlan().Single(c => c.Kind == DxPopupMenuDrawKind.ItemText);
var expected = Rectangle.FromLTRB(200, 85, 45, 100);
if (text.ClipRectangle != expected)
    throw new InvalidOperationException($"Delphi ShortRect clip mismatch: {text.ClipRectangle} != {expected}");
Console.WriteLine("DxPopupMenu visible clip checks passed");

sealed class Host : IDxPopupMenuHost
{
    public bool Designing => false;
    public int CurrentFontHeight => 12;
    public int RootHeight => 480;
    public bool HasPopupMenu => false;
    public bool OwnerIsPopupMenu => false;
    public void BringToFront() { }
    public void SetFocus() { }
    public void FocusPopupMenu() { }
    public void SetActiveMenu(TDxPopupMenu? menu) { }
    public void ClearActiveMenu(TDxPopupMenu menu) { }
    public void SetOwnerVisible(bool visible) { }
    public void PaintVisibleChildren() { }
}

sealed class Renderer : IDxPopupMenuRenderer
{
    public bool Enabled => true;
    public bool MouseDowned => false;
    public bool MouseMoveed => false;
    public void BeforePaint() { }
    public bool HasFont(DxPopupMenuTextState state) => true;
    public Size MeasureText(DxPopupMenuTextState state, string text) => new(text.Length * 8, 16);
    public int TextHeight(DxPopupMenuTextState state, string sample) => 16;
    public void Draw(DxPopupMenuDrawCommand command, Rectangle virtualRect, Rectangle visibleRect) { }
}
