using System.Drawing;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

// This enum lives in DxComponents.cs in the full application. The manifest check
// compiles the assigned units without pulling that broad UI implementation in.
public enum ProgressValueType { None, ValueAndMax, Value, Percentage }

sealed class ProgressHost : IDxImageProgressHost
{
    public Rectangle VirtualRect { get; } = new(0, 0, 100, 20);
    public Rectangle VisibleRect { get; } = new(0, 0, 100, 20);
    public bool Visible => true;
    public bool Designing => false;
    public bool AutoSize { get; private set; }
    public int Width { get; set; } = 90;
    public int Height { get; set; } = 20;
    public int BorderColor => 0;
    public IGameCanvas Canvas { get; } = new NullCanvas();
    public IDxImageProgressFontRenderer Fonts { get; } = new NullFontRenderer();
    public IDxImageProgressHost? InheritedStateSource { get; private set; }

    public void SetAutoSize(bool value) => AutoSize = value;
    public void AssignInheritedStateFrom(IDxImageProgressHost source) => InheritedStateSource = source;
    public void FrameRect(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, int color) { }
    public void StartSubPaint(DxImageProgress sender) { }
    public void PaintChildControls(DxImageProgress sender) { }
    public void StopPaint(DxImageProgress sender) { }
}

sealed class NullCanvas : IGameCanvas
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

sealed class NullFontRenderer : IDxImageProgressFontRenderer
{
    public bool TryGetFont(string name, int size, int style, out object? font) { font = null; return false; }
    public IReadOnlyList<DxProgressGlyph> GetImageInfos(object font, string text) => Array.Empty<DxProgressGlyph>();
    public int TextHeight(object font, string text) => 0;
    public void DrawCaption(object font, DxProgressFont settings, DxProgressValueAlignment alignment,
        IReadOnlyList<DxProgressGlyph> glyphs, Rectangle destination, Rectangle visibleRect,
        Rectangle virtualRect, int offsetX, int offsetY) { }
}
