using System;
using System.Collections.Generic;
using System.Drawing;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent.SwitchButton;

/// <summary>Delphi TAlignment values used by TDxSwitchButton captions.</summary>
public enum SwitchTextAlignment { Left, Right, Center }
public enum SwitchDrawAlignment { Fill, Bottom }
public enum SwitchClickSound { None, Stone, Glass, Normal }

/// <summary>One font state copied from TDxCaptionColor. Color is the legacy BGR integer.</summary>
public sealed record SwitchCaptionFont(string Name, int Size, int Style, bool Bold, int Color);

public sealed class SwitchCaptionColors
{
    private static readonly SwitchCaptionFont DefaultFont = new(string.Empty, 9, 0, true, 0x00FFFFFF);
    private static readonly SwitchCaptionFont DisabledFont = new(string.Empty, 9, 0, true,
        unchecked((int)0x8000000F));

    // TDxCaptionColor.Create uses TDxFont defaults (empty name, 9 pt, bold) for
    // all states, then sets the disabled color to Delphi clBtnFace.
    public SwitchCaptionFont Up { get; set; } = DefaultFont with { };
    public SwitchCaptionFont Hot { get; set; } = DefaultFont with { };
    public SwitchCaptionFont Down { get; set; } = DefaultFont with { };
    public SwitchCaptionFont Disabled { get; set; } = DisabledFont with { };
}

/// <summary>
/// The Delphi TDxImageIndex had six separately indexed texture arrays. The renderer adapter
/// must preserve its normal/grayscale lookup and the source cache's index/error behavior.
/// </summary>
public interface ISwitchButtonImages
{
    IGameTexture? GetImage(int index, bool grayscale);
}

public delegate ISwitchButtonImages? SwitchButtonImageResolver(object sender, ImageType imageType);

public sealed class SwitchButtonImageIndex
{
    private readonly Action _changed;
    private ImageType _imageType = ImageType.PrguseWil;
    private ISwitchButtonImages? _image;
    private SwitchButtonImageResolver? _onGetImage;
    private int _up = -1, _hot = -1, _down = -1;

    internal SwitchButtonImageIndex(Action changed) => _changed = changed;

    public ImageType ImageType
    {
        get => _imageType;
        set { if (_imageType == value) return; _imageType = value; Resolve(); _changed(); }
    }
    public ISwitchButtonImages? Image { get => _image; set { if (ReferenceEquals(value, _image)) return; _image = value; _changed(); } }
    public int Up { get => _up; set { if (_up == value) return; _up = value; _changed(); } }
    public int Hot { get => _hot; set { if (_hot == value) return; _hot = value; _changed(); } }
    public int Down { get => _down; set { if (_down == value) return; _down = value; _changed(); } }

    public SwitchButtonImageResolver? OnGetImage
    {
        get => _onGetImage;
        // Delphi SetOnGetImage resolves the image and then raises Changed even
        // when the resolver returns the same image reference (or null).  The
        // explicit notification is required for AutoSize/layout observers.
        set { _onGetImage = value; Resolve(); _changed(); }
    }

    public void Assign(SwitchButtonImageIndex source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // TDxImageIndex.Assign writes Image, OnGetImage and ImageType in this
        // order; each setter can invoke the resolver and change the image.
        Image = source.Image;
        OnGetImage = source.OnGetImage;
        ImageType = source.ImageType;
        Up = source.Up;
        Hot = source.Hot;
        Down = source.Down;
        _changed();
    }

    private void Resolve() { if (_onGetImage is not null) Image = _onGetImage(this, _imageType); }
}

/// <summary>Port of Delphi TButtonSetting; direct fields retain the source notification behavior.</summary>
public sealed class TButtonSetting
{
    private readonly TDxSwitchButton _owner;
    private int _captionOffsetX, _captionOffsetY;
    private SwitchCaptionColors _captionColor;

    internal TButtonSetting(TDxSwitchButton owner)
    {
        _owner = owner;
        ImageIndex = new SwitchButtonImageIndex(DoChanged);
        _captionColor = new SwitchCaptionColors();
        CaptionDownOffsetX = CaptionDownOffsetY = 1;
        DrawAligment = SwitchDrawAlignment.Fill;
    }

    public SwitchButtonImageIndex ImageIndex { get; }
    public string Caption { get; set; } = string.Empty;
    public SwitchTextAlignment Alignment { get; set; } = SwitchTextAlignment.Center;
    public SwitchClickSound ClickSound { get; set; }
    public SwitchCaptionColors CaptionColor
    {
        get => _captionColor;
        set { _captionColor = value ?? throw new ArgumentNullException(nameof(value)); DoChanged(); }
    }
    public int CaptionOffsetX { get => _captionOffsetX; set { if (_captionOffsetX == value) return; _captionOffsetX = value; DoChanged(); } }
    public int CaptionOffsetY { get => _captionOffsetY; set { if (_captionOffsetY == value) return; _captionOffsetY = value; DoChanged(); } }
    public int CaptionDownOffsetX { get; set; }
    public int CaptionDownOffsetY { get; set; }
    public int ButtonDownOffsetX { get; set; }
    public int ButtonDownOffsetY { get; set; }
    public SwitchDrawAlignment DrawAligment { get; set; }

    public void Assign(TButtonSetting source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ImageIndex.Assign(source.ImageIndex);
        Caption = source.Caption;
        ClickSound = source.ClickSound;
        CaptionColor = new SwitchCaptionColors
        {
            Up = source.CaptionColor.Up with { },
            Hot = source.CaptionColor.Hot with { },
            Down = source.CaptionColor.Down with { },
            Disabled = source.CaptionColor.Disabled with { }
        };
        CaptionOffsetX = source.CaptionOffsetX;
        CaptionOffsetY = source.CaptionOffsetY;
        CaptionDownOffsetX = source.CaptionDownOffsetX;
        CaptionDownOffsetY = source.CaptionDownOffsetY;
        ButtonDownOffsetX = source.ButtonDownOffsetX;
        ButtonDownOffsetY = source.ButtonDownOffsetY;
        DrawAligment = source.DrawAligment;
        // Delphi Assign does not copy Alignment; retain that source behavior.
        DoChanged();
    }

    private void DoChanged() => _owner.RecallAutoSize();
}

/// <summary>
/// Boundary to TDxControl, HGECanvas, HGEFontEx, TextureFonts and game image storage.
/// Paint methods receive the original rectangles/offsets so the concrete renderer owns clipping,
/// blending, glyph layout and transparency exactly as in the Delphi runtime.
/// </summary>
public interface IDxSwitchButtonHost
{
    Rectangle VirtualRect { get; }
    Rectangle VisibleRect { get; }
    int Width { get; set; }
    int Height { get; set; }
    bool AutoSize { get; }
    bool Enabled { get; }
    bool Designing { get; }
    bool MouseDowned { get; }
    bool MouseMoveed { get; }
    bool CanMouse { get; }
    SwitchTextAlignment ImageAlignment { get; }
    int BorderColorUp { get; }
    int BlendMode { get; }
    Action<TDxSwitchButton>? OnStartPaint { get; }
    Action<TDxSwitchButton>? OnPaint { get; }
    Action<TDxSwitchButton>? OnStopPaint { get; }
    Action<TDxSwitchButton, int, int>? OnClick { get; }
    bool IsRealArea(int x, int y);
    void InvalidateAutoSize();
    void BasePaint();
    void DrawDesignFrame(Rectangle virtualRect, Rectangle visibleRect, int color);
    void DrawImage(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect,
        IGameTexture texture, int blendMode);
    SwitchCaptionFont? FindCaptionFont(SwitchCaptionFont font);
    IReadOnlyList<Size> GetCaptionImageMetrics(SwitchCaptionFont font, string caption);
    int TextHeight(SwitchCaptionFont font, string sample);
    void DrawCaption(SwitchCaptionFont font, string caption, SwitchTextAlignment alignment,
        Rectangle textBounds, Rectangle visibleRect, Rectangle virtualRect, int offsetX, int offsetY);
    void BaseClick(int x, int y);
    void CopyBasePropertiesFrom(IDxSwitchButtonHost source);
}

/// <summary>Behavior port of TDxSwitchButton, with both open and closed image/caption states.</summary>
public sealed class TDxSwitchButton
{
    private bool _isOpen;

    public TDxSwitchButton(IDxSwitchButtonHost host)
    {
        Host = host ?? throw new ArgumentNullException(nameof(host));
        CloseSetting = new TButtonSetting(this);
        OpenSetting = new TButtonSetting(this);
        if (Host.Width == 0) Host.Width = 100;
        if (Host.Height == 0) Host.Height = 20;
    }

    private IDxSwitchButtonHost Host { get; }
    public bool IsOpen
    {
        get => _isOpen;
        set { if (_isOpen == value) return; _isOpen = value; RecallAutoSize(); }
    }
    public TButtonSetting CloseSetting { get; }
    public TButtonSetting OpenSetting { get; }

    public void SetOnGetImage(SwitchButtonImageResolver? resolver)
    {
        CloseSetting.ImageIndex.OnGetImage = resolver;
        OpenSetting.ImageIndex.OnGetImage = resolver;
    }

    public bool IsRealArea(int x, int y) => Host.IsRealArea(x, y);

    public void Click(int x, int y)
    {
        if (!Host.CanMouse) return;
        if (!Host.Designing) _isOpen = !_isOpen;
        Host.BaseClick(x, y);
    }

    public void Assign(TDxSwitchButton source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Host.CopyBasePropertiesFrom(source.Host);
        CloseSetting.Assign(source.CloseSetting);
        OpenSetting.Assign(source.OpenSetting);
    }

    public void Paint()
    {
        Rectangle visible = Host.VisibleRect;
        if (visible.Bottom <= visible.Top || visible.Right <= visible.Left) return;
        Rectangle virtualRect = Host.VirtualRect;
        Host.BasePaint();
        TButtonSetting setting = IsOpen ? OpenSetting : CloseSetting;
        if (Host.Designing) Host.DrawDesignFrame(virtualRect, visible, Host.BorderColorUp);
        Host.OnStartPaint?.Invoke(this);

        bool overridePaint = Host.OnPaint is not null;
        if (overridePaint) Host.OnPaint!.Invoke(this);
        else PaintImage(setting, virtualRect, visible);

        if (!string.IsNullOrEmpty(setting.Caption)) PaintCaption(setting, virtualRect, visible);
        Host.OnStopPaint?.Invoke(this);
    }

    internal void RecallAutoSize()
    {
        if (!Host.AutoSize) return;
        TButtonSetting setting = IsOpen ? OpenSetting : CloseSetting;
        IGameTexture? texture = ResolveFace(setting, grayscale: false);
        if (texture is not null)
        {
            Host.Width = texture.Width;
            Host.Height = texture.Height;
            Host.InvalidateAutoSize();
        }
    }

    private void PaintImage(TButtonSetting setting, Rectangle virtualRect, Rectangle visible)
    {
        if (setting.ImageIndex.Image is null) return;
        IGameTexture? texture = ResolveFace(setting, grayscale: !Host.Enabled);
        if (texture is null) return;

        Rectangle destination = virtualRect;
        if (Host.ImageAlignment == SwitchTextAlignment.Left)
            destination.X = destination.Right - texture.Width;

        if (Host.MouseDowned)
        {
            destination.Offset(setting.CaptionOffsetX + setting.ButtonDownOffsetX,
                setting.CaptionOffsetY + setting.ButtonDownOffsetY);
        }
        if (setting.DrawAligment == SwitchDrawAlignment.Bottom &&
            destination.Bottom - virtualRect.Top > texture.Height)
            destination.Y += destination.Bottom - virtualRect.Top - texture.Height;

        Host.DrawImage(destination, virtualRect, visible, texture, Host.BlendMode);
    }

    private IGameTexture? ResolveFace(TButtonSetting setting, bool grayscale)
    {
        var images = setting.ImageIndex.Image;
        if (images is null) return null;
        int index = SelectFace(setting.ImageIndex);
        return index >= 0 ? images.GetImage(index, grayscale) : null;
    }

    private int SelectFace(SwitchButtonImageIndex image)
    {
        if (Host.MouseDowned)
        {
            if (image.Down >= 0) return image.Down;
            return image.Up >= 0 ? image.Up : -1;
        }
        if (Host.MouseMoveed)
        {
            if (image.Hot >= 0) return image.Hot;
            return image.Up >= 0 ? image.Up : -1;
        }
        return image.Up;
    }

    private void PaintCaption(TButtonSetting setting, Rectangle virtualRect, Rectangle visible)
    {
        int offsetX, offsetY;
        SwitchCaptionFont font;
        if (!Host.Enabled) { font = setting.CaptionColor.Disabled; offsetX = offsetY = 0; }
        else if (Host.MouseDowned)
        {
            offsetX = setting.CaptionOffsetX + setting.CaptionDownOffsetX;
            offsetY = setting.CaptionOffsetY + setting.CaptionDownOffsetY;
            font = setting.CaptionColor.Down;
        }
        else
        {
            offsetX = setting.CaptionOffsetX;
            offsetY = setting.CaptionOffsetY;
            font = Host.MouseMoveed ? setting.CaptionColor.Hot : setting.CaptionColor.Up;
        }

        SwitchCaptionFont? resolved = Host.FindCaptionFont(font);
        if (resolved is null) return;
        IReadOnlyList<Size> metrics = Host.GetCaptionImageMetrics(resolved, setting.Caption);
        int width = 0, height = 0;
        int fallbackHeight = Host.TextHeight(resolved, "0");
        foreach (Size glyph in metrics)
        {
            if (glyph.Width > width) width = glyph.Width;
            height += glyph.Height <= 0 ? fallbackHeight : glyph.Height;
        }
        Size size = new(width, height);
        if (resolved.Bold) { size.Width += 2; size.Height += 2; }
        Host.DrawCaption(resolved, setting.Caption, setting.Alignment,
            new Rectangle(virtualRect.Left, virtualRect.Top, size.Width, size.Height),
            visible, virtualRect, offsetX, offsetY);
    }
}
