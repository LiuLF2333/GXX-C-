using System.Drawing;
using MainBottom = GameOfGeeM2.CSharp.ClientHge.DxComponent.MainBottomForm;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
var form = new MainBottom.DxMainBottomForm(new FakeCanvas());
var images = new FakeImages(new GameTexture(8, 9));

var sourceImage = form.LeftImage;
var targetImage = form.RightImage;
var imageCalls = new List<ImageType>();
sourceImage.OnGetImage = (_, type) => { imageCalls.Add(type); return images; };
sourceImage.ImageType = ImageType.UiWil;
imageCalls.Clear();
targetImage.Assign(sourceImage);
Check(imageCalls.SequenceEqual(new[] { ImageType.PrguseWil, ImageType.UiWil }) && ReferenceEquals(targetImage.Image, images),
    "TDxMainBottomImage.Assign keeps Delphi resolver setter ordering");

var sourceAnimation = form.Animations[0];
var targetAnimation = form.Animations[1];
var animationCalls = new List<ImageType>();
sourceAnimation.OnGetImage = (_, type) => { animationCalls.Add(type); return images; };
sourceAnimation.ImageType = ImageType.UiWil;
animationCalls.Clear();
targetAnimation.Assign(sourceAnimation);
Check(animationCalls.SequenceEqual(new[] { ImageType.PrguseWil, ImageType.UiWil }) && ReferenceEquals(targetAnimation.Image, images),
    "TMainBottonAnimation.Assign keeps Delphi resolver setter ordering");

var otherForm = new MainBottom.DxMainBottomForm(new FakeCanvas());
var sourceStretch = form.CenterSetting.StretchImage;
var targetStretch = otherForm.CenterSetting.StretchImage;
var stretchCalls = new List<ImageType>();
sourceStretch.OnGetImage = (_, type) => { stretchCalls.Add(type); return images; };
sourceStretch.ImageType = ImageType.UiWil;
stretchCalls.Clear();
targetStretch.Assign(sourceStretch);
Check(stretchCalls.SequenceEqual(new[] { ImageType.PrguseWil, ImageType.UiWil }) && ReferenceEquals(targetStretch.Image, images),
    "TDxMainBottomStretchImage.Assign keeps Delphi resolver setter ordering");

Console.WriteLine("MainBottom Assign resolver checks passed.");

sealed class FakeImages(params IGameTexture?[] textures) : IGameImages
{ public IGameTexture? this[int index] => (uint)index < (uint)textures.Length ? textures[index] : null; }
sealed class FakeCanvas : IGameCanvas
{
    public int BlendDefault => 0; public int BlendSrcAlphaColor => 1;
    public void Draw(int x,int y,Rectangle s,IGameTexture t,int b){} public void Draw(int x,int y,IGameTexture t,int b){}
    public void StretchDraw(Rectangle d,Rectangle s,IGameTexture t,int b){} public void FillRectAlpha(Rectangle r,int c,byte a){}
    public void FrameRect(Rectangle r,int c){} public void Draw(int x,int y,IGameTexture t,ImageBlendMode b){}
    public void Draw(int x,int y,Rectangle s,IGameTexture t,ImageBlendMode b){}
    public void FillRectAlpha(Rectangle r,Color c,byte a){} public void FrameRect(Rectangle d,Rectangle v,Rectangle z,Color c){}
}
