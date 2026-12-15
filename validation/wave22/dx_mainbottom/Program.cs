using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;
using MainBottom = GameOfGeeM2.CSharp.ClientHge.DxComponent.MainBottomForm;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var form = new MainBottom.DxMainBottomForm(new NullCanvas());
var images = new StubImages(new GameTexture(5, 6));
var changed = 0;
form.LeftImage.Changed += (_, _) => changed++;
form.LeftImage.Image = images;
Check(ReferenceEquals(form.LeftImage.Image, images), "TDxMainBottomImage.Image must be assignable");
Check(changed == 1, "Image setter must raise one OnChange notification");
form.LeftImage.Image = images;
Check(changed == 1, "assigning the same image must not raise a duplicate notification");

var source = new MainBottom.MainBottomImage();
source.Image = images;
source.Index = 0;
var target = new MainBottom.MainBottomImage();
target.Assign(source);
Check(ReferenceEquals(target.Image, images) && target.Index == 0,
    "Assign must copy the Delphi writable Image property and index");

Console.WriteLine("MainBottom Image property checks passed.");

sealed class StubImages(params IGameTexture?[] values) : IGameImages
{
    public IGameTexture? this[int index] => (uint)index < (uint)values.Length ? values[index] : null;
}

sealed class NullCanvas : IGameCanvas
{
    public int BlendDefault => 0;
    public int BlendSrcAlphaColor => 1;
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, int blend) { }
    public void Draw(int x, int y, IGameTexture texture, int blend) { }
    public void StretchDraw(Rectangle destination, Rectangle source, IGameTexture texture, int blend) { }
    public void FillRectAlpha(Rectangle rectangle, int color, byte alpha) { }
    public void FrameRect(Rectangle rectangle, int color) { }
    public void Draw(int x, int y, IGameTexture texture, ImageBlendMode blend) { }
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, ImageBlendMode blend) { }
    public void FillRectAlpha(Rectangle rectangle, Color color, byte alpha) { }
    public void FrameRect(Rectangle destination, Rectangle visible, Rectangle clip, Color color) { }
}
