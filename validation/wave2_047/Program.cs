using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var male = new GameTexture(64, 72);
var female = new GameTexture(80, 90);
var male2 = new GameTexture(40, 42);
var female2 = new GameTexture(50, 52);
var images = new FakeImages(male, female, male2, female2);
var canvas = new FakeCanvas();
DxControl.Canvas = canvas;

var panel = new DxSexPanel { VirtualRect = new Rectangle(11, 13, 90, 90), VisibleRect = new Rectangle(11, 13, 90, 90) };
Check(panel.IsMale && !panel.UseSetting2 && panel.Width == 90 && panel.Height == 90, "Delphi defaults");
Check(panel.SexImageSetting.Male == -1 && panel.SexImageSetting.Female == -1, "signed image-index defaults");

var callbacks = 0;
panel.SetOnGetImage((object sender, ImageType imageType, ref IGameImages? result) => { callbacks++; Check(imageType == ImageType.PrguseWil, "default image type"); result = images; });
panel.SexImageSetting.Male = 0;
panel.SexImageSetting.Female = 1;
panel.SexImageSetting2.Male = 2;
panel.SexImageSetting2.Female = 3;
Check(callbacks >= 2 && ReferenceEquals(panel.SexImageSetting.Image, images), "image resolver callbacks");

var directCallbacks = 0;
GetImageHandler directResolver = (object sender, ImageType imageType, ref IGameImages? result) => { directCallbacks++; result = images; };
panel.OnGetImage = directResolver;
Check(ReferenceEquals(panel.SexImageSetting.OnGetImage, directResolver) &&
      ReferenceEquals(panel.SexImageSetting2.OnGetImage, directResolver) && directCallbacks == 2,
    "direct OnGetImage assignment propagates to both sex image settings");

var child = new PaintProbe();
panel.Controls.Add(child);
int start = 0, stop = 0;
panel.OnStartSubPaint = _ => start++;
panel.OnStopPaint = _ => stop++;

panel.Paint();
Check(ReferenceEquals(canvas.LastTexture, male) && canvas.LastSource == new Rectangle(0, 0, 64, 72), "male image draw");
Check(child.PaintCount == 1 && start == 1 && stop == 1, "child and paint callbacks");

panel.IsMale = false;
panel.Paint();
Check(ReferenceEquals(canvas.LastTexture, female), "female selection");

panel.UseSetting2 = true;
panel.IsMale = true;
panel.Paint();
Check(ReferenceEquals(canvas.LastTexture, male2), "secondary male setting");
panel.IsMale = false;
panel.Paint();
Check(ReferenceEquals(canvas.LastTexture, female2), "secondary female setting");

panel.SexImageSetting2.Female = -1;
panel.Paint();
Check(ReferenceEquals(canvas.LastTexture, female2), "negative selection emits no new image");

panel.AutoSize = true;
panel.UseSetting2 = false;
panel.IsMale = true;
Check(panel.Width == male.Width && panel.Height == male.Height, "autosize current sex image");
panel.SexImageSetting.Male = -2;
Check(panel.Width == male.Width, "missing index keeps prior dimensions");

panel.SexImageSetting.Male = int.MaxValue;
Check(panel.SexImageSetting.Male == int.MaxValue, "male field remains signed 32-bit integer");
panel.SexImageSetting.Female = int.MinValue;
Check(panel.SexImageSetting.Female == int.MinValue, "female field remains signed 32-bit integer");

var assigned = new DxSexPanel();
panel.MouseEvents = 0b10101;
panel.Align = 4;
panel.BorderColor.Up.Color = 0x00123456;
panel.BorderColor.Up.BackgroundColor = 0x00654321;
panel.BorderColor.Up.Name = "source-border";
panel.BorderColor.Up.Bold = false;
assigned.Assign(panel);
Check(assigned.IsMale == panel.IsMale && assigned.SexImageSetting.Male == int.MaxValue && assigned.SexImageSetting.Female == int.MinValue,
    "assignment preserves state and field widths");
Check(assigned.MouseEvents == panel.MouseEvents && assigned.Align == panel.Align,
    "assignment copies mouse-event set and alignment");
Check(assigned.BorderColor.Up.Color == 0x00123456 &&
      assigned.BorderColor.Up.BackgroundColor == 0x00654321 &&
      assigned.BorderColor.Up.Name == "source-border" && !assigned.BorderColor.Up.Bold,
    "assignment copies border color font state");

panel.BackgroundColor = 0x00765432;
panel.Designing = true;
int? frameColor = null;
panel.OnDesignFrame = (_, _, _, color) => frameColor = color;
panel.Paint();
Check(frameColor == 0x00123456, "design frame uses BorderColor.Up.Color");

Console.WriteLine("DxSexPanel checks passed.");

sealed class FakeImages(params IGameTexture?[] images) : IGameImages
{
    public IGameTexture? this[int index] => (uint)index < (uint)images.Length ? images[index] : null;
}

sealed class FakeCanvas : IGameCanvas
{
    public int BlendDefault => 0;
    public int BlendSrcAlphaColor => 1;
    public IGameTexture? LastTexture { get; private set; }
    public Rectangle LastSource { get; private set; }
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, int blendMode) { LastSource = source; LastTexture = texture; }
    public void Draw(int x, int y, IGameTexture texture, int blendMode) => LastTexture = texture;
    public void StretchDraw(Rectangle destination, Rectangle source, IGameTexture texture, int blendMode) => LastTexture = texture;
    public void FillRectAlpha(Rectangle rectangle, int color, byte alpha) { }
    public void FrameRect(Rectangle rectangle, int color) { }
    public void Draw(int x, int y, IGameTexture texture, ImageBlendMode blend) => LastTexture = texture;
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, ImageBlendMode blend) { LastSource = source; LastTexture = texture; }
    public void FillRectAlpha(Rectangle rectangle, Color color, byte alpha) { }
    public void FrameRect(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, Color color) { }
}

sealed class PaintProbe : DxControl
{
    public int PaintCount { get; private set; }
    public override void Paint() => PaintCount++;
}
