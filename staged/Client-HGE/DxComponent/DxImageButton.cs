using System;
using System.Collections.Generic;
using System.Drawing;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>Portable C# port of DxImageButton.pas. HGE, image-cache, font and base-control
/// behavior enter through the contracts below, keeping the Delphi draw/input decisions intact.</summary>
public enum ButtonImageType
{
    PrguseWil, Prguse2Wil, Prguse3Wil, ChrSelWil, Prguse16Wil, Prguse2_16Wil,
    Prguse3_16Wil, ChrSel16Wil, UiWil, Ui1Wil, Ui2Wil, PrguseWis, Prguse2Wis,
    Prguse3Wis, NewopUiPak, Ui3Wil, UinWil, NSelectWil, UiCommonWil,
    NewUi1Pak, NewUi2Pak, NewUi3Pak, NewUi4Pak, NewUi5Pak, MobilePak
}

public enum ButtonStyle { Button, Radio, CheckBox }
public enum ButtonAnimationShowType { AlwaysShow, NormalShow, HotShow, DownShow, CheckShow, EnableShow, DisableShow }
public enum ButtonDrawAlignment { Fill, Bottom }
public enum ButtonCaptionAlignment { Left, Center, Right }
[Flags]
public enum ButtonMouseEvents { None = 0, Left = 1, Right = 2, Middle = 4 }
public enum ButtonMouseButton { Left, Right, Middle, Other }
public enum ButtonClickSound { None, Stone, Glass, Normal }
public enum ButtonFontState { Up, Hot, Down, Checked, Disabled }

public sealed record ButtonFont(string Name, int Size, int Style, bool Bold = false, int Color = 0);

public sealed class ButtonFontSet
{
    // TDxFont.Create uses an empty (system) name and 9pt size; TDxCaptionColor
    // then enables bold on every state and changes only the disabled color to
    // Delphi's clBtnFace marker.
    public ButtonFont Up { get; set; } = new(string.Empty, 9, 0, true, 0x00FFFFFF);
    public ButtonFont Hot { get; set; } = new(string.Empty, 9, 0, true, 0x00FFFFFF);
    public ButtonFont Down { get; set; } = new(string.Empty, 9, 0, true, 0x00FFFFFF);
    public ButtonFont Checked { get; set; } = new(string.Empty, 9, 0, true, 0x00FFFFFF);
    public ButtonFont Disabled { get; set; } = new(string.Empty, 9, 0, true, unchecked((int)0x8000000F));

    public ButtonFont For(ButtonFontState state) => state switch
    {
        ButtonFontState.Hot => Hot,
        ButtonFontState.Down => Down,
        ButtonFontState.Checked => Checked,
        ButtonFontState.Disabled => Disabled,
        _ => Up
    };
}

public sealed record ButtonTexture(int Width, int Height, Rectangle ClientRect, object? NativeHandle = null);

public interface IButtonImageCollection
{
    ButtonTexture? GetImage(int index, bool grayscale = false);
    ButtonTexture? GetCachedImage(int index, out int offsetX, out int offsetY);
}

/// <summary>Adapter around the original GameCanvas texture draw calls.</summary>
public interface IButtonCanvas
{
    int BlendSourceAlphaColor { get; }
    void Draw(int x, int y, Rectangle source, ButtonTexture texture, int blendMode);
    void Draw(int x, int y, ButtonTexture texture, int blendMode);
    void FrameRect(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, int color);
}

/// <summary>Adapter for HGEFontEx font lookup, glyph sizing and DxControl.DrawCaption.</summary>
public interface IButtonCaptionRenderer
{
    Size Measure(string caption, ButtonFont font);
    void Draw(string caption, ButtonFont font, Rectangle destination, Rectangle visible,
        Rectangle virtualRect, ButtonCaptionAlignment alignment, int offsetX, int offsetY, int expandLineHeight);
}

public interface IButtonPopupMenu
{
    int Height { get; }
    int Width { get; set; }
    int Left { get; set; }
    int Top { get; set; }
    int RootHeight { get; }
    bool Visible { get; set; }
    void ResetItemIndex();
}

/// <summary>Existing TDxControl state and inherited event/render operations needed by the button.</summary>
public interface IImageButtonHost
{
    Rectangle VirtualRect { get; }
    Rectangle VisibleRect { get; }
    IButtonCanvas Canvas { get; }
    IButtonCaptionRenderer Captions { get; }
    IImageButtonHost? Owner { get; }
    IReadOnlyList<TDxImageButton> ChildImageButtons { get; }
    IButtonPopupMenu? PopupMenu { get; }
    bool Enabled { get; }
    bool MouseDowned { get; }
    bool MouseMoveed { get; }
    bool Designing { get; }
    bool CanMouse { get; }
    bool BaseInRange(int x, int y);
    bool AutoSize { get; set; }
    int Width { get; set; }
    int Height { get; set; }
    int BlendMode { get; }
    int MouseDownBlendMode { get; }
    int MouseMoveBlendMode { get; }
    void BaseMouseDown(int x, int y);
    bool BaseMouseUp(ButtonMouseButton button, int x, int y);
    void BaseClick(int x, int y);
    void BasePaint();
    void DrawButtonFace(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect,
        ButtonTexture texture, int blendMode);
    void NotifyCaptionChanged();
    void StartPaint();
    void StopPaint();
    bool TryPaintOverride();
}

public delegate IButtonImageCollection? ButtonImageResolver(object sender, ButtonImageType type);
public delegate void ButtonAnimationFrameChanged(TDxImageButton sender, int animationIndex, int playCount, int frame);
public delegate bool ButtonRealAreaTest(TDxImageButton sender, int localX, int localY);

public sealed class ButtonImageIndex
{
    private readonly Action _changed;
    private ButtonImageResolver? _onGetImage;
    private ButtonImageType _imageType = ButtonImageType.PrguseWil;
    private IButtonImageCollection? _image;
    private int _up = -1, _hot = -1, _down = -1, _checked = -1, _disabled = -1;
    private int _offsetX, _offsetY;

    internal ButtonImageIndex(Action changed) => _changed = changed;
    public ButtonImageType ImageType
    {
        get => _imageType;
        set { if (_imageType == value) return; _imageType = value; Resolve(); _changed(); }
    }
    public IButtonImageCollection? Image { get => _image; set { if (ReferenceEquals(_image, value)) return; _image = value; _changed(); } }
    public int Up { get => _up; set { if (_up == value) return; _up = value; _changed(); } }
    public int Hot { get => _hot; set { if (_hot == value) return; _hot = value; _changed(); } }
    public int Down { get => _down; set { if (_down == value) return; _down = value; _changed(); } }
    public int Checked { get => _checked; set { if (_checked == value) return; _checked = value; _changed(); } }
    public int Disabled { get => _disabled; set { if (_disabled == value) return; _disabled = value; _changed(); } }
    public int OffsetX { get => _offsetX; set { if (_offsetX == value) return; _offsetX = value; _changed(); } }
    public int OffsetY { get => _offsetY; set { if (_offsetY == value) return; _offsetY = value; _changed(); } }
    public ButtonImageResolver? OnGetImage { get => _onGetImage; set { _onGetImage = value; Resolve(); _changed(); } }
    public void Assign(ButtonImageIndex source)
    {
        // TDxImageIndex.Assign assigns Image, then OnGetImage, then ImageType,
        // before the state indices. The callback may resolve a replacement
        // image at either setter, so retain that exact order.
        Image = source.Image;
        OnGetImage = source.OnGetImage;
        ImageType = source.ImageType;
        Up = source.Up; Hot = source.Hot; Down = source.Down;
        Checked = source.Checked; Disabled = source.Disabled; OffsetX = source.OffsetX; OffsetY = source.OffsetY;
        _changed();
    }
    private void Resolve() { if (_onGetImage is not null) Image = _onGetImage(this, _imageType); }
}

/// <summary>Frame animation layered before or after the button's normal face/caption.</summary>
public sealed class TButtonAnimation
{
    private readonly TDxImageButton _owner;
    private uint _lastFrameTick;
    private int _drawStartIndex = -1, _drawEndIndex = -1, _frameTime = 200, _playCount;
    private bool _draw, _useImageOffset = true;
    private ButtonImageType _imageType = ButtonImageType.PrguseWil;
    private ButtonImageResolver? _onGetImage;
    private IButtonImageCollection? _image;
    private int _currentFrame, _currentCount;

    internal TButtonAnimation(TDxImageButton owner, uint now) { _owner = owner; _lastFrameTick = now; }
    public event Action? OnChange;
    public ButtonAnimationFrameChanged? OnAnimationFrameChanged { get; set; }
    public ButtonAnimationShowType ShowType { get; set; } = ButtonAnimationShowType.AlwaysShow;
    public int StartIndex { get => _drawStartIndex; set => _drawStartIndex = value; }
    public int EndIndex { get => _drawEndIndex; set => _drawEndIndex = value; }
    public int FrameTime { get => _frameTime; set => _frameTime = value; }
    public int PlayCount { get => _playCount; set => _playCount = value; }
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }
    public bool UseImageOffset { get => _useImageOffset; set => _useImageOffset = value; }
    public bool BlendDraw { get; set; }
    public bool Draw
    {
        get => _draw;
        set { if (_draw == value) return; _draw = value; _currentFrame = _drawStartIndex; _lastFrameTick = _owner.TickCount; _currentCount = 0; }
    }
    public bool OutsideAreaDraw { get => _outsideAreaDraw; set => _outsideAreaDraw = value; }
    public bool DrawBeforeDef { get; set; }
    public int CurrentFrame => _currentFrame;
    public int CurrentCount => _currentCount;
    public ButtonImageType ImageType
    {
        get => _imageType;
        set { if (_imageType == value) return; _imageType = value; ResolveImage(); Changed(); }
    }
    public IButtonImageCollection? Image
    {
        get => _image;
        set { if (ReferenceEquals(_image, value)) return; _image = value; Changed(); }
    }
    public ButtonImageResolver? OnGetImage
    {
        get => _onGetImage;
        set { _onGetImage = value; ResolveImage(); Changed(); }
    }

    public void Assign(TButtonAnimation source)
    {
        OnGetImage = source.OnGetImage; ImageType = source.ImageType; ShowType = source.ShowType;
        StartIndex = source.StartIndex; EndIndex = source.EndIndex; FrameTime = source.FrameTime;
        PlayCount = source.PlayCount; UseImageOffset = source.UseImageOffset; OffsetX = source.OffsetX;
        OffsetY = source.OffsetY; OutsideAreaDraw = source.OutsideAreaDraw; BlendDraw = source.BlendDraw;
        Draw = source.Draw; DrawBeforeDef = source.DrawBeforeDef; _currentFrame = source._currentFrame;
        _lastFrameTick = source._lastFrameTick; _currentCount = source._currentCount; Changed();
    }

    internal void Paint()
    {
        if (_image is null || _drawStartIndex < 0 || _drawEndIndex < 0 || _drawStartIndex > _drawEndIndex || !_draw) return;
        if (!ShouldShow() || (_playCount > 0 && _currentCount >= _playCount)) return;
        if (_currentFrame < _drawStartIndex || _currentFrame > _drawEndIndex) _currentFrame = _drawStartIndex;

        uint now = _owner.TickCount;
        if (unchecked(now - _lastFrameTick) >= unchecked((uint)Math.Max(0, _frameTime)))
        {
            _currentFrame++;
            if (_currentFrame > _drawEndIndex)
            {
                _currentFrame = _drawStartIndex;
                if (_playCount > 0) _currentCount++;
                _owner.NotifyAnimationFrameChanged(0, _currentCount, _currentFrame);
            }
            _lastFrameTick = _owner.TickCount;
        }

        ButtonTexture? texture = _image.GetCachedImage(_currentFrame, out int imageX, out int imageY);
        if (texture is null) return;
        Rectangle parent = _owner.Host.VirtualRect;
        int x = parent.Left + OffsetX + (_useImageOffset ? imageX : 0);
        int y = parent.Top + OffsetY + (_useImageOffset ? imageY : 0);
        int blend = _owner.HostBlend(BlendDraw);
        if (_outsideAreaDraw)
        {
            _owner.Host.Canvas.Draw(x, y, texture, blend);
            return;
        }
        Rectangle dst = new(x, y, texture.Width, texture.Height);
        Rectangle source = texture.ClientRect;
        if (dst.Left < parent.Left) { source.X += parent.Left - dst.Left; source.Width -= parent.Left - dst.Left; dst.Width -= parent.Left - dst.Left; dst.X = parent.Left; }
        if (dst.Right > parent.Right) { int cut = dst.Right - parent.Right; source.Width -= cut; dst.Width -= cut; }
        if (dst.Top < parent.Top) { source.Y += parent.Top - dst.Top; source.Height -= parent.Top - dst.Top; dst.Height -= parent.Top - dst.Top; dst.Y = parent.Top; }
        if (dst.Bottom > parent.Bottom) { int cut = dst.Bottom - parent.Bottom; source.Height -= cut; dst.Height -= cut; }
        if (dst.Width > 0 && dst.Height > 0 && source.Width > 0 && source.Height > 0)
            _owner.Host.Canvas.Draw(dst.X, dst.Y, source, texture, blend);
    }

    private bool ShouldShow()
    {
        var host = _owner.Host;
        return ShowType switch
        {
            ButtonAnimationShowType.AlwaysShow => true,
            ButtonAnimationShowType.EnableShow => host.Enabled,
            ButtonAnimationShowType.DisableShow => !host.Enabled,
            _ when _owner.Style == ButtonStyle.Button && host.MouseDowned => ShowType == ButtonAnimationShowType.DownShow,
            _ when _owner.Style == ButtonStyle.Button && host.MouseMoveed => ShowType == ButtonAnimationShowType.HotShow,
            _ when _owner.Style == ButtonStyle.Button => ShowType == ButtonAnimationShowType.NormalShow,
            _ when host.MouseMoveed && _owner.Checked => ShowType == ButtonAnimationShowType.CheckShow,
            _ when host.MouseMoveed && host.MouseDowned => ShowType == ButtonAnimationShowType.DownShow,
            _ when host.MouseMoveed => ShowType == ButtonAnimationShowType.HotShow,
            _ when _owner.Checked => ShowType == ButtonAnimationShowType.CheckShow,
            _ => ShowType == ButtonAnimationShowType.NormalShow
        };
    }
    private bool _outsideAreaDraw;
    public void SetOutsideAreaDraw(bool value) => _outsideAreaDraw = value;
    private void ResolveImage() { if (_onGetImage is not null) Image = _onGetImage(this, _imageType); }
    private void Changed() => OnChange?.Invoke();
}

/// <summary>
/// Button behavior and state. Geometry/event dispatch are supplied by IImageButtonHost,
/// which is implemented by the migrated DxControls/HGE runtime.
/// </summary>
public sealed class TDxImageButton
{
    private bool _checked;
    private int _captionOffsetX, _captionOffsetY, _expandWidth;
    private ButtonStyle _style = ButtonStyle.Button;
    private Rectangle _lastVisibleRect;

    public TDxImageButton(IImageButtonHost host, Func<uint>? tickCount = null)
    {
        Host = host ?? throw new ArgumentNullException(nameof(host));
        TickCountProvider = tickCount ?? (() => unchecked((uint)Environment.TickCount));
        Host.AutoSize = true;
        if (Host.Width == 0) Host.Width = 100;
        if (Host.Height == 0) Host.Height = 20;
        ImageIndex = new ButtonImageIndex(DoCaptionChange);
        CaptionColor = new ButtonFontSet();
        Animation = new TButtonAnimation(this, TickCount);
        Animation.OnChange += Host.NotifyCaptionChanged;
        CaptionDownOffsetX = CaptionDownOffsetY = 1;
    }

    internal IImageButtonHost Host { get; }
    internal Func<uint> TickCountProvider { get; }
    public uint TickCount => TickCountProvider();
    public ButtonImageIndex ImageIndex { get; }
    public ButtonFontSet CaptionColor { get; }
    public TButtonAnimation Animation { get; }
    public string Caption { get; set; } = string.Empty;
    public ButtonStyle Style { get => _style; set { _style = value; DoCaptionChange(); } }
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_style == ButtonStyle.Radio && value)
                foreach (var sibling in Host.Owner?.ChildImageButtons ?? Array.Empty<TDxImageButton>())
                    if (!ReferenceEquals(sibling, this) && sibling.Style == ButtonStyle.Radio) sibling._checked = false;
            _checked = value;
        }
    }
    public ButtonClickSound ClickCount { get; set; }
    public ButtonCaptionAlignment Alignment { get; set; } = ButtonCaptionAlignment.Center;
    public ButtonMouseEvents MouseEvents { get; set; } = ButtonMouseEvents.Left | ButtonMouseEvents.Right | ButtonMouseEvents.Middle;
    public int CaptionDownOffsetX { get; set; }
    public int CaptionDownOffsetY { get; set; }
    public int ButtonDownOffsetX { get; set; }
    public int ButtonDownOffsetY { get; set; }
    public int CaptionOffsetX
    {
        get => _captionOffsetX;
        set { if (_captionOffsetX == value) return; _captionOffsetX = value; DoCaptionChange(); }
    }
    public int CaptionOffsetY
    {
        get => _captionOffsetY;
        set { if (_captionOffsetY == value) return; _captionOffsetY = value; DoCaptionChange(); }
    }
    public ButtonDrawAlignment DrawAligment { get; set; } = ButtonDrawAlignment.Fill;
    public int ExpandWidth
    {
        get => _expandWidth;
        set { if (_expandWidth == value) return; _expandWidth = value; DoCaptionChange(); }
    }
    public int BlendMode { get; set; } = 2;
    public int MouseDownBlendMode { get; set; } = 2;
    public int MouseMoveBlendMode { get; set; } = 2;
    public bool Transparent { get; set; }
    public int BorderColorUp { get; set; }
    public bool AutoSize { get => Host.AutoSize; set => Host.AutoSize = value; }
    public ButtonAnimationFrameChanged? OnAnimationFrameChanged { get; set; }
    public ButtonRealAreaTest? OnInRealArea { get; set; }
    public Action<TDxImageButton, ButtonClickSound>? OnClickSound { get; set; }

    internal int HostBlend(bool blend) => blend ? Host.Canvas.BlendSourceAlphaColor : 2;
    internal void NotifyAnimationFrameChanged(int animation, int count, int frame) =>
        OnAnimationFrameChanged?.Invoke(this, animation, count, frame);

    public void SetOnGetImage(ButtonImageResolver? resolver)
    {
        ImageIndex.OnGetImage = resolver;
        Animation.OnGetImage = resolver;
    }

    public void MouseDown(int x, int y)
    {
        if (Host.PopupMenu is { } popup)
        {
            Rectangle rect = Host.VirtualRect;
            popup.Top = rect.Bottom + popup.Height > popup.RootHeight ? rect.Top - popup.Height : rect.Bottom;
            popup.ResetItemIndex(); popup.Left = rect.Left; popup.Width = Host.Width; popup.Visible = true;
        }
        Host.BaseMouseDown(x, y);
    }

    public bool InRange(int x, int y)
    {
        Rectangle visible = Host.VisibleRect;
        if (Style == ButtonStyle.Button)
            return Host.BaseInRange(x, y);
        if (!visible.Contains(x, y)) return false;
        return OnInRealArea?.Invoke(this, x - Host.VirtualRect.Left, y - Host.VirtualRect.Top) ?? true;
    }

    public void Click(int x, int y)
    {
        if (!Host.CanMouse) return;
        if (Host.Designing) { Host.BaseClick(x, y); return; }
        if (Style == ButtonStyle.Radio)
        {
            foreach (var sibling in Host.Owner?.ChildImageButtons ?? Array.Empty<TDxImageButton>())
                if (sibling.Style == ButtonStyle.Radio) sibling._checked = false;
            if (Checked) return;
            Checked = true;
            InvokeClickSound(); Host.BaseClick(x, y); return;
        }
        if (Style == ButtonStyle.CheckBox) Checked = !Checked;
        InvokeClickSound(); Host.BaseClick(x, y);
    }

    /// <summary>Matches TDxControl.MouseUp: only configured left/right buttons fire a click.</summary>
    public void MouseUp(ButtonMouseButton button, int x, int y)
    {
        bool canMouse = (button == ButtonMouseButton.Left && (MouseEvents & ButtonMouseEvents.Left) != 0) ||
                        (button == ButtonMouseButton.Right && (MouseEvents & ButtonMouseEvents.Right) != 0);
        if (Host.BaseMouseUp(button, x, y) && canMouse) Click(x, y);
    }

    public void Paint()
    {
        Rectangle visible = Host.VisibleRect;
        if (visible.Bottom <= visible.Top || visible.Right <= visible.Left) return;
        Rectangle virtualRect = Host.VirtualRect;
        Host.BasePaint();
        if (Animation.DrawBeforeDef) Animation.Paint();
        Host.StartPaint();
        if (Host.Designing) Host.Canvas.FrameRect(virtualRect, virtualRect, visible, BorderColorUp);
        if (!Host.TryPaintOverride()) PaintImageFace(virtualRect, visible);
        DoDrawCaption(virtualRect, visible);
        if (!Animation.DrawBeforeDef) Animation.Paint();
        Host.StopPaint();
        _lastVisibleRect = visible;
    }

    public void Assign(TDxImageButton source)
    {
        ArgumentNullException.ThrowIfNull(source);
        AutoSize = source.AutoSize; Alignment = source.Alignment; BlendMode = source.BlendMode; MouseDownBlendMode = source.MouseDownBlendMode;
        MouseMoveBlendMode = source.MouseMoveBlendMode; ButtonDownOffsetX = source.ButtonDownOffsetX;
        ButtonDownOffsetY = source.ButtonDownOffsetY; Caption = source.Caption; Style = source.Style;
        Checked = source.Checked; ClickCount = source.ClickCount; CaptionDownOffsetX = source.CaptionDownOffsetX;
        CaptionDownOffsetY = source.CaptionDownOffsetY; CaptionOffsetX = source.CaptionOffsetX;
        CaptionOffsetY = source.CaptionOffsetY; ExpandWidth = source.ExpandWidth; Transparent = source.Transparent;
        // TDxImageButton.Assign copies these button-owned interaction/layout
        // properties after the inherited control fields. Keep them here too;
        // they are not part of IImageButtonHost's base-property seam.
        MouseEvents = source.MouseEvents;
        DrawAligment = source.DrawAligment;
        ImageIndex.Assign(source.ImageIndex); Animation.Assign(source.Animation);
        CaptionColor.Up = source.CaptionColor.Up; CaptionColor.Hot = source.CaptionColor.Hot;
        CaptionColor.Down = source.CaptionColor.Down; CaptionColor.Checked = source.CaptionColor.Checked;
        CaptionColor.Disabled = source.CaptionColor.Disabled; DoCaptionChange();
    }

    private void InvokeClickSound()
    {
        OnClickSound?.Invoke(this, ClickCount);
    }

    private void PaintImageFace(Rectangle virtualRect, Rectangle visibleRect)
    {
        IButtonImageCollection? images = ImageIndex.Image;
        if (images is null) return;
        int face = SelectFaceIndex();
        if (face < 0) return;
        ButtonTexture? texture = images.GetImage(face, grayscale: !Host.Enabled);
        if (texture is null) return;
        Rectangle destination = virtualRect;
        if (Alignment == ButtonCaptionAlignment.Left) destination.X = destination.Right - texture.Width;
        if (Host.MouseDowned && Style == ButtonStyle.Button)
            destination.Offset(CaptionOffsetX + ButtonDownOffsetX, CaptionOffsetY + ButtonDownOffsetY);
        if (Style == ButtonStyle.Button && Host.MouseDowned && ButtonDownOffsetX == 0 && ButtonDownOffsetY == 0)
            destination.Offset(0, 0);
        if (DrawAligment == ButtonDrawAlignment.Bottom && destination.Height > texture.Height)
            destination.Y += destination.Height - texture.Height;
        Host.DrawButtonFace(destination, virtualRect, visibleRect, texture, Host.MouseDowned ? MouseDownBlendMode : Host.MouseMoveed ? MouseMoveBlendMode : BlendMode);
    }

    private int SelectFaceIndex()
    {
        if (Style == ButtonStyle.Button)
        {
            if (Host.MouseDowned) return ImageIndex.Down >= 0 ? ImageIndex.Down : ImageIndex.Up;
            if (Host.MouseMoveed) return ImageIndex.Hot >= 0 ? ImageIndex.Hot : ImageIndex.Up;
            return ImageIndex.Up;
        }
        if (Host.MouseMoveed)
        {
            if (Checked) return ImageIndex.Checked >= 0 ? ImageIndex.Checked : ImageIndex.Down;
            if (Host.MouseDowned && ImageIndex.Down >= 0 && ImageIndex.Checked >= 0) return ImageIndex.Down;
            return ImageIndex.Hot >= 0 ? ImageIndex.Hot : ImageIndex.Up;
        }
        if (Checked) return ImageIndex.Checked >= 0 ? ImageIndex.Checked : ImageIndex.Down;
        return ImageIndex.Up;
    }

    private void DoDrawCaption(Rectangle virtualRect, Rectangle visibleRect)
    {
        if (Caption.Length == 0 || visibleRect.Width <= 0 || visibleRect.Height <= 0) return;
        ButtonFontState state = !Host.Enabled ? ButtonFontState.Disabled : Host.MouseDowned ? ButtonFontState.Down : Host.MouseMoveed ? ButtonFontState.Hot : ButtonFontState.Up;
        ButtonFont font = CaptionColor.For(state);
        int dx = Host.Enabled ? CaptionOffsetX + (Host.MouseDowned ? CaptionDownOffsetX : 0) : 0;
        int dy = Host.Enabled ? CaptionOffsetY + (Host.MouseDowned ? CaptionDownOffsetY : 0) : 0;
        Size size = Host.Captions.Measure(Caption, font);
        if (font.Bold) { size.Width += 2; size.Height += 2; }
        Rectangle dest = new(virtualRect.Left, virtualRect.Top, size.Width, size.Height);
        Host.Captions.Draw(Caption, font, dest, visibleRect, virtualRect, Alignment, dx, dy, 3);
    }

    private void DoCaptionChange()
    {
        if (!AutoSize) return;
        ButtonTexture? texture = null;
        if (ImageIndex.Image is not null && SelectFaceIndex() >= 0)
            texture = ImageIndex.Image.GetImage(SelectFaceIndex());
        if (Caption.Length == 0)
        {
            if (texture is not null) { Host.Width = texture.Width; Host.Height = texture.Height; }
            return;
        }
        if (Style == ButtonStyle.Button && texture is { Width: >= 2, Height: >= 2 })
        { Host.Width = texture.Width; Host.Height = texture.Height; return; }
        Size text = Host.Captions.Measure(Caption, CaptionColor.Up);
        if (CaptionColor.Up.Bold) { text.Width += 2; text.Height += 2; }
        if (texture is not null) { text.Width += 1 + texture.Width; text.Height = Math.Max(text.Height, texture.Height); }
        Host.Width = text.Width + ExpandWidth;
        Host.Height = text.Height;
        Host.NotifyCaptionChanged();
    }
}
