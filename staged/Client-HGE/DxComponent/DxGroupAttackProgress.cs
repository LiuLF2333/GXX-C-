using System;
using System.Collections.Generic;
using System.Drawing;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>Progress fill direction from the original TDxGroupAttackProgress.</summary>
public enum GroupProgressAlignment { Bottom, Left, Right, Top }

/// <summary>Mutable callback values corresponding to the Delphi var parameters.</summary>
public sealed class GroupAttackProgressEventArgs : EventArgs
{
    public bool ShowGroupAttack { get; set; }
    public bool ShowContinueAttack { get; set; }
    public int Progress { get; set; }
    public bool ContinueFlash { get; set; }
}

/// <summary>Common configuration for the combined/group progress artwork.</summary>
public sealed class GroupAttackSetting
{
    private ImageType _imageType = ImageType.PrguseWil;
    private GetImageHandler? _onGetImage;
    private IGameImages? _image;

    public GroupAttackSetting()
    {
        Background = Progress = FlashStart = FlashEnd = -1;
        FlashInterval = 200;
    }

    public event EventHandler? Changed;
    public ImageType ImageType
    {
        get => _imageType;
        set
        {
            if (_imageType == value) return;
            _imageType = value;
            ResolveImage();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public IGameImages? Image { get => _image; set => _image = value; }
    public GetImageHandler? OnGetImage
    {
        get => _onGetImage;
        set { _onGetImage = value; ResolveImage(); Changed?.Invoke(this, EventArgs.Empty); }
    }

    public int Background { get; set; }
    public int Progress { get; set; }
    public int FlashStart { get; set; }
    public int FlashEnd { get; set; }
    public int FlashInterval { get; set; }
    public int BgOffsetX { get; set; }
    public int BgOffsetY { get; set; }
    public int PgOffsetX { get; set; }
    public int PgOffsetY { get; set; }
    public int ContinueOffsetX { get; set; }
    public int ContinueOffsetY { get; set; }

    public void Assign(GroupAttackSetting source)
    {
        ArgumentNullException.ThrowIfNull(source);
        OnGetImage = source.OnGetImage;
        _imageType = source._imageType;
        Background = source.Background;
        Progress = source.Progress;
        FlashStart = source.FlashStart;
        FlashEnd = source.FlashEnd;
        FlashInterval = source.FlashInterval;
        BgOffsetX = source.BgOffsetX;
        BgOffsetY = source.BgOffsetY;
        PgOffsetX = source.PgOffsetX;
        PgOffsetY = source.PgOffsetY;
        ContinueOffsetX = source.ContinueOffsetX;
        ContinueOffsetY = source.ContinueOffsetY;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void ResolveImage() => _onGetImage?.Invoke(this, _imageType, ref _image);
}

/// <summary>Configuration for the foreground combo/continue artwork.</summary>
public sealed class ContinueAttackSetting
{
    private ImageType _imageType = ImageType.PrguseWil;
    private GetImageHandler? _onGetImage;
    private IGameImages? _image;

    public ContinueAttackSetting()
    {
        Background = FlashStart = FlashEnd = -1;
        FlashInterval = 200;
    }

    public event EventHandler? Changed;
    public ImageType ImageType
    {
        get => _imageType;
        set
        {
            if (_imageType == value) return;
            _imageType = value;
            ResolveImage();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public IGameImages? Image { get => _image; set => _image = value; }
    public GetImageHandler? OnGetImage
    {
        get => _onGetImage;
        set { _onGetImage = value; ResolveImage(); Changed?.Invoke(this, EventArgs.Empty); }
    }

    public int Background { get; set; }
    public int FlashStart { get; set; }
    public int FlashEnd { get; set; }
    public int FlashInterval { get; set; }
    public int BgOffsetX { get; set; }
    public int BgOffsetY { get; set; }
    public int FlashOffsetX { get; set; }
    public int FlashOffsetY { get; set; }

    public void Assign(ContinueAttackSetting source)
    {
        ArgumentNullException.ThrowIfNull(source);
        OnGetImage = source.OnGetImage;
        _imageType = source._imageType;
        Background = source.Background;
        FlashStart = source.FlashStart;
        FlashEnd = source.FlashEnd;
        FlashInterval = source.FlashInterval;
        BgOffsetX = source.BgOffsetX;
        BgOffsetY = source.BgOffsetY;
        FlashOffsetX = source.FlashOffsetX;
        FlashOffsetY = source.FlashOffsetY;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void ResolveImage() => _onGetImage?.Invoke(this, _imageType, ref _image);
}

/// <summary>
/// C# rendering model for the original custom HGE control. It deliberately does not substitute
/// GDI+/WinForms: the host supplies texture lookup, clipped drawing, and control-paint callbacks.
/// </summary>
public sealed class DxGroupAttackProgress
{
    private readonly Func<uint> _tickCount;
    private uint _continueFlashTick;
    private int _continueFlashFrame;
    private uint _groupFlashTick;
    private int _groupFlashFrame;

    public DxGroupAttackProgress(Func<uint>? tickCount = null)
    {
        _tickCount = tickCount ?? (() => unchecked((uint)Environment.TickCount));
        ContinueSetting = new ContinueAttackSetting();
        GroupSetting = new GroupAttackSetting();
        ContinueAndGroupSetting = new GroupAttackSetting();
        ProgressAlignment = GroupProgressAlignment.Bottom;
        ShowContinueAttack = true;
        ShowGroupAttack = true;
        GroupAttackProgress = 100;
        Width = Height = 90;
        // The Delphi constructor samples GetTickCount independently for these fields.
        _continueFlashTick = _tickCount();
        _groupFlashTick = _tickCount();
    }

    public Rectangle VirtualRect { get; set; } = new(0, 0, 90, 90);
    public Rectangle VisibleRect { get; set; } = new(0, 0, 90, 90);
    public int Width { get; set; }
    public int Height { get; set; }
    public bool Visible { get; set; } = true;
    public bool Designing { get; set; }
    public int BorderColor { get; set; }
    public IGameCanvas? Canvas { get; set; }
    public ContinueAttackSetting ContinueSetting { get; }
    public GroupAttackSetting GroupSetting { get; }
    public GroupAttackSetting ContinueAndGroupSetting { get; }
    public GroupProgressAlignment ProgressAlignment { get; set; }
    public bool ShowContinueAttack { get; set; }
    public bool ShowGroupAttack { get; set; }
    public int GroupAttackProgress { get; set; }
    public event EventHandler<GroupAttackProgressEventArgs>? GetGroupAttackProgress;
    public event Action<DxGroupAttackProgress>? StartSubPaint;
    public event Action<DxGroupAttackProgress>? StopPaint;
    public IList<Action> ChildPainters { get; } = new List<Action>();

    /// <summary>Propagates the host's image resolver to all three settings.</summary>
    public GetImageHandler? OnGetImage
    {
        set
        {
            ContinueSetting.OnGetImage = value;
            GroupSetting.OnGetImage = value;
            ContinueAndGroupSetting.OnGetImage = value;
        }
    }

    public void Assign(DxGroupAttackProgress source)
    {
        ArgumentNullException.ThrowIfNull(source);
        VirtualRect = source.VirtualRect;
        VisibleRect = source.VisibleRect;
        Width = source.Width;
        Height = source.Height;
        Visible = source.Visible;
        BorderColor = source.BorderColor;
        ProgressAlignment = source.ProgressAlignment;
        ContinueSetting.Assign(source.ContinueSetting);
        GroupSetting.Assign(source.GroupSetting);
        ContinueAndGroupSetting.Assign(source.ContinueAndGroupSetting);
    }

    public bool IsInRealArea(int x, int y) => VisibleRect.Contains(x, y);

    public void Paint()
    {
        var visibleRect = VisibleRect;
        if (visibleRect.Bottom <= visibleRect.Top || visibleRect.Right <= visibleRect.Left) return;
        var virtualRect = VirtualRect;
        var showContinue = ShowContinueAttack;
        var showGroup = ShowGroupAttack;
        var progress = GroupAttackProgress;
        var continueFlash = true;
        var eventArgs = new GroupAttackProgressEventArgs
        {
            ShowGroupAttack = showGroup,
            ShowContinueAttack = showContinue,
            Progress = progress,
            ContinueFlash = continueFlash
        };
        GetGroupAttackProgress?.Invoke(this, eventArgs);
        showGroup = eventArgs.ShowGroupAttack;
        showContinue = eventArgs.ShowContinueAttack;
        progress = Math.Clamp(eventArgs.Progress, 0, 100);
        continueFlash = eventArgs.ContinueFlash;

        if (!showContinue && !showGroup) return;
        var continueOffsetX = 0;
        var continueOffsetY = 0;

        if (showContinue && showGroup)
        {
            var setting = ContinueAndGroupSetting;
            if (setting.Image is not null)
            {
                continueOffsetX = setting.ContinueOffsetX;
                continueOffsetY = setting.ContinueOffsetY;
                DrawImage(setting.Image, setting.Background, virtualRect.Left + setting.BgOffsetX,
                    virtualRect.Top + setting.BgOffsetY);
                DrawGroupProgress(setting, progress, virtualRect);
            }
        }
        else if (showGroup)
        {
            var setting = GroupSetting;
            continueOffsetX = setting.ContinueOffsetX;
            continueOffsetY = setting.ContinueOffsetY;
            if (setting.Image is not null)
            {
                DrawImage(setting.Image, setting.Background, virtualRect.Left + setting.BgOffsetX,
                    virtualRect.Top + setting.BgOffsetY);
                DrawGroupProgress(setting, progress, virtualRect);
            }
        }

        if (showContinue && ContinueSetting.Image is not null)
        {
            var setting = ContinueSetting;
            DrawImage(setting.Image, setting.Background,
                virtualRect.Left + setting.BgOffsetX + continueOffsetX,
                virtualRect.Top + setting.BgOffsetY + continueOffsetY);

            // Preserve the source's comparison against GroupSetting.FlashStart; it is observable
            // behavior in the Delphi unit even though comparing against this setting is likelier.
            if (continueFlash && setting.FlashStart >= 0 && setting.FlashEnd >= GroupSetting.FlashStart)
            {
                AdvanceFlash(ref _continueFlashFrame, ref _continueFlashTick,
                    setting.FlashStart, setting.FlashEnd, setting.FlashInterval);
                DrawImage(setting.Image, _continueFlashFrame,
                    virtualRect.Left + setting.FlashOffsetX + continueOffsetX,
                    virtualRect.Top + setting.FlashOffsetY + continueOffsetY);
            }
        }

        StartSubPaint?.Invoke(this);
        for (var i = ChildPainters.Count - 1; i >= 0 && Visible; i--) ChildPainters[i]();
        if (Visible) StopPaint?.Invoke(this);
        if (Designing) Canvas?.FrameRect(virtualRect, BorderColor);
    }

    private void DrawGroupProgress(GroupAttackSetting setting, int progress, Rectangle virtualRect)
    {
        if (progress == 100)
        {
            if (setting.FlashStart < 0 || setting.FlashEnd < setting.FlashStart) return;
            AdvanceFlash(ref _groupFlashFrame, ref _groupFlashTick,
                setting.FlashStart, setting.FlashEnd, setting.FlashInterval);
            DrawImage(setting.Image, _groupFlashFrame,
                virtualRect.Left + setting.PgOffsetX, virtualRect.Top + setting.PgOffsetY);
            return;
        }

        if (setting.Progress < 0 || setting.Image?[setting.Progress] is not { } texture) return;
        var source = texture.ClientRectangle;
        switch (ProgressAlignment)
        {
            case GroupProgressAlignment.Left:
            source.Width = Math.Max(Round(texture.Width / 100.0 * progress), 0);
                break;
            case GroupProgressAlignment.Right:
                var left = Math.Max(Round(texture.Width / 100.0 * (100 - progress)), 0);
                source = new Rectangle(left, source.Top, source.Right - left, source.Height);
                break;
            case GroupProgressAlignment.Top:
                source.Height = Math.Max(Round(texture.Height / 100.0 * progress), 0);
                break;
            default:
                var top = Math.Max(Round(texture.Height / 100.0 * (100 - progress)), 0);
                source = new Rectangle(source.Left, top, source.Width, source.Bottom - top);
                break;
        }
        Canvas?.Draw(virtualRect.Left + source.Left + setting.PgOffsetX,
            virtualRect.Top + source.Top + setting.PgOffsetY, source, texture, Canvas.BlendDefault);
    }

    private void DrawImage(IGameImages? images, int index, int x, int y)
    {
        if (index < 0 || images?[index] is not { } texture) return;
        Canvas?.Draw(x, y, texture, Canvas.BlendDefault);
    }

    private static int Round(double value) => checked((int)Math.Round(value, MidpointRounding.ToEven));

    private void AdvanceFlash(ref int frame, ref uint lastTick, int start, int end, int interval)
    {
        if (frame < start || frame > end) frame = start;
        // Delphi samples once for the elapsed-time condition and again when saving the
        // new timestamp. Keep those reads separate for tick-boundary parity.
        // Delphi compares the unsigned GetTickCount delta with the Integer
        // interval without clamping.  A negative interval is therefore
        // converted to an unsigned 32-bit value (and does not immediately
        // advance the frame); preserve that edge behavior here.
        if (unchecked(_tickCount() - lastTick) < unchecked((uint)interval)) return;
        lastTick = _tickCount();
        frame++;
        if (frame > end) frame = start;
    }
}
