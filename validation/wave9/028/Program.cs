using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;
using GameOfGeeM2.CSharp.ClientHge.DxComponent.Label;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var events = new List<string>();
var destinationHost = new FakeLabelHost(events);
var sourceHost = new FakeLabelHost(new List<string>());
var destination = new TDxLabel(destinationHost);
var source = new TDxLabel(sourceHost);

destination.ImageIndex.ImageType = 4;
destination.ImageIndex.Image = "old-image";
destination.ImageIndex.Up = 90;
destination.ImageIndex.Down = 91;
destination.ImageIndex.Hot = 92;
destination.ImageIndex.Checked = 93;
destination.ImageIndex.Disabled = 94;
destination.ImageIndex.OffsetX = 95;
destination.ImageIndex.OffsetY = 96;

source.ImageIndex.Image = "source-image";
source.ImageIndex.ImageType = 7;
source.ImageIndex.Up = 1;
source.ImageIndex.Down = 2;
source.ImageIndex.Hot = 3;
source.ImageIndex.Checked = 4;
source.ImageIndex.Disabled = 5;
source.ImageIndex.OffsetX = 6;
source.ImageIndex.OffsetY = 8;
source.ImageIndex.OnGetImage = (sender, type, current) =>
{
    events.Add($"resolve:{(int)type}:{current}");
    return $"resolved-{(int)type}";
};
events.Clear(); // Ignore setup notifications and the source object's initial resolver call.

destination.Assign(source);
Check(destination.ImageIndex.ImageType == 7 &&
      destination.ImageIndex.Image?.ToString() == "resolved-7",
    "TDxLabel.Assign copies ImageIndex and resolves using the copied image type");
Check(destination.ImageIndex.Up == 1 && destination.ImageIndex.Down == 2 &&
      destination.ImageIndex.Hot == 3 && destination.ImageIndex.Checked == 4 &&
      destination.ImageIndex.Disabled == 5 && destination.ImageIndex.OffsetX == 6 &&
      destination.ImageIndex.OffsetY == 8,
    "TDxLabel.Assign copies every image-index field");
Check(events.Count == 15 && events.Take(5).SequenceEqual(new[]
{
    "changed", "resolve:4:resolved-7", "changed", "changed", "resolve:7:resolved-4"
}) && events.Skip(5).All(item => item == "changed"),
    $"production Assign preserves image/resolver/type/field/final notification order: {string.Join("|", events)}");

string delphiLabel = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DxLabel.pas"));
string delphiImageIndex = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DxControls.pas"));
Check(delphiLabel.Contains("ImageIndex.Assign(Source.ImageIndex)", StringComparison.Ordinal),
    "Delphi TDxLabel.Assign delegates the inherited image-index assignment");
Check(delphiImageIndex.Contains("Image := TDxImageIndex(Source).Image", StringComparison.Ordinal) &&
      delphiImageIndex.Contains("OnGetImage := TDxImageIndex(Source).OnGetImage", StringComparison.Ordinal) &&
      delphiImageIndex.Contains("ImageType := TDxImageIndex(Source).ImageType", StringComparison.Ordinal),
    "Delphi TDxImageIndex.Assign uses the recovered assignment order");

Console.WriteLine("Wave9/028 production DxLabel ImageIndex checks passed.");

sealed class FakeLabelHost(List<string> events) : IDxLabelHost
{
    public DxLabelControlState State { get; } = new();
    public IGameCanvas Canvas => null!;
    public IDxLabelFontRenderer Fonts => null!;
    public bool MouseDowned => false;
    public bool MouseMoveed => false;
    public bool HasRealAreaHandler => false;
    public bool TestRealArea(int localX, int localY) => true;
    public void ImageIndexChanged() => events.Add("changed");
    public void DoPaint() { }
    public void RaisePaint() { }
    public void Invalidate() { }
    public void FillBackground(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, int color) { }
    public void FrameBorder(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, int color) { }
}
