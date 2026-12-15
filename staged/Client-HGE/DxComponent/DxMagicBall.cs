// C# migration of Client-HGE/DxComponent/DxMagicBall.pas.
// Rendering and resource lookup are injected because the original control depends on
// the HGE/DirectX canvas, VCL control base class, and GameImages resource cache.
using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent.MagicBall;

public enum MagicBallType { HpMp, Hp, Mp }
public enum MagicBallValueAlignment { Left, Right, Top, Bottom }

public readonly record struct BallRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
}

public interface IMagicBallCanvas
{
    void Draw(int x, int y, IGameTexture texture);
    void Draw(int x, int y, BallRect sourceRect, IGameTexture texture);
    void DrawBlend(int x, int y, BallRect sourceRect, IGameTexture texture);
}

public delegate void GetMagicBallImageHandler(object sender, ImageType type, ref IGameImages? images);
public delegate void GetHumAbilityHandler(object sender, ref byte job, ref uint level,
    ref uint hp, ref uint maxHp, ref uint mp, ref uint maxMp);
public delegate void MagicBallDrawAreaHandler(object sender, bool isHp, BallRect rect);

public sealed class MagicBallOverallSetting
{
    private readonly TDxMagicBall _owner;
    private GetMagicBallImageHandler? _onGetImage;
    private ImageType _imageType = ImageType.PrguseWil;
    private ImageType _effectImageType = ImageType.PrguseWil;
    private uint _effectLastTick;
    private int _effectCurrFrame;

    internal MagicBallOverallSetting(TDxMagicBall owner, Func<uint> tick)
    {
        _owner = owner;
        Tick = tick;
        EmptyHpMp = FullHpMp = EmptyHp = FullHp = Split = EffectHpMpStart = EffectHpStart = -1;
        EffectPlayInterval = 200;
        EffectLastTick = tick();
    }

    internal Func<uint> Tick { get; }
    internal uint EffectLastTick { get => _effectLastTick; set => _effectLastTick = value; }
    internal int EffectCurrFrame { get => _effectCurrFrame; set => _effectCurrFrame = value; }
    internal void AdvanceEffect(int frameCount, int interval)
    {
        var now = Tick();
        if (unchecked(now - _effectLastTick) >= (uint)interval) { _effectLastTick = now; _effectCurrFrame++; }
        if (_effectCurrFrame < 0 || _effectCurrFrame >= frameCount) _effectCurrFrame = 0;
    }
    public IGameImages? Image { get; private set; }
    public IGameImages? EffectImage { get; private set; }
    public Action<object>? OnChange { get; set; }
    public GetMagicBallImageHandler? OnGetImage
    {
        get => _onGetImage;
        set
        {
            _onGetImage = value;
            if (value is not null)
            {
                var image = Image;
                var effectImage = EffectImage;
                value(this, _imageType, ref image);
                value(this, _effectImageType, ref effectImage);
                Image = image;
                EffectImage = effectImage;
            }
            Changed();
        }
    }

    public ImageType ImageType { get => _imageType; set { if (_imageType != value) { _imageType = value; var image = Image; _onGetImage?.Invoke(this, value, ref image); Image = image; Changed(); } } }
    public int EmptyHpMp { get; set; }
    public int FullHpMp { get; set; }
    public int EmptyHp { get; set; }
    public int FullHp { get; set; }
    public int Split { get; set; }
    public int MiddleZoneWidth { get; set; }
    public bool OnlyViewHp { get; set; }
    public bool EffectDrawBlend { get; set; }
    public ImageType EffectImageType { get => _effectImageType; set { if (_effectImageType != value) { _effectImageType = value; var image = EffectImage; _onGetImage?.Invoke(this, value, ref image); EffectImage = image; Changed(); } } }
    public int EffectHpMpStart { get; set; }
    public int EffectHpStart { get; set; }
    public int EffectImageCount { get; set; }
    public int EffectPlayInterval { get; set; }

    public void Assign(MagicBallOverallSetting? source)
    {
        if (source is null) return;
        OnGetImage = source.OnGetImage;
        _imageType = source._imageType;
        EmptyHpMp = source.EmptyHpMp; FullHpMp = source.FullHpMp;
        EmptyHp = source.EmptyHp; FullHp = source.FullHp;
        Split = source.Split; MiddleZoneWidth = source.MiddleZoneWidth;
        OnlyViewHp = source.OnlyViewHp;
        Changed();
    }

    private void Changed() => OnChange?.Invoke(this);
}

public sealed class MagicBallAloneSetting
{
    private readonly TDxMagicBall _owner;
    private GetMagicBallImageHandler? _onGetImage;
    private ImageType _imageType = ImageType.PrguseWil;
    private ImageType _effectImageType = ImageType.PrguseWil;
    private uint _effectLastTick;
    private int _effectCurrFrame;

    internal MagicBallAloneSetting(TDxMagicBall owner, Func<uint> tick)
    {
        _owner = owner;
        Tick = tick;
        Empty = Full = EffectStart = -1;
        EffectPlayInterval = 200;
        EffectLastTick = tick();
    }

    internal Func<uint> Tick { get; }
    internal uint EffectLastTick { get => _effectLastTick; set => _effectLastTick = value; }
    internal int EffectCurrFrame { get => _effectCurrFrame; set => _effectCurrFrame = value; }
    internal void AdvanceEffect(int frameCount, int interval)
    {
        var now = Tick();
        if (unchecked(now - _effectLastTick) >= (uint)interval) { _effectLastTick = now; _effectCurrFrame++; }
        if (_effectCurrFrame < 0 || _effectCurrFrame >= frameCount) _effectCurrFrame = 0;
    }
    public IGameImages? Image { get; private set; }
    public IGameImages? EffectImage { get; private set; }
    public Action<object>? OnChange { get; set; }
    public GetMagicBallImageHandler? OnGetImage
    {
        get => _onGetImage;
        set
        {
            _onGetImage = value;
            if (value is not null)
            {
                var image = Image;
                var effectImage = EffectImage;
                value(this, _imageType, ref image);
                value(this, _effectImageType, ref effectImage);
                Image = image;
                EffectImage = effectImage;
            }
            Changed();
        }
    }
    public ImageType ImageType { get => _imageType; set { if (_imageType != value) { _imageType = value; var image = Image; _onGetImage?.Invoke(this, value, ref image); Image = image; Changed(); } } }
    public int Empty { get; set; }
    public int Full { get; set; }
    public bool EffectDrawBlend { get; set; }
    public ImageType EffectImageType { get => _effectImageType; set { if (_effectImageType != value) { _effectImageType = value; var image = EffectImage; _onGetImage?.Invoke(this, value, ref image); EffectImage = image; Changed(); } } }
    public int EffectStart { get; set; }
    public int EffectImageCount { get; set; }
    public int EffectPlayInterval { get; set; }

    public void Assign(MagicBallAloneSetting? source)
    {
        if (source is null) return;
        OnGetImage = source.OnGetImage;
        _imageType = source._imageType;
        Empty = source.Empty; Full = source.Full;
        Changed();
    }

    private void Changed() => OnChange?.Invoke(this);
}

/// <summary>
/// Renderer-independent port of TDxMagicBall. The host supplies the virtual control
/// rectangle, image-cache lookup, tick source, and HGE/DirectX canvas.
/// </summary>
public sealed class TDxMagicBall
{
    private readonly IMagicBallCanvas _canvas;
    private readonly Func<uint> _tick;
    private readonly Func<BallRect> _virtualRect;
    private GetMagicBallImageHandler? _onGetImage;

    public TDxMagicBall(IMagicBallCanvas canvas, Func<BallRect> virtualRect, Func<uint>? tick = null)
    {
        _canvas = canvas ?? throw new ArgumentNullException(nameof(canvas));
        _virtualRect = virtualRect ?? throw new ArgumentNullException(nameof(virtualRect));
        _tick = tick ?? (() => unchecked((uint)Environment.TickCount));
        OverallSetting = new MagicBallOverallSetting(this, _tick);
        AloneSetting = new MagicBallAloneSetting(this, _tick);
        OverallSetting.OnGetImage = _onGetImage;
        AloneSetting.OnGetImage = _onGetImage;
        Width = Height = 90;
    }

    public int Width { get; set; }
    public int Height { get; set; }
    public MagicBallType BallType { get; set; } = MagicBallType.HpMp;
    public MagicBallValueAlignment ValueAlignment { get; set; } = MagicBallValueAlignment.Bottom;
    public MagicBallOverallSetting OverallSetting { get; }
    public MagicBallAloneSetting AloneSetting { get; }
    public GetHumAbilityHandler? OnGetHumAbility { get; set; }
    public MagicBallDrawAreaHandler? OnAfterDrawMagicBallArea { get; set; }
    public MagicBallDrawAreaHandler? OnAfterDrawMagicBallEffectArea { get; set; }
    public Action<object>? OnStopPaint { get; set; }
    public GetMagicBallImageHandler? OnGetImage
    {
        get => _onGetImage;
        set
        {
            _onGetImage = value;
            OverallSetting.OnGetImage = value;
            AloneSetting.OnGetImage = value;
        }
    }

    public void Paint()
    {
        byte job = 0;
        uint level = OverallSetting.OnlyViewHp ? 20u : 30u;
        uint hp = 1500, maxHp = 2000, mp = 1700, maxMp = 2000;
        OnGetHumAbility?.Invoke(this, ref job, ref level, ref hp, ref maxHp, ref mp, ref maxMp);
        if (maxHp == 0 || maxMp == 0) return;

        var view = _virtualRect();
        switch (BallType)
        {
            case MagicBallType.HpMp: PaintOverall(view, job, level, hp, maxHp, mp, maxMp); break;
            case MagicBallType.Hp: PaintAlone(view, AloneSetting.Image, AloneSetting.Empty, AloneSetting.Full, true, hp, maxHp); PaintAloneEffect(view, true, hp, maxHp); break;
            case MagicBallType.Mp: PaintAlone(view, AloneSetting.Image, AloneSetting.Empty, AloneSetting.Full, false, mp, maxMp); PaintAloneEffect(view, false, mp, maxMp); break;
        }
        OnStopPaint?.Invoke(this);
    }

    // This control does not define a custom hit region in the Delphi implementation.
    public bool IsRealArea(int x, int y, bool inheritedResult = true) => inheritedResult;

    private void PaintOverall(BallRect view, byte job, uint level, uint hp, uint maxHp, uint mp, uint maxMp)
    {
        var cfg = OverallSetting;
        var images = cfg.Image;
        bool hpOnly = job == 0 && level < 28;
        if (images is not null)
        {
            if (hpOnly)
            {
                DrawEmpty(images, cfg.EmptyHp, view);
                DrawSingleBar(images, cfg.FullHp, view, hp, maxHp, true);
            }
            else
            {
                DrawEmpty(images, cfg.EmptyHpMp, view);
                var texture = Get(images, cfg.FullHpMp);
                if (texture is not null)
                {
                    var hpRect = GetCombinedHalfRect(texture, true);
                    hpRect = SetFill(hpRect, ValueAlignment, texture.Width, texture.Height / 2,
                        hp, maxHp, true, false);
                    Draw(view, texture, hpRect);
                    NotifyArea(OnAfterDrawMagicBallArea, true, view, texture, hpRect);

                    var mpRect = ToBallRect(texture.ClientRectangle);
                    if (ValueAlignment is MagicBallValueAlignment.Left or MagicBallValueAlignment.Right)
                        mpRect = mpRect with { Top = texture.Height / 2 + cfg.MiddleZoneWidth / 2 };
                    else
                        mpRect = mpRect with { Left = texture.Width / 2 + cfg.MiddleZoneWidth / 2 };
                    // Preserve the legacy right-alignment numerator (MaxHP - MP).
                    mpRect = SetFill(mpRect, ValueAlignment, texture.Width / 2, texture.Height,
                        mp, maxMp, false, true, maxHp);
                    Draw(view, texture, mpRect);
                    NotifyArea(OnAfterDrawMagicBallArea, false, view, texture, mpRect);
                }
            }
        }

        images = cfg.EffectImage;
        if (images is not null && cfg.EffectImageCount > 0 && cfg.EffectPlayInterval > 0)
        {
            cfg.AdvanceEffect(cfg.EffectImageCount, cfg.EffectPlayInterval);
            if (hpOnly)
            {
                if (cfg.EffectHpStart >= 0)
                {
                    var texture = Get(images, cfg.EffectHpStart + cfg.EffectCurrFrame);
                    if (texture is not null)
                    {
                        var rect = SetFill(ToBallRect(texture.ClientRectangle), ValueAlignment, texture.Width, texture.Height,
                            hp, maxHp, true, false);
                        DrawEffect(texture, rect, cfg.EffectDrawBlend, view, false);
                        NotifyArea(OnAfterDrawMagicBallEffectArea, true, view, texture, rect);
                    }
                }
            }
            else if (cfg.EffectHpMpStart >= 0)
            {
                var texture = Get(images, cfg.EffectHpMpStart + cfg.EffectCurrFrame);
                if (texture is not null)
                {
                    var hpRect = GetCombinedHalfRect(texture, true);
                    hpRect = SetFill(hpRect, ValueAlignment, texture.Width, texture.Height / 2,
                        hp, maxHp, true, false);
                    DrawEffect(texture, hpRect, cfg.EffectDrawBlend, view, true);
                    NotifyArea(OnAfterDrawMagicBallEffectArea, true, view, texture, hpRect);

                    var mpRect = ToBallRect(texture.ClientRectangle);
                    if (ValueAlignment is MagicBallValueAlignment.Left or MagicBallValueAlignment.Right)
                        mpRect = mpRect with { Top = texture.Height / 2 + cfg.MiddleZoneWidth / 2 };
                    else
                        mpRect = mpRect with { Left = texture.Width / 2 + cfg.MiddleZoneWidth / 2 };
                    mpRect = SetFill(mpRect, ValueAlignment, texture.Width / 2, texture.Height,
                        mp, maxMp, false, true, maxHp);
                    DrawEffect(texture, mpRect, cfg.EffectDrawBlend, view, true);
                    NotifyArea(OnAfterDrawMagicBallEffectArea, false, view, texture, mpRect);
                }
            }
        }

        // The divider is painted last, after both the bar and its animated overlays.
        images = cfg.Image;
        if (!hpOnly && images is not null && cfg.Split >= 0)
        {
            var texture = Get(images, cfg.Split);
            if (texture is not null)
                _canvas.Draw(view.Left + (Width - texture.Width) / 2,
                    view.Top + (Height - texture.Height) / 2, texture);
        }
    }

    private void PaintAlone(BallRect view, IGameImages? images, int emptyIndex, int fullIndex,
        bool isHp, uint value, uint maximum)
    {
        if (images is null) return;
        DrawEmpty(images, emptyIndex, view);
        var texture = Get(images, fullIndex);
        if (texture is null) return;
        var rect = SetFill(ToBallRect(texture.ClientRectangle), ValueAlignment, texture.Width, texture.Height,
            value, maximum, isHp, false);
        Draw(view, texture, rect);
        NotifyArea(OnAfterDrawMagicBallArea, isHp, view, texture, rect);
    }

    private void PaintAloneEffect(BallRect view, bool isHp, uint value, uint maximum)
    {
        var cfg = AloneSetting;
        var images = cfg.EffectImage;
        if (images is null || cfg.EffectImageCount <= 0 || cfg.EffectPlayInterval <= 0) return;
        cfg.AdvanceEffect(cfg.EffectImageCount, cfg.EffectPlayInterval);
        if (cfg.EffectStart < 0) return;
        var texture = Get(images, cfg.EffectStart + cfg.EffectCurrFrame);
        if (texture is null) return;
        var rect = SetFill(ToBallRect(texture.ClientRectangle), ValueAlignment, texture.Width, texture.Height,
            value, maximum, isHp, false);
        DrawEffect(texture, rect, cfg.EffectDrawBlend, view, false);
        NotifyArea(OnAfterDrawMagicBallEffectArea, isHp, view, texture, rect);
    }

    private void DrawEmpty(IGameImages images, int index, BallRect view)
    {
        if (index < 0) return;
        var texture = Get(images, index);
        if (texture is not null)
            _canvas.Draw(view.Left + (Width - texture.Width) / 2,
                view.Top + (Height - texture.Height) / 2, texture);
    }

    private void DrawSingleBar(IGameImages images, int index, BallRect view, uint value, uint maximum, bool isHp)
    {
        var texture = Get(images, index);
        if (texture is null) return;
        var rect = SetFill(ToBallRect(texture.ClientRectangle), ValueAlignment, texture.Width, texture.Height,
            value, maximum, isHp, false);
        Draw(view, texture, rect);
        NotifyArea(OnAfterDrawMagicBallArea, isHp, view, texture, rect);
    }

    private BallRect GetCombinedHalfRect(IGameTexture texture, bool hp)
    {
        var rect = ToBallRect(texture.ClientRectangle);
        int nWidth, nHeight;
        if (ValueAlignment is MagicBallValueAlignment.Left or MagicBallValueAlignment.Right)
        {
            nWidth = texture.Width;
            nHeight = texture.Height / 2;
            if (hp) rect = rect with { Bottom = nHeight - OverallSetting.MiddleZoneWidth / 2 };
        }
        else
        {
            nWidth = texture.Width / 2;
            nHeight = texture.Height;
            if (hp) rect = rect with { Right = nWidth - OverallSetting.MiddleZoneWidth / 2 };
        }
        return rect;
    }

    private BallRect SetFill(BallRect rect, MagicBallValueAlignment alignment, int width, int height,
        uint value, uint maximum, bool isHp, bool combinedMp, uint rightMaxHp = 0)
    {
        // Delphi's Round uses banker's rounding; Math.Round(ToEven) matches it.
        // Delphi uses the raw current value for Left/Top, so over-max values may
        // produce a fill longer than the image. Right/Bottom clamp the remaining
        // amount separately below.
        int part = (int)Math.Max(Math.Round((double)(alignment is MagicBallValueAlignment.Left or MagicBallValueAlignment.Right ? width : height)
            * value / maximum, MidpointRounding.ToEven), 0);
        switch (alignment)
        {
            case MagicBallValueAlignment.Left:
                rect = rect with { Right = combinedMp ? rect.Left + part : part };
                break;
            case MagicBallValueAlignment.Right:
                // The source uses MaxHP here for the combined MP bar, even though the
                // scale denominator remains MaxMP. Preserve this observed behavior.
                uint remaining = combinedMp ? (rightMaxHp > value ? rightMaxHp - value : 0) : (maximum > value ? maximum - value : 0);
                int offset = (int)Math.Max(Math.Round((double)width * remaining / maximum, MidpointRounding.ToEven), 0);
                rect = rect with { Left = combinedMp ? rect.Left + offset : offset };
                break;
            case MagicBallValueAlignment.Top:
                rect = rect with { Bottom = combinedMp ? rect.Top + part : part };
                break;
            default:
                uint remainingBottom = maximum > value ? maximum - value : 0;
                int yOffset = (int)Math.Max(Math.Round((double)height * remainingBottom / maximum, MidpointRounding.ToEven), 0);
                rect = rect with { Top = combinedMp ? rect.Top + yOffset : yOffset };
                break;
        }
        return rect;
    }

    private void Draw(BallRect view, IGameTexture texture, BallRect sourceRect)
    {
        int x = view.Left + (Width - texture.Width) / 2 + sourceRect.Left;
        int y = view.Top + (Height - texture.Height) / 2 + sourceRect.Top;
        _canvas.Draw(x, y, sourceRect, texture);
    }

    private void DrawEffect(IGameTexture texture, BallRect sourceRect, bool blend,
        BallRect view, bool combined)
    {
        int x = view.Left + (Width - texture.Width) / 2 + sourceRect.Left;
        // Retain the legacy combined effect y-origin calculation, which subtracts the
        // texture width instead of its height in the Delphi source.
        int y = view.Top + (Height - (combined ? texture.Width : texture.Height)) / 2 + sourceRect.Top;
        if (blend) _canvas.DrawBlend(x, y, sourceRect, texture);
        else _canvas.Draw(x, y, sourceRect, texture);
    }

    private void NotifyArea(MagicBallDrawAreaHandler? handler, bool isHp, BallRect view,
        IGameTexture texture, BallRect sourceRect)
    {
        if (handler is null) return;
        int originX = view.Left + (Width - texture.Width) / 2;
        int originY = view.Top + (Height - texture.Height) / 2;
        handler(this, isHp, new BallRect(originX + sourceRect.Left, originY + sourceRect.Top,
            originX + sourceRect.Right, originY + sourceRect.Bottom));
    }

    private static IGameTexture? Get(IGameImages images, int index) => images.GetImage(index);

    private static BallRect ToBallRect(Rectangle rectangle) =>
        new(rectangle.Left, rectangle.Top, rectangle.Right, rectangle.Bottom);
}
