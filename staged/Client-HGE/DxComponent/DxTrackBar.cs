using System;
using System.Drawing;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

public enum TrackBarMouseButton { Left, Right, Middle, Other }

public interface ITrackBarImages
{
    IGameTexture? GetImage(int index, bool grayscale);
}

public delegate ITrackBarImages? TrackBarImageResolver(object sender, ImageType imageType);

/// <summary>Image faces used by the track background or thumb, matching TDxImageIndex.</summary>
public sealed class TrackBarImageIndex
{
    private readonly Action _changed;
    private ImageType _imageType = ImageType.PrguseWil;
    private TrackBarImageResolver? _onGetImage;
    private ITrackBarImages? _image;
    private int _up = -1, _down = -1;

    internal TrackBarImageIndex(Action changed) => _changed = changed;

    public ImageType ImageType
    {
        get => _imageType;
        set { if (_imageType == value) return; _imageType = value; Resolve(); _changed(); }
    }
    public ITrackBarImages? Image { get => _image; set { if (ReferenceEquals(_image, value)) return; _image = value; _changed(); } }
    public int Up { get => _up; set { if (_up == value) return; _up = value; _changed(); } }
    public int Down { get => _down; set { if (_down == value) return; _down = value; _changed(); } }
    public TrackBarImageResolver? OnGetImage
    {
        get => _onGetImage;
        set { _onGetImage = value; Resolve(); _changed(); }
    }

    public void Assign(TrackBarImageIndex source)
    {
        ArgumentNullException.ThrowIfNull(source);
        _imageType = source._imageType;
        _image = source._image;
        _up = source._up;
        _down = source._down;
        _onGetImage = source._onGetImage;
        Resolve();
        _changed();
    }

    private void Resolve() { if (_onGetImage is not null) Image = _onGetImage(this, _imageType); }
}

/// <summary>
/// Rendering and parent TDxControl callbacks. A renderer must preserve the source HGE
/// clipping rules: the track image is clipped to the visible control, and the filled image
/// additionally clips at its progress edge.
/// </summary>
public interface IDxTrackBarHost
{
    Rectangle VirtualRect { get; }
    Rectangle VisibleRect { get; }
    int Width { get; set; }
    int Height { get; set; }
    bool Enabled { get; }
    bool Designing { get; }
    int BorderColorUp { get; }
    int BlendMode { get; }
    Action<TDxTrackBar>? OnStartPaint { get; }
    Action<TDxTrackBar>? OnPaint { get; }
    void BasePaint();
    void DrawDesignFrame(Rectangle virtualRect, Rectangle visibleRect, int color);
    void DrawClippedImage(Rectangle destination, Rectangle virtualRect, Rectangle clipRect,
        IGameTexture texture, int blendMode);
    void DrawImage(int x, int y, IGameTexture texture, int blendMode);
    void BaseMouseDown(TrackBarMouseButton button, int shift, int x, int y);
    void BaseMouseMove(int shift, int x, int y);
    void BaseMouseUp(TrackBarMouseButton button, int shift, int x, int y);
    void BaseDoMouseUp();
}

/// <summary>
/// Behavior port of Client-HGE/DxComponent/DXTrackBar.pas. Host callbacks, image lookup,
/// and HGE drawing are adapters; value mapping and interaction state are implemented here.
/// </summary>
public sealed class TDxTrackBar
{
    private readonly IDxTrackBarHost _host;
    private int _min, _max, _position;
    private bool _isHotSlider, _isDownSlider;

    public TDxTrackBar(IDxTrackBarHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        AutoSize = true;
        _host.Width = 100;
        _host.Height = 20;
        _min = 0;
        _max = 10;
        SliderIndex = new TrackBarImageIndex(ImageChanged);
        ImageIndex = new TrackBarImageIndex(ImageChanged);
    }

    public bool AutoSize { get; set; }
    public int Width { get => _host.Width; set => _host.Width = value; }
    public int Height { get => _host.Height; set => _host.Height = value; }
    public TrackBarImageIndex SliderIndex { get; }
    public TrackBarImageIndex ImageIndex { get; }
    public bool IsHotSlider => _isHotSlider;
    public bool IsDownSlider => _isDownSlider;
    public bool CanMove => !_isDownSlider;

    public event Action<TDxTrackBar>? OnChanggingPosition;
    public event Action<TDxTrackBar>? OnChangedPosition;

    public int Min
    {
        get => _min;
        set
        {
            if (_min == value) return;
            _min = value;
            if (_position < _min) _position = _min;
        }
    }

    public int Max
    {
        get => _max;
        set
        {
            if (_max == value) return;
            _max = value;
            if (_position > _max) _position = _max;
        }
    }

    public int Position
    {
        get => _position;
        set
        {
            // The Delphi setter computes a clamped local V, compares FPosition with V,
            // but stores Value. Preserve that observable quirk exactly.
            int clamped = value < _min ? _min : value > _max ? _max : value;
            if (_position != clamped) _position = value;
        }
    }

    public void SetOnGetImage(TrackBarImageResolver? resolver)
    {
        SliderIndex.OnGetImage = resolver;
        ImageIndex.OnGetImage = resolver;
    }

    public void Paint()
    {
        Rectangle visible = _host.VisibleRect;
        if (visible.Bottom <= visible.Top || visible.Right <= visible.Left) return;
        Rectangle virtualRect = _host.VirtualRect;
        _host.BasePaint();
        if (_host.Designing) _host.DrawDesignFrame(virtualRect, visible, _host.BorderColorUp);
        _host.OnStartPaint?.Invoke(this);

        if (_host.OnPaint is not null)
        {
            _host.OnPaint(this);
            return;
        }

        IGameTexture? slider = GetFace(SliderIndex, SliderIndex.Up);
        IGameTexture? tick = GetFace(ImageIndex, ImageIndex.Up);
        if (tick is not null)
            _host.DrawClippedImage(virtualRect, virtualRect, visible, tick, _host.BlendMode);

        IGameTexture? filledTick = GetFace(ImageIndex, ImageIndex.Down);
        if (filledTick is not null && HasPositiveRange(out int fillRange))
        {
            int width = virtualRect.Right - virtualRect.Left;
            float step = width / (float)fillRange;
            int positionOffset = unchecked(_position - _min);
            int x = RoundToEven(step * positionOffset);
            Rectangle fillClip = Rectangle.FromLTRB(visible.Left, visible.Top, visible.Left + x, visible.Bottom);
            _host.DrawClippedImage(virtualRect, virtualRect, fillClip, filledTick, _host.BlendMode);
        }

        if (slider is not null)
        {
            int travelWidth = virtualRect.Right - virtualRect.Left - slider.Width;
            if (HasPositiveRange(out int range))
            {
                float step = travelWidth / (float)range;
                int positionOffset = unchecked(_position - _min);
                int x = RoundToEven(step * positionOffset);
                int y = (virtualRect.Height - slider.Height) / 2;
                _host.DrawImage(virtualRect.Left + x, virtualRect.Top + y, slider, _host.BlendMode);
            }
        }
    }

    public void MouseDown(TrackBarMouseButton button, int shift, int x, int y)
    {
        _host.BaseMouseDown(button, shift, x, y);
        _isDownSlider = _isHotSlider;
    }

    public void MouseMove(int shift, int x, int y)
    {
        if (!_isDownSlider) _host.BaseMouseMove(shift, x, y);

        if (SliderIndex.Image is not null)
        {
            Rectangle visible = _host.VisibleRect;
            if (visible.Bottom <= visible.Top || visible.Right <= visible.Left)
                return;
            Rectangle track = _host.VirtualRect;
            IGameTexture? slider = GetFace(SliderIndex, SliderIndex.Up);
            if (slider is not null && HasPositiveRange(out int range))
            {
                int travelWidth = track.Right - track.Left - slider.Width;
                float step = (float)travelWidth / range;
                if (_isDownSlider)
                {
                    int relativeX = unchecked(x - track.Left);
                    int newPosition = unchecked(RoundToEven(relativeX / step) + _min);
                    if (newPosition < _min) newPosition = _min;
                    else if (newPosition > _max) newPosition = _max;
                    _position = newPosition;
                    OnChanggingPosition?.Invoke(this);
                }
                else
                {
                    int sliderX = RoundToEven(step * unchecked(_position - _min));
                    int sliderY = (track.Height - slider.Height) / 2;
                    Rectangle thumb = new(track.Left + sliderX, track.Top + sliderY, slider.Width, slider.Height);
                    _isHotSlider = thumb.Contains(x, y);
                    return;
                }
            }
        }

        _isHotSlider = false;
    }

    public void MouseUp(TrackBarMouseButton button, int shift, int x, int y)
    {
        _host.BaseMouseUp(button, shift, x, y);
        _isDownSlider = false;
        OnChangedPosition?.Invoke(this);
    }

    /// <summary>Matches the control's deactivation/capture-loss callback boundary.</summary>
    public void DoMouseUp()
    {
        _host.BaseDoMouseUp();
        _isDownSlider = false;
        OnChangedPosition?.Invoke(this);
    }

    private IGameTexture? GetFace(TrackBarImageIndex index, int face)
    {
        if (index.Image is null || face < 0) return null;
        return index.Image.GetImage(face, grayscale: !_host.Enabled);
    }

    private static int RoundToEven(float value) => unchecked((int)MathF.Round(value, MidpointRounding.ToEven));
    private bool HasPositiveRange(out int range)
    {
        range = unchecked(_max - _min);
        return range > 0;
    }

    private void ImageChanged()
    {
        // The Delphi persistent image index notifies its owner, but TDxTrackBar does not
        // expose a public change event; image resolution remains host-driven.
    }
}
