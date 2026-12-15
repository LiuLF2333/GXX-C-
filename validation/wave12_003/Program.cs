using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var canvas = new RecordingCanvas();
DxControl.Canvas = canvas;
var texture = new GameTexture(64, 64, new Rectangle(7, 11, 32, 24));
var control = new TestDxControl();

control.Draw(new Rectangle(100, 200, 40, 30), new Rectangle(110, 205, 20, 15), texture);

Check(canvas.X == 110 && canvas.Y == 205, "destination uses the clipped top-left");
Check(canvas.Source == new Rectangle(17, 16, 20, 15), "source starts at client origin plus the clipped destination offset");
Check(ReferenceEquals(canvas.Texture, texture), "draw forwards the production texture");
Check(canvas.BlendMode == 2, "draw preserves the production blend mode");
Console.WriteLine("DxImageForm clipping checks passed.");

sealed class TestDxControl : DxControl
{
    public void Draw(Rectangle destination, Rectangle clip, IGameTexture texture) =>
        DrawRect(destination, destination, clip, texture);
}

sealed class RecordingCanvas : IGameCanvas
{
    public int X { get; private set; }
    public int Y { get; private set; }
    public Rectangle Source { get; private set; }
    public IGameTexture? Texture { get; private set; }
    public int BlendMode { get; private set; }
    public int BlendDefault => 0;
    public int BlendSrcAlphaColor => 1;

    public void Draw(int x, int y, Rectangle source, IGameTexture texture, int blendMode)
    {
        X = x;
        Y = y;
        Source = source;
        Texture = texture;
        BlendMode = blendMode;
    }

    public void Draw(int x, int y, IGameTexture texture, int blendMode) => throw new NotImplementedException();
    public void StretchDraw(Rectangle destination, Rectangle source, IGameTexture texture, int blendMode) => throw new NotImplementedException();
    public void FillRectAlpha(Rectangle rectangle, int color, byte alpha) => throw new NotImplementedException();
    public void FrameRect(Rectangle rectangle, int color) => throw new NotImplementedException();
    public void Draw(int x, int y, IGameTexture texture, ImageBlendMode blend) => throw new NotImplementedException();
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, ImageBlendMode blend) => throw new NotImplementedException();
    public void FillRectAlpha(Rectangle rectangle, Color color, byte alpha) => throw new NotImplementedException();
    public void FrameRect(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, Color color) => throw new NotImplementedException();
}
