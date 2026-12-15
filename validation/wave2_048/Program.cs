using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var host = new TestHost();
var bar = new TDxTrackBar(host);
Check(bar.Width == 100 && bar.Height == 20 && bar.AutoSize, "constructor defaults");
Check(bar.Min == 0 && bar.Max == 10 && bar.Position == 0, "range defaults");

bar.Position = 5;
bar.Min = 6;
Check(bar.Position == 6, "raising Min clamps the existing value");
bar.Max = 4;
Check(bar.Position == 4, "lowering Max clamps the existing value");
bar.Min = 0;
bar.Max = 10;
bar.Position = 99;
Check(bar.Position == 99, "Delphi setter stores the original out-of-range value when current value differs from clamp");
bar.Position = 99;
Check(bar.Position == 99, "Delphi setter leaves current value when it already equals the clamp");
bar.Position = 5;

var image = new TestImages();
bar.SliderIndex.Image = image;
bar.SliderIndex.Up = 0;
bar.ImageIndex.Image = image;
bar.ImageIndex.Up = 1;
bar.ImageIndex.Down = 2;

int changing = 0, changed = 0;
bar.OnChanggingPosition += _ => changing++;
bar.OnChangedPosition += _ => changed++;

// Thumb at (55,26), sized 10x8 for a 100x20 control at (10,20), range 0..10, value 5.
bar.MouseMove(0, 60, 30);
Check(bar.IsHotSlider && host.BaseMoves == 1, "hover detects the thumb after base mouse move");
bar.MouseDown(TrackBarMouseButton.Right, 0, 60, 30);
Check(bar.IsDownSlider && host.DownButtons == 1, "any mouse button starts dragging when thumb is hot");
bar.MouseMove(1, 110, 30);
Check(bar.Position == 10 && changing == 1, "drag clamps to Max and emits changing");
Check(host.BaseMoves == 1, "base move is suppressed while dragging");
bar.MouseMove(1, -50, 30);
Check(bar.Position == 0 && changing == 2, "drag clamps to Min and emits changing for each move");
bar.MouseUp(TrackBarMouseButton.Right, 0, -50, 30);
Check(!bar.IsDownSlider && changed == 1 && host.UpButtons == 1, "mouse up always emits changed");
bar.DoMouseUp();
Check(changed == 2, "deactivation callback also emits changed");

bar.Position = 5;
bar.Paint();
Check(host.BasePaints == 1 && host.Frames == 1, "paint calls base and design frame");
Check(host.Clipped.Count == 2, "background and filled track images are drawn");
Check(host.Clipped[0].TextureId == 1 && host.Clipped[0].Clip == host.VisibleRect, "background face clipping");
Check(host.Clipped[1].TextureId == 2 && host.Clipped[1].Clip.Right == 60, "filled face clips at mapped thumb progress");
Check(host.Drawn.Count == 1 && host.Drawn[0] == new Point(55, 26), "thumb maps value to travel width and centers vertically");
Check(image.GrayscaleRequests.All(x => !x), "enabled drawing uses colored images");

var disabledHost = new TestHost { Enabled = false };
var disabled = new TDxTrackBar(disabledHost);
disabled.SliderIndex.Image = image;
disabled.SliderIndex.Up = 0;
disabled.Paint();
Check(image.GrayscaleRequests.Contains(true), "disabled image lookup requests grayscale artwork");

var zeroRange = new TDxTrackBar(new TestHost());
zeroRange.Min = 4;
zeroRange.Max = 4;
zeroRange.SliderIndex.Image = image;
zeroRange.SliderIndex.Up = 0;
zeroRange.MouseMove(0, 10, 10);
Check(!zeroRange.IsHotSlider, "zero-width value range cannot acquire the thumb");
Console.WriteLine("DxTrackBar mapping, drag, paint, and event-boundary checks passed.");

sealed class TestImages : ITrackBarImages
{
    private readonly Dictionary<int, IGameTexture> _textures = new()
    {
        [0] = new GameTexture(10, 8, nativeHandle: 0),
        [1] = new GameTexture(100, 20, nativeHandle: 1),
        [2] = new GameTexture(100, 20, nativeHandle: 2)
    };
    public List<bool> GrayscaleRequests { get; } = new();
    public IGameTexture? GetImage(int index, bool grayscale)
    {
        GrayscaleRequests.Add(grayscale);
        return _textures.GetValueOrDefault(index);
    }
}

sealed class TestHost : IDxTrackBarHost
{
    public Rectangle VirtualRect { get; set; } = new(10, 20, 0, 0);
    public int Width { get => VirtualRect.Width; set => VirtualRect = new Rectangle(VirtualRect.Left, VirtualRect.Top, value, VirtualRect.Height); }
    public int Height { get => VirtualRect.Height; set => VirtualRect = new Rectangle(VirtualRect.Left, VirtualRect.Top, VirtualRect.Width, value); }
    public Rectangle VisibleRect { get; set; } = new(10, 20, 100, 20);
    public bool Enabled { get; set; } = true;
    public bool Designing { get; set; } = true;
    public int BorderColorUp => 0x123456;
    public int BlendMode => 7;
    public Action<TDxTrackBar>? OnStartPaint { get; set; }
    public Action<TDxTrackBar>? OnPaint { get; set; }
    public int BasePaints { get; private set; }
    public int Frames { get; private set; }
    public int BaseMoves { get; private set; }
    public int DownButtons { get; private set; }
    public int UpButtons { get; private set; }
    public List<(int TextureId, Rectangle Clip)> Clipped { get; } = new();
    public List<Point> Drawn { get; } = new();
    public void BasePaint() => BasePaints++;
    public void DrawDesignFrame(Rectangle virtualRect, Rectangle visibleRect, int color) => Frames++;
    public void DrawClippedImage(Rectangle destination, Rectangle virtualRect, Rectangle clipRect, IGameTexture texture, int blendMode) =>
        Clipped.Add((Convert.ToInt32(texture.NativeHandle), clipRect));
    public void DrawImage(int x, int y, IGameTexture texture, int blendMode) => Drawn.Add(new Point(x, y));
    public void BaseMouseDown(TrackBarMouseButton button, int shift, int x, int y) => DownButtons++;
    public void BaseMouseMove(int shift, int x, int y) => BaseMoves++;
    public void BaseMouseUp(TrackBarMouseButton button, int shift, int x, int y) => UpButtons++;
    public void BaseDoMouseUp() => UpButtons++;
}
