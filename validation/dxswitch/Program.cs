using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent.SwitchButton;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

var paintHost = new TestHost { Designing = true };
var paintButton = new TDxSwitchButton(paintHost);
CheckSwitchFont(paintButton.CloseSetting.CaptionColor.Up, 0x00FFFFFF, "Close Up");
CheckSwitchFont(paintButton.CloseSetting.CaptionColor.Hot, 0x00FFFFFF, "Close Hot");
CheckSwitchFont(paintButton.CloseSetting.CaptionColor.Down, 0x00FFFFFF, "Close Down");
CheckSwitchFont(paintButton.CloseSetting.CaptionColor.Disabled, unchecked((int)0x8000000F), "Close Disabled");
CheckSwitchFont(paintButton.OpenSetting.CaptionColor.Up, 0x00FFFFFF, "Open Up");
CheckSwitchFont(paintButton.OpenSetting.CaptionColor.Hot, 0x00FFFFFF, "Open Hot");
CheckSwitchFont(paintButton.OpenSetting.CaptionColor.Down, 0x00FFFFFF, "Open Down");
CheckSwitchFont(paintButton.OpenSetting.CaptionColor.Disabled, unchecked((int)0x8000000F), "Open Disabled");
paintHost.OnStartPaint = _ => paintHost.Calls.Add("start");
paintHost.OnStopPaint = _ => paintHost.Calls.Add("stop");
paintButton.Paint();
Check(paintHost.Calls.SequenceEqual(["base-paint", "design-frame", "start", "stop"]),
    "design frame is drawn between base paint and OnStartPaint");

var clickHost = new TestHost
{
    AutoSize = true,
    Width = 100,
    Height = 30
};
var clickButton = new TDxSwitchButton(clickHost);
clickButton.CloseSetting.ImageIndex.Image = new TestImages(new GameTexture(20, 12));
clickButton.CloseSetting.ImageIndex.Up = 0;
clickButton.OpenSetting.ImageIndex.Image = new TestImages(new GameTexture(45, 27));
clickButton.OpenSetting.ImageIndex.Up = 0;
clickHost.Width = 37;
clickHost.Height = 19;
int widthBeforeClick = clickHost.Width;
int heightBeforeClick = clickHost.Height;

clickButton.Click(3, 4);
Check(clickButton.IsOpen, "runtime click toggles the switch open");
Check(clickHost.Width == widthBeforeClick && clickHost.Height == heightBeforeClick,
    "runtime click toggles the backing state without invoking autosize");
Check(clickHost.BaseClickCount == 1, "runtime click invokes inherited click behavior once");

clickHost.Width = 71;
clickHost.Height = 39;
clickButton.IsOpen = false;
Check(clickHost.Width == 20 && clickHost.Height == 12,
    "assigning IsOpen through its public setter still recalls autosize");

clickHost.Designing = true;
clickButton.Click(5, 6);
Check(!clickButton.IsOpen, "design-time click does not toggle the switch");
Check(clickHost.BaseClickCount == 2, "design-time click still invokes inherited click behavior");

clickHost.CanMouse = false;
clickButton.Click(7, 8);
Check(clickHost.BaseClickCount == 2, "click outside the mouse-enabled path skips inherited behavior");

Console.WriteLine("DxSwitchButton source-order and click behavior checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void CheckSwitchFont(SwitchCaptionFont font, int expectedColor, string state)
{
    Check(font.Name == string.Empty && font.Size == 9 && font.Style == 0 && font.Bold &&
        font.Color == expectedColor, $"TDxCaptionColor Delphi defaults should match for {state}");
}

sealed class TestHost : IDxSwitchButtonHost
{
    public Rectangle VirtualRect { get; } = new(0, 0, 100, 30);
    public Rectangle VisibleRect { get; } = new(0, 0, 100, 30);
    public int Width { get; set; } = 100;
    public int Height { get; set; } = 30;
    public bool AutoSize { get; set; }
    public bool Enabled { get; set; } = true;
    public bool Designing { get; set; }
    public bool MouseDowned { get; set; }
    public bool MouseMoveed { get; set; }
    public bool CanMouse { get; set; } = true;
    public SwitchTextAlignment ImageAlignment { get; set; }
    public int BorderColorUp => 0;
    public int BlendMode => 0;
    public Action<TDxSwitchButton>? OnStartPaint { get; set; }
    public Action<TDxSwitchButton>? OnPaint { get; set; }
    public Action<TDxSwitchButton>? OnStopPaint { get; set; }
    public Action<TDxSwitchButton, int, int>? OnClick { get; set; }
    public List<string> Calls { get; } = [];
    public int BaseClickCount { get; private set; }

    public bool IsRealArea(int x, int y) => true;
    public void InvalidateAutoSize() { }
    public void BasePaint() => Calls.Add("base-paint");
    public void DrawDesignFrame(Rectangle virtualRect, Rectangle visibleRect, int color) => Calls.Add("design-frame");
    public void DrawImage(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect,
        IGameTexture texture, int blendMode) { }
    public SwitchCaptionFont? FindCaptionFont(SwitchCaptionFont font) => null;
    public IReadOnlyList<Size> GetCaptionImageMetrics(SwitchCaptionFont font, string caption) => [];
    public int TextHeight(SwitchCaptionFont font, string sample) => 0;
    public void DrawCaption(SwitchCaptionFont font, string caption, SwitchTextAlignment alignment,
        Rectangle textBounds, Rectangle visibleRect, Rectangle virtualRect, int offsetX, int offsetY) { }
    public void BaseClick(int x, int y) => BaseClickCount++;
    public void CopyBasePropertiesFrom(IDxSwitchButtonHost source) { }
}

sealed class TestImages(IGameTexture texture) : ISwitchButtonImages
{
    public IGameTexture? GetImage(int index, bool grayscale) => index == 0 ? texture : null;
}
