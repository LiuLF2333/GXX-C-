using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var source = File.ReadAllText(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../../Client-HGE/DxComponent/DxImageForm.pas")));
Check(source.Contains("vtRect2 := vtRect", StringComparison.Ordinal), "Pascal destination anchor");
Check(source.Contains("DrawRect(vtRect2, vtRect, vbRect, Texture)", StringComparison.Ordinal), "Pascal DrawRect anchor");

var canvas = new RecordingCanvas();
DxControl.Canvas = canvas;
var images = new SingleImageSet(new GameTexture(8, 6, new Rectangle(2, 3, 8, 6)));
var form = new DxImageForm
{
    VirtualRect = new Rectangle(100, 200, 40, 30),
    VisibleRect = new Rectangle(100, 200, 40, 30)
};
form.ImageIndex.Image = images;
form.ImageIndex.Up = 0;
form.ImageIndex.OffsetX = 5;
form.ImageIndex.OffsetY = 7;
form.Paint();
// The offset destination is clipped by the visible rectangle (100,200,40,30),
// so only the intersecting 35x23 portion reaches the canvas.
Check(canvas.Destination == new Rectangle(105, 207, 35, 23), "DrawRect must preserve form bounds after image offset");
Console.WriteLine("DxImageForm draw-bounds checks passed.");

sealed class SingleImageSet : IGameImages
{
    private readonly IGameTexture _texture;
    public SingleImageSet(IGameTexture texture) => _texture = texture;
    public IGameTexture? this[int index] => index == 0 ? _texture : null;
}

sealed class RecordingCanvas : IGameCanvas
{
    public Rectangle Destination { get; private set; }
    public int BlendDefault => 2;
    public int BlendSrcAlphaColor => 1;
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, int blendMode)
        => Destination = new Rectangle(x, y, source.Width, source.Height);
    public void Draw(int x, int y, IGameTexture texture, int blendMode) { }
    public void StretchDraw(Rectangle destination, Rectangle source, IGameTexture texture, int blendMode) { }
    public void FillRectAlpha(Rectangle rectangle, int color, byte alpha) { }
    public void FrameRect(Rectangle rectangle, int color) { }
    public void Draw(int x, int y, IGameTexture texture, ImageBlendMode blend) { }
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, ImageBlendMode blend) { }
    public void FillRectAlpha(Rectangle rectangle, Color color, byte alpha) { }
    public void FrameRect(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, Color color) { }
}
