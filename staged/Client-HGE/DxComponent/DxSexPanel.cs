using System;
using System.Drawing;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>The font/color state stored in Delphi's TDxBorderColor.</summary>
public sealed class DxSexPanelBorderFont
{
    public int Color { get; set; } = unchecked((int)0xFFFFFFFF);
    public int BackgroundColor { get; set; } = unchecked((int)0xFF000000);
    public string Name { get; set; } = string.Empty;
    public int Style { get; set; }
    public int Size { get; set; } = 9;
    public bool Bold { get; set; }

    internal void Assign(DxSexPanelBorderFont source)
    {
        Color = source.Color;
        BackgroundColor = source.BackgroundColor;
        Name = source.Name;
        Style = source.Style;
        Size = source.Size;
        Bold = source.Bold;
    }
}

/// <summary>Five-state color set matching TDxBorderColor.Assign.</summary>
public sealed class DxSexPanelBorderColor
{
    public DxSexPanelBorderFont Up { get; } = CreateFont(color: 0x00608490, bold: false);
    public DxSexPanelBorderFont Hot { get; } = CreateFont(color: 0x005894B8, bold: false);
    public DxSexPanelBorderFont Down { get; } = CreateFont(color: 0x005894B8, bold: false);
    public DxSexPanelBorderFont Checked { get; } = CreateFont(color: unchecked((int)0xFFFFFFFF), bold: true);
    public DxSexPanelBorderFont Disabled { get; } = CreateFont(color: unchecked((int)0x8000000F), bold: false);

    public void Assign(DxSexPanelBorderColor source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Up.Assign(source.Up);
        Hot.Assign(source.Hot);
        Down.Assign(source.Down);
        Checked.Assign(source.Checked);
        Disabled.Assign(source.Disabled);
    }

    private static DxSexPanelBorderFont CreateFont(int color, bool bold) => new() { Color = color, Bold = bold };
}

/// <summary>
/// Image selection settings used by TDxSexPanel. Delphi Male/Female image indexes
/// are Integer (signed 32-bit); a negative value suppresses that sex's backdrop.
/// </summary>
public sealed class SexImageSetting
{
    private readonly DxSexPanel _owner;
    private ImageType _imageType = ImageType.PrguseWil;
    private int _male = -1;
    private int _female = -1;
    private GetImageHandler? _onGetImage;
    private IGameImages? _image;

    internal SexImageSetting(DxSexPanel owner) => _owner = owner;

    public event Action<SexImageSetting>? OnChange;
    public IGameImages? Image => _image;

    public GetImageHandler? OnGetImage
    {
        get => _onGetImage;
        set
        {
            _onGetImage = value;
            ResolveImage();
            Changed();
        }
    }

    public ImageType ImageType
    {
        get => _imageType;
        set
        {
            if (_imageType == value) return;
            _imageType = value;
            ResolveImage();
            Changed();
        }
    }

    public int Male
    {
        get => _male;
        set { if (_male != value) { _male = value; Changed(); } }
    }

    public int Female
    {
        get => _female;
        set { if (_female != value) { _female = value; Changed(); } }
    }

    public void Assign(SexImageSetting? source)
    {
        if (source is null) return;
        // Preserve Delphi Assign order: setting OnGetImage first invokes the
        // destination callback using its current image type before fields copy.
        OnGetImage = source.OnGetImage;
        _imageType = source._imageType;
        _male = source._male;
        _female = source._female;
        Changed();
    }

    private void ResolveImage() => _onGetImage?.Invoke(this, _imageType, ref _image);

    private void Changed()
    {
        _owner.RecallAutoSize();
        OnChange?.Invoke(this);
    }
}

/// <summary>
/// Managed rendering/state port of Client-HGE/DxComponent/DxSexPanel.pas.
/// The selected image library and canvas are supplied through the shared Dx
/// control contracts; no renderer-specific objects are fabricated here.
/// </summary>
public sealed class DxSexPanel : DxControl
{
    private bool _isMale = true;
    private bool _useSetting2;
    private GetImageHandler? _onGetImage;

    public DxSexPanel()
    {
        SexImageSetting = new SexImageSetting(this);
        SexImageSetting.OnGetImage = OnGetImage;
        SexImageSetting2 = new SexImageSetting(this);
        SexImageSetting2.OnGetImage = OnGetImage;
        Width = 90;
        Height = 90;
    }

    public bool IsMale
    {
        get => _isMale;
        set { if (_isMale != value) { _isMale = value; RecallAutoSize(); } }
    }

    public bool UseSetting2
    {
        get => _useSetting2;
        set { if (_useSetting2 != value) { _useSetting2 = value; RecallAutoSize(); } }
    }

    public SexImageSetting SexImageSetting { get; }
    public SexImageSetting SexImageSetting2 { get; }
    public DxSexPanelBorderColor BorderColor { get; } = new();
    public GetImageHandler? OnGetImage
    {
        get => _onGetImage;
        set => SetOnGetImage(value);
    }
    public Action<DxSexPanel>? OnStartSubPaint { get; set; }
    public Action<DxSexPanel>? OnStopPaint { get; set; }

    public void SetOnGetImage(GetImageHandler? value)
    {
        _onGetImage = value;
        SexImageSetting.OnGetImage = value;
        SexImageSetting2.OnGetImage = value;
    }

    public override void Paint()
    {
        Rectangle visible = VisibleRect;
        if (visible.Bottom <= visible.Top || visible.Right <= visible.Left) return;

        Rectangle virtualRect = VirtualRect;
        SexImageSetting setting = CurrentSetting;
        IGameTexture? texture = SelectedTexture(setting);
        if (texture is not null)
        {
            var source = new Rectangle(0, 0, Math.Min(texture.Width, Width), Math.Min(texture.Height, Height));
            Canvas?.Draw(virtualRect.Left, virtualRect.Top, source, texture);
        }

        OnStartSubPaint?.Invoke(this);
        for (int index = Controls.Count - 1; index >= 0; index--)
        {
            if (!Visible) break;
            DxControl child = Controls[index];
            if (child.Visible) child.Paint();
        }

        if (Visible) OnStopPaint?.Invoke(this);
        if (Designing)
        {
            OnDesignFrame?.Invoke(this, virtualRect, visible, BorderColor.Up.Color);
        }
    }

    public Action<DxSexPanel, Rectangle, Rectangle, int>? OnDesignFrame { get; set; }

    public void Assign(DxControl source)
    {
        if (source is not DxSexPanel panel) return;
        Left = source.Left;
        Top = source.Top;
        Width = source.Width;
        Height = source.Height;
        Enabled = source.Enabled;
        Visible = source.Visible;
        Transparent = source.Transparent;
        EnableFocus = source.EnableFocus;
        Floating = source.Floating;
        OwnerMove = source.OwnerMove;
        MouseEvents = source.MouseEvents;
        ReferenceX = source.ReferenceX;
        AdjustYByHeight = source.AdjustYByHeight;
        TopAlignment = source.TopAlignment;
        Center = source.Center;
        Align = source.Align;
        AutoSize = source.AutoSize;
        BackgroundColor = source.BackgroundColor;
        ImageIndex.Assign(source.ImageIndex);
        BorderColor.Assign(panel.BorderColor);
        SexImageSetting.Assign(panel.SexImageSetting);
        SexImageSetting2.Assign(panel.SexImageSetting2);
        // Delphi Assign copies the two image-setting records only. The
        // current sex and active-setting selectors remain destination state.
    }

    internal void RecallAutoSize()
    {
        if (!AutoSize) return;
        IGameTexture? texture = SelectedTexture(CurrentSetting);
        if (texture is not null && (long)texture.Width * texture.Height > 4)
        {
            Width = texture.Width;
            Height = texture.Height;
        }
    }

    private SexImageSetting CurrentSetting => UseSetting2 ? SexImageSetting2 : SexImageSetting;

    private IGameTexture? SelectedTexture(SexImageSetting setting)
    {
        IGameImages? images = setting.Image;
        if (images is null) return null;
        int imageIndex = IsMale ? setting.Male : setting.Female;
        return imageIndex >= 0 ? images[imageIndex] : null;
    }
}
