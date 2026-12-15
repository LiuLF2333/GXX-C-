using System.Drawing;
using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;
using MainBottom = GameOfGeeM2.CSharp.ClientHge.DxComponent.MainBottomForm;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var form = new MainBottom.DxMainBottomForm(new FakeCanvas());
Check(!form.AutoSize && form.Width == 800 && form.Height == 260, "TDxMainBottomForm constructor defaults");
Check(form.SavedCenterHeight == 0, "saved center height default");
Check(form.CenterSetting.AutoStretchSize && form.CenterSetting.OffsetLeft == 0 && form.CenterSetting.OffsetRight == 0,
    "center defaults");

foreach (var image in new[] { form.LeftImage, form.CenterSetting.FillImage, form.RightImage, form.BottomImage })
{
    Check(image.ImageType == ImageType.PrguseWil && image.Index == -1 && image.Image is null,
        "main-bottom image defaults");
}

var stretch = form.CenterSetting.StretchImage;
Check(stretch.ImageType == ImageType.PrguseWil && stretch.UpLeft == -1 && stretch.Up == -1 && stretch.UpRight == -1 &&
      stretch.Left == -1 && stretch.Right == -1 && stretch.DownLeft == -1 && stretch.Down == -1 && stretch.DownRight == -1,
    "stretch frame defaults");
Check(stretch.FillCenterColor == Color.White && stretch.FillCenterAlpha == 0 && stretch.FillCenterExpandHorz == 0 &&
      stretch.FillCenterExpandVert == 0 && stretch.Height == 160 && stretch.MaxHeight == 180 && stretch.MinHeight == 0 &&
      stretch.DragHeightOffsetY == 0 && stretch.DragHeightSize == 0,
    "stretch sizing and fill defaults");

Check(form.Animations.Count == 4, "animation count");
foreach (var animation in form.Animations)
{
    Check(animation.ImageType == ImageType.PrguseWil && animation.StartIndex == -1 && animation.EndIndex == -1 &&
          animation.FrameTime == 200 && animation.PlayCount == 0 && animation.UseImageOffset && animation.OffsetX == 0 &&
          animation.OffsetY == 0 && !animation.OutsideAreaDraw && !animation.Draw && !animation.BlendDraw &&
          !animation.DrawBeforeDef && !animation.AdjustYByHeight,
        "animation constructor defaults");
}

var oldImage = new FakeImages();

// The Delphi StretchImage.Assign implementation intentionally does not copy FImage.
// A target image that was assigned by a host remains intact when the source has no resolver.
var targetStretch = new MainBottom.DxMainBottomForm(new FakeCanvas()).CenterSetting.StretchImage;
targetStretch.OnGetImage = (_, _) => oldImage;
Check(ReferenceEquals(targetStretch.Image, oldImage), "resolver establishes target stretch image");
var sourceStretch = form.CenterSetting.StretchImage;
sourceStretch.OnGetImage = null;
sourceStretch.ImageType = ImageType.UiWil;
targetStretch.Assign(sourceStretch);
Check(ReferenceEquals(targetStretch.Image, oldImage), "stretch Assign preserves target FImage without resolver");

DirectoryInfo? root = new DirectoryInfo(Environment.CurrentDirectory);
while (root is not null && !File.Exists(Path.Combine(root.FullName, "GameOfGeeM2", "Client-HGE", "DxComponent", "DxMainBottomForm.pas")))
    root = root.Parent;
Check(root is not null, "repository root with Delphi source is available to the source-anchored validator");
string delphi = File.ReadAllText(Path.Combine(root!.FullName, "GameOfGeeM2", "Client-HGE", "DxComponent", "DxMainBottomForm.pas"));
string staged = File.ReadAllText(Path.Combine(root.FullName, "GameOfGeeM2", "CSharpPort", "staged", "Client-HGE", "DxComponent", "DxMainBottomForm.cs"));
string normalizedPascal = Regex.Replace(delphi, @"\s+", " ");
Check(normalizedPascal.Contains("Width := 800; Height := 260;", StringComparison.Ordinal) &&
      normalizedPascal.Contains("FSaveCenterHeight := 0;", StringComparison.Ordinal), "Delphi form constructor anchors");
Check(normalizedPascal.Contains("FHeight := 160; FMaxHeight := 180;", StringComparison.Ordinal) &&
      normalizedPascal.Contains("FDragHeightOffsetY := 0; FDragHeightSize := 0;", StringComparison.Ordinal),
    "Delphi stretch-image default anchors");
int assignStart = normalizedPascal.IndexOf("procedure TDxMainBottomStretchImage.Assign", StringComparison.Ordinal);
int assignEnd = normalizedPascal.IndexOf("procedure TDxMainBottomStretchImage.SetImageType", assignStart, StringComparison.Ordinal);
Check(assignStart >= 0 && assignEnd > assignStart && !normalizedPascal[assignStart..assignEnd].Contains("FImage :=", StringComparison.Ordinal),
    "Delphi stretch Assign intentionally does not copy FImage");
Check(staged.Contains("if (_onGetImage is not null)\n            Image = _onGetImage(this, _imageType);", StringComparison.Ordinal),
    "C# resolver preserves existing image when no callback is installed");

Console.WriteLine("DxMainBottom constructor and Assign defaults passed.");

sealed class FakeImages : IGameImages
{
    public IGameTexture? this[int index] => null;
}

sealed class FakeCanvas : IGameCanvas
{
    public int BlendDefault => 0;
    public int BlendSrcAlphaColor => 1;
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, int blendMode) { }
    public void Draw(int x, int y, IGameTexture texture, int blendMode) { }
    public void StretchDraw(Rectangle destination, Rectangle source, IGameTexture texture, int blendMode) { }
    public void FillRectAlpha(Rectangle rectangle, int color, byte alpha) { }
    public void FrameRect(Rectangle rectangle, int color) { }
    public void Draw(int x, int y, IGameTexture texture, ImageBlendMode blendMode) { }
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, ImageBlendMode blendMode) { }
    public void FillRectAlpha(Rectangle rectangle, Color color, byte alpha) { }
    public void FrameRect(Rectangle destination, Rectangle visible, Rectangle clip, Color color) { }
}
