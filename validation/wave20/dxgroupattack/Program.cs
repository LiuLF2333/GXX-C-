using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var source = new DxGroupAttackProgress
{
    Designing = true,
    Visible = false,
    Width = 120,
    GroupAttackProgress = 25
};
var destination = new DxGroupAttackProgress
{
    Designing = false,
    Visible = true,
    Width = 40,
    GroupAttackProgress = 100
};
destination.Assign(source);

Check(!destination.Designing,
    "Assign preserves the target Designing state; Delphi's Designing := Source.Designing line is commented out");
Check(!destination.Visible && destination.Width == 120,
    "Assign still copies source base-control state that Delphi explicitly assigns");
Check(destination.GroupAttackProgress == 100,
    "Assign does not copy event-driven group progress, matching Delphi's explicit field list");

string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DxGroupAttackProgress.pas"));
int assignStart = pascal.IndexOf("procedure TDxGroupAttackProgress.Assign", StringComparison.Ordinal);
int paintStart = pascal.IndexOf("procedure TDxGroupAttackProgress.Paint", assignStart, StringComparison.Ordinal);
Check(assignStart >= 0 && paintStart > assignStart, "Delphi Assign procedure is present");
string assignBody = pascal[assignStart..paintStart];
Check(assignBody.Contains("//Designing := Source.Designing", StringComparison.Ordinal),
    "Delphi source keeps Designing assignment commented out");
Check(assignBody.Contains("Visible := Source.Visible", StringComparison.Ordinal) &&
      assignBody.Contains("Width := Source.Width", StringComparison.Ordinal) &&
      !assignBody.Contains("FGroupAttackProgress :=", StringComparison.Ordinal),
    "source anchors preserve copied base fields and exclude callback-owned progress state");

int tickReads = 0;
uint[] ticks = [100, 101, 300, 301];
var timerControl = new DxGroupAttackProgress(() => ticks[Math.Min(tickReads++, ticks.Length - 1)])
{
    ShowGroupAttack = false,
    ShowContinueAttack = true
};
var continueImages = new StubImages(32);
timerControl.ContinueSetting.Image = continueImages;
timerControl.ContinueSetting.Background = -1;
timerControl.ContinueSetting.FlashStart = 3;
timerControl.ContinueSetting.FlashEnd = 4;
timerControl.ContinueSetting.FlashInterval = 200;
timerControl.GroupSetting.FlashStart = 3;
var canvas = new StubCanvas();
timerControl.Canvas = canvas;
timerControl.Paint();
Check(tickReads == 4,
    "constructor and flash advance each perform the two separate Delphi GetTickCount samples");
Check(canvas.DrawnIndices.SequenceEqual([4]),
    "flash advances once at the elapsed threshold after correcting its frame into the configured range");

// Delphi compares the unsigned tick delta directly with the signed interval;
// a negative interval is converted to DWORD and therefore does not advance
// immediately.  This guards against a C# Math.Max(…, 0) shortcut.
var negativeIntervalTicks = new Queue<uint>([0, 0, 1_000]);
var negativeIntervalControl = new DxGroupAttackProgress(() => negativeIntervalTicks.Dequeue())
{
    ShowGroupAttack = false,
    ShowContinueAttack = true,
    Canvas = new StubCanvas()
};
negativeIntervalControl.ContinueSetting.Image = new StubImages(8);
negativeIntervalControl.ContinueSetting.FlashStart = 0;
negativeIntervalControl.ContinueSetting.FlashEnd = 1;
negativeIntervalControl.ContinueSetting.FlashInterval = -1;
negativeIntervalControl.GroupSetting.FlashStart = 0;
negativeIntervalControl.Paint();
Check(((StubCanvas)negativeIntervalControl.Canvas!).DrawnIndices.SequenceEqual([0]),
    "negative flash intervals preserve Delphi unsigned comparison semantics");

Console.WriteLine("DxGroupAttackProgress Assign compatibility checks passed.");

sealed class StubImages(int count) : IGameImages
{
    private readonly IGameTexture?[] _textures = Enumerable.Range(0, count)
        .Select(i => (IGameTexture?)new GameTexture(8, 8, nativeHandle: i)).ToArray();

    public IGameTexture? this[int index] => index >= 0 && index < _textures.Length ? _textures[index] : null;
}

sealed class StubCanvas : IGameCanvas
{
    public int BlendDefault => 0;
    public int BlendSrcAlphaColor => 1;
    public List<int> DrawnIndices { get; } = [];
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, int blendMode) => DrawnIndices.Add((int)texture.NativeHandle!);
    public void Draw(int x, int y, IGameTexture texture, int blendMode) => DrawnIndices.Add((int)texture.NativeHandle!);
    public void StretchDraw(Rectangle destination, Rectangle source, IGameTexture texture, int blendMode) { }
    public void FillRectAlpha(Rectangle rectangle, int color, byte alpha) { }
    public void FrameRect(Rectangle rectangle, int color) { }
    public void Draw(int x, int y, IGameTexture texture, ImageBlendMode blend) => Draw(x, y, texture, (int)blend);
    public void Draw(int x, int y, Rectangle source, IGameTexture texture, ImageBlendMode blend) => Draw(x, y, source, texture, (int)blend);
    public void FillRectAlpha(Rectangle rectangle, Color color, byte alpha) { }
    public void FrameRect(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, Color color) { }
}
