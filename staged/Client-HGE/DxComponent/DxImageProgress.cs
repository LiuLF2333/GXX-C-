using System.Drawing;
using System.Globalization;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>Value alignment in the original VCL TAlignment order.</summary>
public enum DxProgressValueAlignment { Left, Right, Center }

/// <summary>Value projection of the Delphi TDxFont owned by TProgressSetting.</summary>
public sealed class DxProgressFont
{
    private readonly Action? _changed;
    private string _name = string.Empty;
    private int _size = 9;
    private bool _bold = true;
    private int _color = unchecked((int)0xFFFFFFFF);
    private int _backgroundColor = unchecked((int)0xFF000000);
    private int _style;

    internal DxProgressFont(Action? changed = null) => _changed = changed;

    public string Name { get => _name; set { if (_name == value) return; _name = value; _changed?.Invoke(); } }
    public int Size { get => _size; set { if (_size == value) return; _size = value; _changed?.Invoke(); } }
    public bool Bold { get => _bold; set { if (_bold == value) return; _bold = value; _changed?.Invoke(); } }
    public int Color { get => _color; set { if (_color == value) return; _color = value; _changed?.Invoke(); } }
    public int BackgroundColor { get => _backgroundColor; set { if (_backgroundColor == value) return; _backgroundColor = value; _changed?.Invoke(); } }
    public int Style { get => _style; set { if (_style == value) return; _style = value; _changed?.Invoke(); } }

    public void Assign(DxProgressFont source)
    {
        ArgumentNullException.ThrowIfNull(source);
        _color = source.Color;
        _backgroundColor = source.BackgroundColor;
        _name = source.Name;
        _style = source.Style;
        _size = source.Size;
        _bold = source.Bold;
        _changed?.Invoke();
    }
}

public readonly record struct DxProgressGlyph(int Width, int Height, object? NativeGlyph = null);

/// <summary>Adapter for TextureFonts.FindFont, THGEFont glyph layout, and TDxControl.DrawCaption.</summary>
public interface IDxImageProgressFontRenderer
{
    bool TryGetFont(string name, int size, int style, out object? font);
    IReadOnlyList<DxProgressGlyph> GetImageInfos(object font, string text);
    int TextHeight(object font, string text);
    void DrawCaption(object font, DxProgressFont settings, DxProgressValueAlignment alignment,
        IReadOnlyList<DxProgressGlyph> glyphs, Rectangle destination, Rectangle visibleRect,
        Rectangle virtualRect, int offsetX, int offsetY);
}

/// <summary>
/// Host boundary for inherited TDxControl state and rendering callbacks. Image and font services
/// are injected so this unit keeps the original HGE draw geometry without owning engine globals.
/// </summary>
public interface IDxImageProgressHost
{
    Rectangle VirtualRect { get; }
    Rectangle VisibleRect { get; }
    bool Visible { get; }
    bool Designing { get; }
    bool AutoSize { get; }
    int Width { get; set; }
    int Height { get; set; }
    void SetAutoSize(bool value);
    /// <summary>
    /// Copies the inherited TDxControl fields copied by Delphi TDxImageProgress.Assign:
    /// enabled/visible/transparent/focus/floating/owner-move/mouse events, reference and
    /// alignment settings, AutoSize/background, ImageIndex, and BorderColor. Geometry is
    /// assigned explicitly by DxImageProgress.Assign.
    /// </summary>
    void AssignInheritedStateFrom(IDxImageProgressHost source);
    int BorderColor { get; }
    IGameCanvas Canvas { get; }
    IDxImageProgressFontRenderer Fonts { get; }
    void FrameRect(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, int color);
    void StartSubPaint(DxImageProgress sender);
    void PaintChildControls(DxImageProgress sender);
    void StopPaint(DxImageProgress sender);
}

/// <summary>Settings/data model corresponding to Delphi TProgressSetting.</summary>
public sealed class DxProgressSetting
{
    private readonly DxImageProgress _owner;
    private DxProgressFont _font;
    private ImageType _imageType = ImageType.PrguseWil;
    private GetImageHandler? _onGetImage;
    private IGameImages? _image;
    private int _imageBackground = -1;
    private int _imageProgress = -1;

    internal DxProgressSetting(DxImageProgress owner)
    {
        _owner = owner;
        _font = new DxProgressFont(NotifyFontChanged);
        _font.Bold = true;
        _font.Color = unchecked((int)0xFFFFFFFF);
        ValueType = ProgressValueType.Value;
        ValueSplite = "-";
        ValueAlignment = DxProgressValueAlignment.Center;
        Max = 100;
        Value = 50;
    }

    public event EventHandler? Changed;
    public DxProgressFont Font { get => _font; set { if (ReferenceEquals(_font, value)) return; _font.Assign(value); } }
    public ImageType ImageType
    {
        get => _imageType;
        set
        {
            if (_imageType == value) return;
            _imageType = value;
            ResolveImage();
            NotifyChanged();
        }
    }
    public IGameImages? Image => _image;
    public GetImageHandler? OnGetImage
    {
        get => _onGetImage;
        set { _onGetImage = value; ResolveImage(); NotifyChanged(); }
    }
    public int ImageBG { get => _imageBackground; set { if (_imageBackground == value) return; _imageBackground = value; NotifyChanged(); } }
    public int ImageProgress { get => _imageProgress; set { if (_imageProgress == value) return; _imageProgress = value; NotifyChanged(); } }
    public int ImageProgressX { get; set; }
    public int ImageProgressY { get; set; }
    public ProgressValueType ValueType { get; set; }
    public string ValueSplite { get; set; } = "-";
    public DxProgressValueAlignment ValueAlignment { get; set; } = DxProgressValueAlignment.Center;
    public string ValuePrefix { get; set; } = string.Empty;
    public string ValueSuffix { get; set; } = string.Empty;
    public uint Max { get; set; } = 100;
    public uint Min { get; set; }
    public uint Value { get; set; } = 50;

    public void Assign(DxProgressSetting source)
    {
        ArgumentNullException.ThrowIfNull(source);
        OnGetImage = source.OnGetImage;
        _imageType = source._imageType;
        Font.Assign(source.Font);
        _imageBackground = source._imageBackground;
        _imageProgress = source._imageProgress;
        ValueType = source.ValueType;
        ValueSplite = source.ValueSplite;
        ValueAlignment = source.ValueAlignment;
        ValuePrefix = source.ValuePrefix;
        ValueSuffix = source.ValueSuffix;
        Max = source.Max;
        Min = source.Min;
        Value = source.Value;
        NotifyChanged();
    }

    private void ResolveImage() => _onGetImage?.Invoke(this, _imageType, ref _image);
    private void NotifyFontChanged() => Changed?.Invoke(this, EventArgs.Empty);
    private void NotifyChanged()
    {
        _owner.RecallAutoSize();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>
/// Port of TDxImageProgress's image/value rendering model. This records the same source
/// rectangles, offsets, caption geometry, child paint order, and autosize rules as the Delphi
/// control; HGE rendering and inherited control state remain host responsibilities.
/// </summary>
public sealed class DxImageProgress
{
    private readonly IDxImageProgressHost _host;

    public DxImageProgress(IDxImageProgressHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Width = 90;
        Height = 20;
        ProgressSetting = new DxProgressSetting(this);
        ProgressSetting.OnGetImage = null;
    }

    public int Left { get; set; }
    public int Top { get; set; }
    public int Width { get => _host.Width; set => _host.Width = value; }
    public int Height { get => _host.Height; set => _host.Height = value; }
    public DxProgressSetting ProgressSetting { get; }
    public bool AutoSize { get => _host.AutoSize; set => _host.SetAutoSize(value); }

    public GetImageHandler? OnGetImage
    {
        set => ProgressSetting.OnGetImage = value;
    }

    public void Assign(DxImageProgress source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Left = source.Left;
        Top = source.Top;
        Width = source.Width;
        Height = source.Height;
        _host.AssignInheritedStateFrom(source._host);
        ProgressSetting.Assign(source.ProgressSetting);
    }

    public void Paint()
    {
        Rectangle visible = _host.VisibleRect;
        if (visible.Bottom <= visible.Top || visible.Right <= visible.Left)
            return;
        Rectangle virtualRect = _host.VirtualRect;
        DxProgressSetting setting = ProgressSetting;
        IGameImages? images = setting.Image;

        if (images is not null)
        {
            if (setting.ImageBG >= 0 && images[setting.ImageBG] is { } background)
            {
                var source = new Rectangle(0, 0, Math.Min(background.Width, Width), Math.Min(background.Height, Height));
                _host.Canvas.Draw(virtualRect.Left, virtualRect.Top, source, background, _host.Canvas.BlendDefault);
            }

            if (setting.ImageProgress >= 0 && setting.Max > setting.Min && setting.Value >= setting.Min &&
                images[setting.ImageProgress] is { } progressTexture)
            {
                Rectangle source = new(0, 0, progressTexture.Width, progressTexture.Height);
                uint denominator = setting.Max - setting.Min;
                uint value = Math.Min(setting.Value, setting.Max);
                int scaledWidth = Round(source.Width / (double)denominator * value);
                source = new Rectangle(source.Left, source.Top, scaledWidth, source.Height);
                _host.Canvas.Draw(virtualRect.Left + setting.ImageProgressX,
                    virtualRect.Top + setting.ImageProgressY, source, progressTexture, _host.Canvas.BlendDefault);
            }

            if (setting.ImageBG >= 0 && setting.Max > setting.Min && setting.Value >= setting.Min)
                PaintValueText(setting, virtualRect, visible);
        }

        _host.StartSubPaint(this);
        _host.PaintChildControls(this);
        if (_host.Visible)
        {
            _host.StopPaint(this);
        }
        if (_host.Designing)
            _host.FrameRect(virtualRect, virtualRect, visible, _host.BorderColor);
    }

    internal void RecallAutoSize()
    {
        if (!_host.AutoSize || ProgressSetting.Image is not { } images || ProgressSetting.ImageBG < 0 ||
            images[ProgressSetting.ImageBG] is not { } background || (long)background.Width * background.Height <= 4)
            return;
        Width = background.Width;
        Height = background.Height;
    }

    private void PaintValueText(DxProgressSetting setting, Rectangle virtualRect, Rectangle visibleRect)
    {
        string text = setting.ValueType switch
        {
            ProgressValueType.ValueAndMax => setting.ValuePrefix + setting.Value.ToString(CultureInfo.InvariantCulture) +
                                             setting.ValueSplite + setting.Max.ToString(CultureInfo.InvariantCulture) + setting.ValueSuffix,
            ProgressValueType.Value => setting.ValuePrefix + setting.Value.ToString(CultureInfo.InvariantCulture) + setting.ValueSuffix,
            ProgressValueType.Percentage => setting.ValuePrefix +
                RoundToLong(setting.Value / (double)(setting.Max - setting.Min) * 100).ToString(CultureInfo.InvariantCulture) + "%" + setting.ValueSuffix,
            _ => string.Empty
        };
        if (text.Length == 0 || !_host.Fonts.TryGetFont(setting.Font.Name, setting.Font.Size, setting.Font.Style, out object? font) || font is null)
            return;

        IReadOnlyList<DxProgressGlyph> glyphs = _host.Fonts.GetImageInfos(font, text);
        int width = 0;
        int height = 0;
        foreach (DxProgressGlyph glyph in glyphs)
        {
            if (width < glyph.Width) width = glyph.Width;
            height = checked(height + (glyph.Height <= 0 ? _host.Fonts.TextHeight(font, "0") : glyph.Height));
        }
        if (setting.Font.Bold)
        {
            width = checked(width + 2);
            height = checked(height + 2);
        }

        _host.Fonts.DrawCaption(font, setting.Font, setting.ValueAlignment, glyphs,
            new Rectangle(virtualRect.Left, virtualRect.Top, width, height), visibleRect, virtualRect, 0, 0);
    }

    private static int Round(double value) => checked((int)Math.Round(value, MidpointRounding.ToEven));
    private static long RoundToLong(double value) => checked((long)Math.Round(value, MidpointRounding.ToEven));
}
