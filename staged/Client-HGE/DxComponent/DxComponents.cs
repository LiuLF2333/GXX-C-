using System.Drawing;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>
/// Shared declarations from DxComponents.pas. This unit is primarily the public contract
/// used by the custom VCL/HGE controls; the rendering, focus, text-input and control lifetime
/// implementations live in the individual controls and the original client runtime.
/// GUI enums which are serialized are kept byte-sized and in Delphi declaration order.
/// </summary>
public enum GuiClientVersion : byte
{
    Cv176 = 0, Cv185 = 1, CvHero = 2, CvSerial = 3, CvMirSequel = 4, CvMirNewUi205 = 5
}

public enum GuiControlRecordType : byte
{
    None = 0, Form = 1, Button = 2, Edit = 3, Label = 4, Grid = 5,
    ScrollBox = 6, ChatMemo = 7, PopupMenu = 8, ComboBox = 9,
    PageControl = 10, TabSheet = 11, TreeView = 12, ListView = 13,
    Line = 14, FormShape = 15, ImageEdit = 16, TrackBar = 17,
    MainBottomForm = 18, MagicBall = 19, SexPanel = 20,
    GroupAttackProgress = 21, ImageProgress = 22, SwitchButton = 23
}

public enum ReferenceX : byte { Left, Center, Right }
public enum GuiButtonAnimationShowType : byte
{
    AlwaysShow, NormalShow, HotShow, DownShow, CheckShow, EnableShow, DisableShow
}
public enum MagicBallType : byte { HpMp, Hp, Mp }
public enum MagicBallValueAlignment : byte { Left, Right, Top, Bottom }
public enum ProgressValueType : byte { None, ValueAndMax, Value, Percentage }
public enum DrawAlignment : byte { Fill, Bottom }
public enum GuiLineStyle : byte { None, Horizontal, Vertical, Circle, Triangle }
public enum InputValueType : byte { Integer, String }
public enum GuiButtonStyle : byte { Button, Radio, CheckBox }
public enum ClickSound : byte { None, Stone, Glass, Normal }

/// <summary>One Delphi TMouseButton ordinal used by mouse event callbacks.</summary>
public enum GuiMouseButton : uint { Left = 0, Right = 1, Middle = 2, Extra1 = 3, Extra2 = 4 }

/// <summary>Delphi set-of-TMouseButton represented as its 32-bit serialized mask.</summary>
[Flags]
public enum GuiMouseButtons : uint { None = 0, Left = 1, Right = 2, Middle = 4, Extra1 = 8, Extra2 = 16 }

/// <summary>Delphi set-of-TShiftState represented as a 32-bit mask.</summary>
[Flags]
public enum GuiShiftState : uint
{
    None = 0, Shift = 1, Alt = 2, Ctrl = 4, LeftMouse = 8, RightMouse = 16,
    MiddleMouse = 32, Double = 64, Touch = 128, Pen = 256
}

/// <summary>Colors are Delphi TColor values, kept as the original signed 32-bit word.</summary>
public readonly record struct SaveUiColor(int Up, int Hot, int Down, int Disabled);
public readonly record struct TextSelection(int StartPos, int EndPos);

public delegate void GuiNotifyEvent(object sender);
public delegate void GuiMouseEvent(object sender, GuiMouseButton button, GuiShiftState shift, int x, int y);
public delegate void GuiMouseMoveEvent(object sender, GuiShiftState shift, int x, int y);
public delegate void GuiKeyEvent(object sender, ref ushort key, GuiShiftState shift);
public delegate void GuiKeyPressEvent(object sender, ref char key);
public delegate void GuiChangeQueryEvent(object sender, ref bool canClose);
public delegate void GetHumanAbilityEvent(object sender, ref byte job, ref uint level,
    ref uint hp, ref uint maxHp, ref uint mp, ref uint maxMp);
public delegate void AfterDrawMagicBallAreaEvent(object sender, bool isHp, Rectangle area);
public delegate void GetGroupAttackProgressEvent(object sender, ref bool showGroupAttack,
    ref bool showContinueAttack, ref int progress, ref bool continueFlash);
public delegate void AnimationFrameChangedEvent(object sender, int animationIndex, int playCount, int frame);
public delegate void ItemClickEvent(object sender, string itemName, int makeIndex, Rectangle bounds);
public delegate void ClickSoundEvent(object sender, ClickSound sound);
public delegate void ClickAtEvent(object sender, int x, int y);
public delegate void HitTestEvent(object sender, int x, int y, ref bool isRealArea);
public delegate void GetGuiImageEvent(object sender, ImageType imageType, ref object? image);
public delegate void GridMoveEvent(object sender, int column, int row, GuiShiftState shift);
public delegate void GridSelectEvent(object sender, int column, int row, GuiMouseButton button, GuiShiftState shift);
public delegate void GridPaintEvent(object sender, int column, int row, Rectangle bounds, int drawState);
public delegate void ViewItemPaintEvent(object sender, int column, int row, Rectangle bounds,
    nint viewItem, ref bool paintOverride);
public delegate void ListItemEvent(object sender, int row, int column, object? listItem, nint viewItem);
public delegate void ListItemMouseDownEvent(object sender, GuiMouseButton button, GuiShiftState shift,
    int x, int y, int row, int column, object? listItem, nint viewItem, bool selected);
public delegate void ListItemMouseMoveEvent(object sender, GuiShiftState shift, int x, int y,
    int row, int column, object? listItem, nint viewItem, bool selected);
public delegate void TreeNodeEvent(object sender, object? node);

/// <summary>
/// Exact 56-byte GUI file prefix verified by the Delphi reader. Do not marshal this record
/// with default alignment; the on-disk header explicitly stores a 36-byte reserve and a
/// one-byte enum/reserve before the little-endian group count.
/// </summary>
[StructLayout(LayoutKind.Explicit, Pack = 1, Size = 56)]
public struct GuiFileHeaderLayout
{
    [FieldOffset(36)] public byte ClientVersion;
    [FieldOffset(37)] public byte Reserve;
    [FieldOffset(38)] public ushort GroupCount;
    [FieldOffset(40)] public int GuiVersion;
    [FieldOffset(44)] public int ControlCount;
    [FieldOffset(48)] public long CreateDateBits;
}

/// <summary>Exact 40-byte common control record header in the .GUI stream.</summary>
[StructLayout(LayoutKind.Explicit, Pack = 1, Size = 40)]
public struct GuiControlHeaderLayout
{
    [FieldOffset(0)] public byte ControlType;
    // TGuiHeader is a default-aligned Delphi record: the byte enum is padded
    // to offset 4 before the integer geometry fields.
    [FieldOffset(4)] public int Left;
    [FieldOffset(8)] public int Top;
    [FieldOffset(12)] public int Width;
    [FieldOffset(16)] public int Height;
    [FieldOffset(20)] public byte Enabled;
    [FieldOffset(21)] public byte Visible;
    [FieldOffset(22)] public byte Transparent;
    [FieldOffset(23)] public byte EnableFocus;
    [FieldOffset(24)] public byte Floating;
    [FieldOffset(25)] public byte OwnerMove;
    // Real Delphi .GUI records store this set in the two bytes at 26..27
    // (e.g. 07 00 for the default left/right/middle set).
    [FieldOffset(26)] public ushort MouseEvents;
    [FieldOffset(28)] public int NameLength;
    [FieldOffset(32)] public int Background;
    [FieldOffset(36)] public int ChildCount;
}

/// <summary>
/// The project has multiple GUI record versions and compiler alignment settings. Payloads
/// must be encoded with explicit readers/writers (as Main.cs does), not Marshal.SizeOf on
/// these convenience projections. Keeping the raw bytes allows unknown control versions to
/// round-trip until their concrete Delphi records are migrated.
/// </summary>
public sealed record GuiControlPayload(GuiControlRecordType Type, ReadOnlyMemory<byte> Bytes);

public interface IGuiComponentFactory
{
    GuiControlRecordType ControlType { get; }
    object Create(object? owner);
    GuiControlPayload ReadPayload(ReadOnlyMemory<byte> data, int version, out int bytesConsumed);
}

/// <summary>Version-aware factory table replacing VCL streaming class registration.</summary>
public sealed class GuiComponentRegistry
{
    private readonly Dictionary<GuiControlRecordType, IGuiComponentFactory> _factories = new();

    public IReadOnlyCollection<GuiControlRecordType> RegisteredTypes => _factories.Keys;

    public void Register(IGuiComponentFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        if (!_factories.TryAdd(factory.ControlType, factory))
            throw new InvalidOperationException($"GUI control type {factory.ControlType} is already registered.");
    }

    public bool TryGet(GuiControlRecordType type, out IGuiComponentFactory factory) =>
        _factories.TryGetValue(type, out factory!);

    public object Create(GuiControlRecordType type, object? owner = null) =>
        _factories.TryGetValue(type, out IGuiComponentFactory? factory)
            ? factory.Create(owner)
            : throw new NotSupportedException($"No GUI component factory is registered for {type}.");
}

/// <summary>Rectangle helpers mirroring the inclusive Delphi hit-test and clipping routines.</summary>
public static class GuiRectangleOperations
{
    public static Rectangle ShortRect(Rectangle first, Rectangle second) => Rectangle.FromLTRB(
        Math.Max(first.Left, second.Left), Math.Max(first.Top, second.Top),
        Math.Min(first.Right, second.Right), Math.Min(first.Bottom, second.Bottom));

    public static Rectangle LongRect(Rectangle first, Rectangle second) => Rectangle.FromLTRB(
        Math.Min(first.Left, second.Left), Math.Min(first.Top, second.Top),
        Math.Max(first.Right, second.Right), Math.Max(first.Bottom, second.Bottom));

    public static Rectangle MoveRect(Rectangle rectangle, Point offset) =>
        Rectangle.FromLTRB(rectangle.Left + offset.X, rectangle.Top + offset.Y,
            rectangle.Right + offset.X, rectangle.Bottom + offset.Y);

    // Delphi's implementation treats Right and Bottom as inclusive here.
    public static bool PointInRect(Point point, Rectangle rectangle) =>
        point.X >= rectangle.Left && point.X <= rectangle.Right &&
        point.Y >= rectangle.Top && point.Y <= rectangle.Bottom;

    public static Rectangle ShrinkRect(Rectangle rectangle, int horizontal, int vertical) =>
        Rectangle.FromLTRB(rectangle.Left + horizontal, rectangle.Top + vertical,
            rectangle.Right - horizontal, rectangle.Bottom - vertical);

    public static bool RectInRect(Rectangle inner, Rectangle outer) =>
        inner.Left >= outer.Left && inner.Right <= outer.Right &&
        inner.Top >= outer.Top && inner.Bottom <= outer.Bottom;

    // Touching edges are not overlap in the source implementation.
    public static bool OverlapRect(Rectangle first, Rectangle second) =>
        first.Left < second.Right && first.Right > second.Left &&
        first.Top < second.Bottom && first.Bottom > second.Top;
}

/// <summary>IME platform boundary; Windows IMM32/MSCTF is implemented by the UI host.</summary>
public enum ImeInputMode : byte
{
    DontCare, Disable, Open, Close, SingleAlpha, Alpha, Hiragana,
    SingleKatakana, Katakana, Chinese, SingleHanguel, Hanguel
}

public interface IImeController
{
    bool IsOpen(nint windowHandle);
    void SetMode(nint windowHandle, ImeInputMode mode);
}

public static class GuiInputMethod
{
    public static int CustomCursorIndex { get; set; } = -1;
    public static Action<string>? DebugOutput { get; set; }
    public static int DefaultCursor(int systemDefaultCursor) =>
        CustomCursorIndex != -1 ? CustomCursorIndex : systemDefaultCursor;
    public static void DebugOut(string message) => DebugOutput?.Invoke(message);

    public static void OpenIme(IImeController ime, nint mainWindow)
    {
        ArgumentNullException.ThrowIfNull(ime);
        if (!ime.IsOpen(mainWindow)) ime.SetMode(mainWindow, ImeInputMode.Open);
    }

    public static void CloseIme(IImeController ime, nint mainWindow)
    {
        ArgumentNullException.ThrowIfNull(ime);
        if (ime.IsOpen(mainWindow)) ime.SetMode(mainWindow, ImeInputMode.Disable);
    }
}
