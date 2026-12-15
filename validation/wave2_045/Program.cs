using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Equal<T>(T expected, T actual, string name)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
}

var host = new TestHost
{
    VirtualRect = new Rectangle(10, 20, 100, 40),
    VisibleRect = new Rectangle(10, 20, 100, 40),
    AutoSize = true
};
var control = new DxImageProgress(host);
var images = new TestImages();
images.Set(3, new GameTexture(80, 15));
images.Set(4, new GameTexture(90, 20));
control.ProgressSetting.OnGetImage = (object sender, ImageType type, ref IGameImages? image) => image = images;
control.ProgressSetting.ImageBG = 3;
Equal(80, host.Width, "autosize width from background");
Equal(15, host.Height, "autosize height from background");
control.ProgressSetting.ImageProgress = 4;
control.ProgressSetting.ImageProgressX = 5;
control.ProgressSetting.ImageProgressY = -2;
control.ProgressSetting.Min = 20;
control.ProgressSetting.Max = 120;
control.ProgressSetting.Value = 70;
control.ProgressSetting.ValueType = ProgressValueType.ValueAndMax;
control.ProgressSetting.ValuePrefix = "HP:";
control.ProgressSetting.ValueSplite = "/";
control.ProgressSetting.ValueSuffix = "!";
control.ProgressSetting.Font.Bold = true;
control.Paint();

Equal(2, host.TestCanvas.DrawCalls.Count, "background and progress calls");
DrawCall bg = host.TestCanvas.DrawCalls[0];
Equal(new Rectangle(0, 0, 80, 15), bg.Source, "background clips to control size");
Equal(new Point(10, 20), bg.Point, "background origin follows virtual rect");
DrawCall pg = host.TestCanvas.DrawCalls[1];
Equal(new Rectangle(0, 0, 63, 20), pg.Source, "progress fraction retains source's min/max arithmetic");
Equal(new Point(15, 18), pg.Point, "progress offset");
Equal("HP:70/120!", host.TestFonts.LastText, "value text formatting");
Equal(new Rectangle(10, 20, host.TestFonts.Glyphs.Max(g => g.Width) + 2, host.TestFonts.Glyphs.Sum(g => g.Height <= 0 ? 7 : g.Height) + 2),
    host.TestFonts.LastDestination, "caption size uses max glyph width plus bold expansion");
Equal(1, host.StartPaintCount, "start paint");
Equal(1, host.ChildPaintCount, "child paint");
Equal(1, host.StopPaintCount, "stop paint");

host.TestCanvas.DrawCalls.Clear();
int previousFontCalls = host.TestFonts.DrawCount;
control.ProgressSetting.Value = 19;
control.Paint();
Equal(1, host.TestCanvas.DrawCalls.Count, "value below min hides progress and caption");
Equal(previousFontCalls, host.TestFonts.DrawCount, "value below min does not invoke font renderer");

control.ProgressSetting.Value = 120;
control.ProgressSetting.ValueType = ProgressValueType.Percentage;
control.Paint();
Equal(previousFontCalls + 1, host.TestFonts.DrawCount, "percentage invokes font renderer");
Equal("HP:120%!", host.TestFonts.LastText, "percentage preserves prefix/suffix and source arithmetic (does not subtract Min)");

Console.WriteLine("DxImageProgress geometry, autosize, value text, and paint callbacks passed.");

sealed record DrawCall(Point Point, Rectangle Source);

sealed class TestTexture : IGameTexture
{
    public TestTexture(int width, int height) { Width = width; Height = height; }
    public int Width { get; }
    public int Height { get; }
    public Rectangle ClientRectangle => new(0, 0, Width, Height);
    public Rectangle ClientRect => ClientRectangle;
    public object? NativeHandle => null;
    public bool IsOpaqueAt(int x, int y) => true;
}

sealed class TestImages : IGameImages
{
    private readonly Dictionary<int, IGameTexture> _images = new();
    public IGameTexture? this[int index] => _images.GetValueOrDefault(index);
    public void Set(int index, IGameTexture texture) => _images[index] = texture;
}

sealed class TestCanvas : IGameCanvas
{
    public int BlendDefault => 0;
    public int BlendSrcAlphaColor => 1;
    public List<DrawCall> DrawCalls { get; } = new();
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, int blendMode) => DrawCalls.Add(new DrawCall(new Point(x, y), source));
    public void Draw(int x, int y, IGameTexture texture, int blendMode) => DrawCalls.Add(new DrawCall(new Point(x, y), texture.ClientRectangle));
    public void StretchDraw(Rectangle destination, Rectangle source, IGameTexture texture, int blendMode) { }
    public void FillRectAlpha(Rectangle rectangle, int color, byte alpha) { }
    public void FrameRect(Rectangle rectangle, int color) { }
    public void Draw(int x, int y, IGameTexture texture, ImageBlendMode blend) => Draw(x, y, texture, (int)blend);
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, ImageBlendMode blend) => Draw(x, y, source, texture, (int)blend);
    public void FillRectAlpha(Rectangle rectangle, Color color, byte alpha) { }
    public void FrameRect(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, Color color) { }
}

sealed class TestFontRenderer : IDxImageProgressFontRenderer
{
    public string LastText { get; private set; } = string.Empty;
    public IReadOnlyList<DxProgressGlyph> Glyphs { get; private set; } = Array.Empty<DxProgressGlyph>();
    public Rectangle LastDestination { get; private set; }
    public int DrawCount { get; private set; }
    public bool TryGetFont(string name, int size, int style, out object? font) { font = this; return true; }
    public IReadOnlyList<DxProgressGlyph> GetImageInfos(object font, string text)
    {
        LastText = text;
        Glyphs = text.Select((_, i) => new DxProgressGlyph(i == 0 ? 8 : 6, i == 1 ? 0 : 10)).ToArray();
        return Glyphs;
    }
    public int TextHeight(object font, string text) => 7;
    public void DrawCaption(object font, DxProgressFont settings, DxProgressValueAlignment alignment,
        IReadOnlyList<DxProgressGlyph> glyphs, Rectangle destination, Rectangle visibleRect,
        Rectangle virtualRect, int offsetX, int offsetY)
    {
        DrawCount++;
        LastDestination = destination;
    }
}

sealed class TestHost : IDxImageProgressHost
{
    public Rectangle VirtualRect { get; set; }
    public Rectangle VisibleRect { get; set; }
    public bool Visible { get; set; } = true;
    public bool Designing { get; set; }
    public bool AutoSize { get; set; }
    public int Width { get; set; } = 90;
    public int Height { get; set; } = 20;
    public int BorderColor => 0;
    public IGameCanvas Canvas { get; } = new TestCanvas();
    public TestCanvas TestCanvas => (TestCanvas)Canvas;
    public IDxImageProgressFontRenderer Fonts { get; } = new TestFontRenderer();
    public TestFontRenderer TestFonts => (TestFontRenderer)Fonts;
    public int StartPaintCount { get; private set; }
    public int ChildPaintCount { get; private set; }
    public int StopPaintCount { get; private set; }
    public void SetAutoSize(bool value) => AutoSize = value;
    public void AssignInheritedStateFrom(IDxImageProgressHost source) { }
    public void StartSubPaint(DxImageProgress sender) => StartPaintCount++;
    public void PaintChildControls(DxImageProgress sender) => ChildPaintCount++;
    public void StopPaint(DxImageProgress sender) => StopPaintCount++;
    public void FrameRect(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, int color) { }
}
