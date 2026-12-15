using System;
using System.Collections.Generic;
using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;
using GameOfGeeM2.CSharp.ClientHge.DxComponent.ComboBox;

var defaultFonts = new DxComboBoxFontSet();
CheckDelphiFont(defaultFonts.Up, 0x00FFFFFF, "Up");
CheckDelphiFont(defaultFonts.Hot, 0x00FFFFFF, "Hot");
CheckDelphiFont(defaultFonts.Down, 0x00FFFFFF, "Down");
CheckDelphiFont(defaultFonts.Checked, 0x00FFFFFF, "Checked");
CheckDelphiFont(defaultFonts.Disabled, unchecked((int)0x8000000F), "Disabled");

var popup = new FakePopup { Height = 30, RootHeight = 100 };
var renderer = new FakeRenderer();
using var combo = new TDxComboBox(renderer, popup, new Rectangle(10, 80, 100, 20));
CheckDelphiFont(combo.TextColor.Up, 0x00FFFFFF, "combo TextColor.Up");
CheckDelphiFont(combo.TextColor.Checked, 0x00FFFFFF, "combo TextColor.Checked");
combo.VisibleRect = combo.Rect;
combo.Items.Add("first");
combo.Items.Add("second");
if (popup.Items.Count != 2) throw new Exception("items weren't forwarded");
combo.MouseDown(MouseButton.Left, 0, 4, 4);
if (!popup.Visible || popup.Top != 50 || popup.Width != 100) throw new Exception("popup placement");
combo.ItemIndex = 1;
if (combo.Text != "second") throw new Exception("item index caption");
int selected = 0;
combo.OnSelect += _ => selected++;
popup.ItemIndex = 0;
popup.Raise(0, 0);
if (combo.Text != "first" || selected != 1) throw new Exception("selection callback");
combo.Paint();
if (renderer.PaintEvents != 1 || renderer.Triangles != 1 || renderer.Frames == 0 || renderer.Captions != 1)
    throw new Exception("paint path");
if (renderer.LastClip != new Rectangle(14, 80, 82, 20) ||
    renderer.LastTextViewport != new Rectangle(14, 80, 82, 20))
    throw new Exception($"button text viewport mismatch: {renderer.LastClip}");
combo.ShowButton = false;
combo.Paint();
if (renderer.LastClip != new Rectangle(14, 80, 92, 20) ||
    renderer.LastTextViewport != new Rectangle(14, 80, 92, 20))
    throw new Exception($"buttonless text viewport mismatch: {renderer.LastClip}");
combo.ShowButton = true;
combo.Resize(new Rectangle(-10, 4, 16, 16));
combo.VisibleRect = combo.Rect;
combo.Paint();
if (renderer.LastTextViewport != Rectangle.FromLTRB(-6, 4, -8, 20))
    throw new Exception($"minimum-width text viewport mismatch: {renderer.LastTextViewport}");
combo.Items.Add("third");
if (popup.Items.Count != 3) throw new Exception("live item update");

// DxComponents.ShortRect returns independently computed edges even if the rectangles
// do not overlap. Rectangle.Intersect would normalize this case to Rectangle.Empty.
combo.Resize(new Rectangle(10, 80, 100, 20));
combo.VisibleRect = new Rectangle(200, 80, 10, 20);
combo.Paint();
if (renderer.LastClip != Rectangle.FromLTRB(200, 80, 96, 100))
    throw new Exception($"disjoint clip must preserve Delphi ShortRect edges: {renderer.LastClip}");
Console.WriteLine("DxComboBox smoke passed");

static void CheckDelphiFont(DxComboBoxFont font, int expectedColor, string label)
{
    if (font.Name != string.Empty || font.Size != 9 || font.Style != 0 || !font.Bold || font.Color != expectedColor)
        throw new Exception($"{label} font defaults do not match Delphi TDxCaptionColor defaults: {font}");
}

sealed class FakePopup : IDxComboPopupMenu
{
    public IList<string> Items { get; } = new List<string>();
    public int ItemIndex { get; set; }
    public bool Visible { get; set; }
    public int Height { get; init; }
    public int RootHeight { get; init; }
    public int Left { get; set; }
    public int Top { get; set; }
    public int Width { get; set; }
    public event Action<int, int>? Clicked;
    public void Raise(int x, int y) => Clicked?.Invoke(x, y);
    public void SetOwner(TDxComboBox? owner) { }
}

sealed class FakeRenderer : IDxComboBoxRenderer
{
    public bool Enabled => true;
    public bool Transparent => true;
    public bool MouseDowned => false;
    public bool MouseMoveed => false;
    public bool DrawBorder => true;
    public int BackgroundColor => 0;
    public DxComboBoxFontSet BorderFonts { get; } = new();
    public int PaintEvents { get; private set; }
    public int Triangles { get; private set; }
    public int Frames { get; private set; }
    public int Captions { get; private set; }
    public Rectangle LastClip { get; private set; }
    public Rectangle LastTextViewport { get; private set; }
    public void DoPaint() { }
    public void RaisePaint(TDxComboBox sender) => PaintEvents++;
    public void FillRect(Rectangle rectangle, int color) { }
    public void FrameRect(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, int color) => Frames++;
    public DxComboBoxFont? FindFont(DxComboBoxFont font) => font;
    public IReadOnlyList<DxComboBoxGlyphLine> GetImageInfos(DxComboBoxFont font, string text) =>
        new[] { new DxComboBoxGlyphLine(text.Length * 4, 10) };
    public int TextHeight(DxComboBoxFont font, string sample) => 10;
    public void DrawCaption(DxComboBoxFont font, IReadOnlyList<DxComboBoxGlyphLine> lines,
        Rectangle destination, Rectangle clip, Rectangle virtualRect)
    {
        Captions++;
        LastClip = clip;
        LastTextViewport = virtualRect;
    }
    public void FillTriangle(Point p1, Point p2, Point p3, int color1, int color2, int color3) => Triangles++;
    public void BaseMouseDown(MouseButton button, int shift, int x, int y) { }
}
