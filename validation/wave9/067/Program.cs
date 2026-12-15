using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

var source = new DxImageProgress(new TestHost());
var destination = new DxImageProgress(new TestHost());
var setting = source.ProgressSetting;
setting.ImageType = ImageType.PrguseWil;
setting.ImageBG = 7;
setting.ImageProgress = 8;
setting.ImageProgressX = 70;
setting.ImageProgressY = 80;
setting.Font.Name = "Arial";
setting.Font.Size = 15;
setting.Font.Style = 3;
setting.Font.Color = 0x00ABCDEF;
setting.Font.BackgroundColor = 0x00112233;
setting.Font.Bold = true;
setting.ValueType = ProgressValueType.Percentage;
setting.ValueSplite = "/";
setting.ValueAlignment = DxProgressValueAlignment.Right;
setting.ValuePrefix = "HP ";
setting.ValueSuffix = "!";
setting.Max = 1000;
setting.Min = 10;
setting.Value = 450;
GetImageHandler callback = static (object sender, ImageType type, ref IGameImages? image) => { };
setting.OnGetImage = callback;

destination.ProgressSetting.ImageProgressX = 13;
destination.ProgressSetting.ImageProgressY = 17;
destination.ProgressSetting.Assign(setting);

var assigned = destination.ProgressSetting;
Check(assigned.OnGetImage == callback, "OnGetImage reference is copied");
Check(assigned.ImageType == setting.ImageType, "image type is copied");
Check(assigned.Font.Name == setting.Font.Name && assigned.Font.Size == setting.Font.Size &&
      assigned.Font.Style == setting.Font.Style && assigned.Font.Color == setting.Font.Color &&
      assigned.Font.BackgroundColor == setting.Font.BackgroundColor && assigned.Font.Bold == setting.Font.Bold,
    "font settings are copied");
Check(assigned.ImageBG == setting.ImageBG && assigned.ImageProgress == setting.ImageProgress,
    "image indexes are copied");
Check(assigned.ValueType == setting.ValueType && assigned.ValueSplite == setting.ValueSplite &&
      assigned.ValueAlignment == setting.ValueAlignment && assigned.ValuePrefix == setting.ValuePrefix &&
      assigned.ValueSuffix == setting.ValueSuffix, "value display settings are copied");
Check(assigned.Max == setting.Max && assigned.Min == setting.Min && assigned.Value == setting.Value,
    "range and current value are copied");
Check(assigned.ImageProgressX == 13 && assigned.ImageProgressY == 17,
    "Delphi leaves both target progress offsets unchanged");

Console.WriteLine("Wave9/067 production DxProgressSetting.Assign checks passed.");

sealed class TestHost : IDxImageProgressHost
{
    private readonly IGameCanvas _canvas = new TestCanvas();
    private readonly IDxImageProgressFontRenderer _fonts = new TestFonts();
    public Rectangle VirtualRect => Rectangle.Empty;
    public Rectangle VisibleRect => Rectangle.Empty;
    public bool Visible => true;
    public bool Designing => false;
    public bool AutoSize { get; private set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public int BorderColor => 0;
    public IGameCanvas Canvas => _canvas;
    public IDxImageProgressFontRenderer Fonts => _fonts;
    public void SetAutoSize(bool value) => AutoSize = value;
    public void AssignInheritedStateFrom(IDxImageProgressHost source) { }
    public void FrameRect(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, int color) { }
    public void StartSubPaint(DxImageProgress sender) { }
    public void PaintChildControls(DxImageProgress sender) { }
    public void StopPaint(DxImageProgress sender) { }
}

sealed class TestCanvas : IGameCanvas
{
    public int BlendDefault => 0;
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, int blendMode) { }
}

sealed class TestFonts : IDxImageProgressFontRenderer
{
    public bool TryGetFont(string name, int size, int style, out object? font)
    {
        font = null;
        return false;
    }
    public IReadOnlyList<DxProgressGlyph> GetImageInfos(object font, string text) => Array.Empty<DxProgressGlyph>();
    public int TextHeight(object font, string text) => 0;
    public void DrawCaption(object font, DxProgressFont settings, DxProgressValueAlignment alignment,
        IReadOnlyList<DxProgressGlyph> glyphs, Rectangle destination, Rectangle visibleRect,
        Rectangle virtualRect, int offsetX, int offsetY) { }
}
