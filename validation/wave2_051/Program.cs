using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;
using GameOfGeeM2.CSharp.ClientHge.DxComponent.Label;

var host = new FakeHost();
var label = new TDxLabel(host);
if (!label.State.Transparent || !label.State.AutoSize || label.State.Width != 32 || label.State.Height != 16)
    throw new InvalidOperationException("TDxLabel defaults differ from Delphi constructor.");

label.State.Width = 77;
label.State.Height = 31;
host.Fonts.Available = false;
label.State.Caption = "font missing";
label.RowSpacing = 1;
if (label.State.Width != 77 || label.State.Height != 31)
    throw new InvalidOperationException("Missing HGE font must leave the existing size unchanged.");
host.Fonts.Available = true;

host.Fonts.Lines = [new DxLabelImageLine(12, 5), new DxLabelImageLine(8, 0)];
host.Fonts.Height = 11;
label.State.Caption = "two lines";
label.State.CaptionColor.Up = host.Fonts.DefaultFont with { Bold = true };
label.RowSpacing = 2;
if (label.State.Width != 14 || label.State.Height != 28)
    throw new InvalidOperationException($"AutoSize mismatch: {label.State.Width}x{label.State.Height}.");

label.ExpandLineHeight = 3;
label.State.VirtualRect = new Rectangle(10, 20, 40, 30);
label.State.VisibleRect = new Rectangle(12, 22, 30, 20);
label.State.CaptionDownOffsetX = 4;
label.State.CaptionDownOffsetY = 5;
label.State.Alignment = DxLabelTextAlignment.Center;
label.State.DrawBorder = true;
host.MouseDowned = true;
host.Fonts.Lines = [new DxLabelImageLine(10, 4), new DxLabelImageLine(6, 0)];
label.Paint();
var draw = host.Fonts.LastDraw ?? throw new InvalidOperationException("Caption did not draw.");
if (!ReferenceEquals(draw.Font, label.State.CaptionColor.Down) || draw.OffsetX != 4 || draw.OffsetY != 5 ||
    draw.Destination != new Rectangle(10, 20, 12, 23) || draw.Alignment != DxLabelTextAlignment.Center ||
    draw.ExpandLineHeight != 3)
    throw new InvalidOperationException("Pressed caption draw arguments differ from Delphi behavior.");
if (host.BorderFrames != 2 || host.LastBorderColor != label.State.BorderColor.Down.Color)
    throw new InvalidOperationException("Pressed bold border state/inner frame mismatch.");

host.MouseDowned = false;
label.State.Style = DxLabelButtonStyle.Radio;
label.Paint();
if (host.Fonts.LastDraw?.OffsetX != 0 || host.Fonts.LastDraw?.OffsetY != 0)
    throw new InvalidOperationException("Non-button style must clear pressed caption offsets.");

host.HasRealAreaHandler = true;
host.RealArea = (x, y) => x == 3 && y == 4;
if (!label.InRange(13, 24) || label.InRange(12, 22) || label.InRange(42, 24))
    throw new InvalidOperationException("Visible-rectangle / real-area hit test mismatch.");

var assignedHost = new FakeHost();
var assigned = new TDxLabel(assignedHost);
label.State.Left = 5;
label.State.Top = 6;
label.State.Caption = "copy";
label.RowSpacing = 7;
label.ExpandLineHeight = 9;
label.State.CaptionColor.Up = new DxLabelFont("Copied", 15, 2, true, 123, 456);
assigned.Assign(label);
if (assigned.State.Left != 5 || assigned.State.Top != 6 || assigned.State.Caption != "copy" ||
    assigned.RowSpacing != 7 || assigned.ExpandLineHeight != 9 || assigned.State.CaptionColor.Up.Name != "Copied" ||
    ReferenceEquals(assigned.State.CaptionColor.Up, label.State.CaptionColor.Up))
    throw new InvalidOperationException("Assign must copy control state and deep-copy font records.");

Console.WriteLine("DxLabel compatibility checks passed.");

sealed class FakeHost : IDxLabelHost
{
    public DxLabelControlState State { get; } = new();
    public IGameCanvas Canvas { get; } = new GameCanvasStub();
    public FakeFonts Fonts { get; } = new();
    IDxLabelFontRenderer IDxLabelHost.Fonts => Fonts;
    public bool MouseDowned { get; set; }
    public bool MouseMoveed { get; set; }
    public bool HasRealAreaHandler { get; set; }
    public Func<int, int, bool> RealArea { get; set; } = (_, _) => true;
    public int BorderFrames { get; private set; }
    public int LastBorderColor { get; private set; }
    public void DoPaint() { }
    public void RaisePaint() { }
    public void Invalidate() { }
    public void FillBackground(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, int color) { }
    public void FrameBorder(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, int color)
    {
        BorderFrames++;
        LastBorderColor = color;
    }
    public bool TestRealArea(int localX, int localY) => RealArea(localX, localY);
}

sealed class FakeFonts : IDxLabelFontRenderer
{
    public DxLabelFont DefaultFont { get; } = new("Arial", 12, 0, false, unchecked((int)0xFFFFFFFF), unchecked((int)0xFF000000));
    public bool Available { get; set; } = true;
    public IReadOnlyList<DxLabelImageLine> Lines { get; set; } = [];
    public int Height { get; set; } = 10;
    public DrawCall? LastDraw { get; private set; }
    public bool HasFont(DxLabelFont font) => Available;
    public IReadOnlyList<DxLabelImageLine> GetImageInfos(DxLabelFont font, string caption) => Lines;
    public int TextHeight(DxLabelFont font, string text) => Height;
    public void DrawCaption(DxLabelFont font, IReadOnlyList<DxLabelImageLine> imageLines,
        Rectangle destination, Rectangle visibleRect, Rectangle virtualRect,
        int offsetX, int offsetY, int expandLineHeight, DxLabelTextAlignment alignment)
    {
        LastDraw = new DrawCall(font, destination, offsetX, offsetY, expandLineHeight, alignment);
    }
    public sealed record DrawCall(DxLabelFont Font, Rectangle Destination, int OffsetX, int OffsetY,
        int ExpandLineHeight, DxLabelTextAlignment Alignment);
}

sealed class GameCanvasStub : IGameCanvas
{
    public int BlendDefault => 0;
    public int BlendSrcAlphaColor => 1;
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, int blendMode) { }
    public void Draw(int x, int y, IGameTexture texture, int blendMode) { }
    public void StretchDraw(Rectangle destination, Rectangle source, IGameTexture texture, int blendMode) { }
    public void FillRectAlpha(Rectangle rectangle, int color, byte alpha) { }
    public void FrameRect(Rectangle rectangle, int color) { }
    public void Draw(int x, int y, IGameTexture texture, ImageBlendMode blend) { }
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, ImageBlendMode blend) { }
    public void FillRectAlpha(Rectangle rectangle, Color color, byte alpha) { }
    public void FrameRect(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, Color color) { }
}
