// C# port of Client-HGE/DxComponent/DxMainBottomForm.pas.
// The source unit depends on the project's Delphi DirectX renderer and texture cache.
// IGameCanvas and IGameImages are the explicit adapter boundary for those systems.
using System;
using System.Collections.Generic;
using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent.MainBottomForm;

public enum ImageHorizontalAlignment { Left, Center, Right }
public enum ImageVerticalAlignment { Top, Center, Bottom }
public delegate IGameImages? ImageResolver(object sender, ImageType imageType);

/// <summary>Small engine-neutral base for the geometry and child-paint contract used by this control.</summary>
public class DxControlBase
{
    private readonly List<DxControlBase> _controls = new();
    public int Left { get; set; }
    public int Top { get; set; }
    public int Width { get; set; } = 800;
    public int Height { get; set; } = 260;
    public bool Visible { get; set; } = true;
    public bool Designing { get; set; }
    public Color BorderColor { get; set; } = Color.White;
    public Point LastMousePosition { get; set; }
    public Rectangle VirtualRect => new(Left, Top, Width, Height);
    public virtual Rectangle VisibleRect => VirtualRect;
    public IReadOnlyList<DxControlBase> Controls => _controls;
    public event EventHandler? StartPaint;
    public event EventHandler? StartSubPaint;
    public event EventHandler? StopPaint;
    public event EventHandler? Start;
    public event EventHandler? Stop;
    public ImageResolver? OnGetImage { get; set; }

    public void AddControl(DxControlBase control) => _controls.Add(control);
    protected void RaiseStartPaint() => StartPaint?.Invoke(this, EventArgs.Empty);
    protected void RaiseStartSubPaint() => StartSubPaint?.Invoke(this, EventArgs.Empty);
    protected void RaiseStopPaint() => StopPaint?.Invoke(this, EventArgs.Empty);
    protected void RaiseStart() => Start?.Invoke(this, EventArgs.Empty);
    protected void RaiseStop() => Stop?.Invoke(this, EventArgs.Empty);
    public virtual void Paint() { }
    public virtual void MouseDown(int x, int y) => LastMousePosition = new Point(x, y);
    public virtual void MouseMove(int x, int y) => LastMousePosition = new Point(x, y);
    public virtual void MouseUp(int x, int y) => LastMousePosition = new Point(x, y);
    protected virtual bool IsRealArea(int x, int y) => true;
    public bool HitTest(int x, int y) => IsRealArea(x, y);
}

public sealed class MainBottomAnimation
{
    private readonly DxMainBottomForm _owner;
    private uint _lastFrameTick;
    private int _currentFrame;
    private int _currentCount;
    private ImageType _imageType = ImageType.PrguseWil;
    private ImageResolver? _onGetImage;
    private bool _draw;

    internal MainBottomAnimation(DxMainBottomForm owner) => _owner = owner;
    public event EventHandler? Changed;
    public IGameImages? Image { get; private set; }
    public int AnimationIndex { get; internal set; }
    public int StartIndex { get; set; } = -1;
    public int EndIndex { get; set; } = -1;
    public int FrameTime { get; set; } = 200;
    public int PlayCount { get; set; }
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }
    public bool UseImageOffset { get; set; } = true;
    public bool OutsideAreaDraw { get; set; }
    public bool Draw
    {
        get => _draw;
        set { if (_draw == value) return; _draw = value; ResetPlayback(); }
    }
    public bool BlendDraw { get; set; }
    public bool DrawBeforeDef { get; set; }
    public ImageHorizontalAlignment HorizontalAlignment { get; set; }
    public ImageVerticalAlignment VerticalAlignment { get; set; }
    public bool AdjustYByHeight { get; set; }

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

    public ImageResolver? OnGetImage
    {
        get => _onGetImage;
        set { _onGetImage = value; ResolveImage(); Changed?.Invoke(this, EventArgs.Empty); }
    }

    public void Assign(MainBottomAnimation source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Match the Delphi Assign order: OnGetImage is assigned through its setter
        // (and resolves with the destination's current ImageType), then ImageType
        // resolves again only when it changes. Delphi does not copy FImage directly.
        OnGetImage = source.OnGetImage;
        ImageType = source.ImageType;
        StartIndex = source.StartIndex; EndIndex = source.EndIndex;
        FrameTime = source.FrameTime; PlayCount = source.PlayCount;
        OffsetX = source.OffsetX; OffsetY = source.OffsetY;
        UseImageOffset = source.UseImageOffset; OutsideAreaDraw = source.OutsideAreaDraw;
        BlendDraw = source.BlendDraw; DrawBeforeDef = source.DrawBeforeDef; _draw = source._draw;
        _currentFrame = source._currentFrame; _lastFrameTick = source._lastFrameTick;
        _currentCount = source._currentCount;
        HorizontalAlignment = source.HorizontalAlignment; VerticalAlignment = source.VerticalAlignment;
        AdjustYByHeight = source.AdjustYByHeight;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    internal void ResetPlayback()
    {
        _currentFrame = StartIndex;
        _lastFrameTick = TickCount;
        _currentCount = 0;
    }

    private static uint TickCount => unchecked((uint)Environment.TickCount);
    private void ResolveImage()
    {
        // Delphi leaves the previously assigned FImage intact when no resolver
        // is installed; a null callback is not a request to clear it.
        if (_onGetImage is not null)
            Image = _onGetImage(this, _imageType);
    }

    internal void Paint()
    {
        if (!Draw || Image is null || StartIndex < 0 || EndIndex < StartIndex) return;
        if (PlayCount > 0 && _currentCount >= PlayCount) return;
        if (_currentFrame < StartIndex || _currentFrame > EndIndex) _currentFrame = StartIndex;
        uint now = TickCount;
        if (unchecked(now - _lastFrameTick) >= unchecked((uint)FrameTime))
        {
            _currentFrame++;
            if (_currentFrame > EndIndex)
            {
                _currentFrame = StartIndex;
                if (PlayCount > 0) _currentCount++;
            }
            _lastFrameTick = now;
        }

        Image.GetCachedImageSize(StartIndex, out Size imageSize, out _);
        IGameTexture? texture = Image.GetCachedImage(_currentFrame, out int imageX, out int imageY);
        if (texture is null) return;
        Rectangle parent = _owner.VirtualRect;
        int x = parent.Left + OffsetX + (UseImageOffset ? imageX : 0);
        int y = parent.Top + OffsetY + (UseImageOffset ? imageY : 0);
        if (HorizontalAlignment == ImageHorizontalAlignment.Right) x += parent.Width - imageSize.Width;
        else if (HorizontalAlignment == ImageHorizontalAlignment.Center) x += (parent.Width - imageSize.Width) / 2;
        if (VerticalAlignment == ImageVerticalAlignment.Bottom) y += parent.Height - imageSize.Height;
        else if (VerticalAlignment == ImageVerticalAlignment.Center) y += (parent.Height - imageSize.Height) / 2;
        if (AdjustYByHeight && _owner.CenterSetting.AutoStretchSize)
            y -= _owner.CenterSetting.StretchImage.Height - _owner.SavedCenterHeight;

        ImageBlendMode blend = BlendDraw ? ImageBlendMode.SourceAlphaColor : ImageBlendMode.Opaque;
        if (OutsideAreaDraw)
        {
            _owner.Canvas.Draw(x, y, texture, blend);
            return;
        }

        Rectangle destination = new(x, y, texture.Width, texture.Height);
        Rectangle clip = Rectangle.Intersect(destination, parent);
        if (clip.Width <= 0 || clip.Height <= 0) return;
        Rectangle src = texture.ClientRect;
        src.X += clip.X - destination.X; src.Y += clip.Y - destination.Y;
        src.Width = clip.Width; src.Height = clip.Height;
        _owner.Canvas.Draw(clip.X, clip.Y, src, texture, blend);
    }
}

public sealed class MainBottomImage
{
    private ImageType _imageType = ImageType.PrguseWil;
    private ImageResolver? _onGetImage;
    private IGameImages? _image;
    private int _index = -1;
    public event EventHandler? Changed;
    // Delphi exposes Image as a read/write property.  Keep the setter public so
    // hosts that already resolved a texture library can assign it directly;
    // the setter also raises the same change notification as SetImage.
    public IGameImages? Image
    {
        get => _image;
        set
        {
            if (ReferenceEquals(_image, value)) return;
            _image = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
    public int Index
    {
        get => _index;
        set { if (_index == value) return; _index = value; Changed?.Invoke(this, EventArgs.Empty); }
    }
    public ImageType ImageType
    {
        get => _imageType;
        set { if (_imageType == value) return; _imageType = value; Resolve(); Changed?.Invoke(this, EventArgs.Empty); }
    }
    public ImageResolver? OnGetImage
    {
        get => _onGetImage;
        set { _onGetImage = value; Resolve(); Changed?.Invoke(this, EventArgs.Empty); }
    }
    public void Assign(MainBottomImage source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Delphi copies Image first, then routes resolver/type/index through their
        // setters; the resolver may replace that copied image.
        Image = source.Image;
        OnGetImage = source.OnGetImage;
        ImageType = source.ImageType;
        Index = source.Index;
        Changed?.Invoke(this, EventArgs.Empty);
    }
    private void Resolve()
    {
        if (_onGetImage is not null)
            Image = _onGetImage(this, _imageType);
    }
    internal IGameTexture? Texture => Image is not null && Index >= 0 ? Image[Index] : null;
}

public sealed class MainBottomStretchImage
{
    private readonly DxMainBottomForm _owner;
    private ImageType _imageType = ImageType.PrguseWil;
    private ImageResolver? _onGetImage;
    internal MainBottomStretchImage(DxMainBottomForm owner) => _owner = owner;
    public event EventHandler? Changed;
    public IGameImages? Image { get; private set; }
    private int _upLeft = -1, _up = -1, _upRight = -1, _left = -1, _right = -1, _downLeft = -1, _down = -1, _downRight = -1;
    private Color _fillCenterColor = Color.White;
    private byte _fillCenterAlpha;
    private int _fillCenterExpandHorz, _fillCenterExpandVert;
    private int _height = 160, _maxHeight = 180, _minHeight;
    public int UpLeft { get => _upLeft; set => Set(ref _upLeft, value); }
    public int Up { get => _up; set => Set(ref _up, value); }
    public int UpRight { get => _upRight; set => Set(ref _upRight, value); }
    public int Left { get => _left; set => Set(ref _left, value); }
    public int Right { get => _right; set => Set(ref _right, value); }
    public int DownLeft { get => _downLeft; set => Set(ref _downLeft, value); }
    public int Down { get => _down; set => Set(ref _down, value); }
    public int DownRight { get => _downRight; set => Set(ref _downRight, value); }
    public Color FillCenterColor { get => _fillCenterColor; set { if (_fillCenterColor == value) return; _fillCenterColor=value; Changed?.Invoke(this,EventArgs.Empty); } }
    public byte FillCenterAlpha { get => _fillCenterAlpha; set { if (_fillCenterAlpha == value) return; _fillCenterAlpha=value; Changed?.Invoke(this,EventArgs.Empty); } }
    public int FillCenterExpandHorz { get => _fillCenterExpandHorz; set => _fillCenterExpandHorz=value; }
    public int FillCenterExpandVert { get => _fillCenterExpandVert; set => _fillCenterExpandVert=value; }
    public int Height { get => _height; set => SetHeight(value); }
    public int MaxHeight
    {
        get => _maxHeight;
        set { if (_maxHeight == value) return; _maxHeight=value; if (_maxHeight < Height) _height=_maxHeight; if (_maxHeight < MinHeight) _minHeight=_maxHeight; }
    }
    public int MinHeight
    {
        get => _minHeight;
        set { if (_minHeight == value) return; _minHeight=value; if (Height < _minHeight) _height=_minHeight; if (MaxHeight < _minHeight) _maxHeight=_minHeight; }
    }
    public int DragHeightOffsetY { get; set; }
    public int DragHeightSize { get; set; }
    public ImageType ImageType
    {
        get => _imageType;
        set { if (_imageType == value) return; _imageType = value; Resolve(); Changed?.Invoke(this, EventArgs.Empty); }
    }
    public ImageResolver? OnGetImage
    {
        get => _onGetImage;
        set { _onGetImage = value; Resolve(); Changed?.Invoke(this, EventArgs.Empty); }
    }

    public void SetHeight(int value)
    {
        bool canChange = true;
        _owner.QueryCenterHeightChange(ref canChange);
        if (!canChange) return;
        value = Math.Clamp(value, MinHeight, MaxHeight);
        if (Height == value) return;
        _height = value;
        if (_owner.Height < _height) _owner.Height = _height;
        _owner.NotifyCenterHeightChanged();
    }
    public void Assign(MainBottomStretchImage source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Match the Delphi setter order and callback side effects. Unlike
        // TDxMainBottomImage.Assign, the source does not directly copy FImage.
        OnGetImage = source.OnGetImage;
        ImageType = source.ImageType;
        _upLeft=source._upLeft; _up=source._up; _upRight=source._upRight; _left=source._left;
        _right=source._right; _downLeft=source._downLeft; _down=source._down; _downRight=source._downRight;
        _fillCenterAlpha=source._fillCenterAlpha; _fillCenterColor=source._fillCenterColor;
        // The Delphi Assign implementation deliberately copies only these fields.
        Changed?.Invoke(this, EventArgs.Empty);
    }
    private void Set(ref int field, int value)
    {
        if (field == value) return;
        field=value;
        Changed?.Invoke(this,EventArgs.Empty);
    }
    private void Resolve()
    {
        if (_onGetImage is not null)
            Image = _onGetImage(this, _imageType);
    }
    internal IGameTexture? At(int index) => Image is not null && index >= 0 ? Image[index] : null;
}

public sealed class MainBottomCenter
{
    internal MainBottomCenter(DxMainBottomForm owner)
    {
        StretchImage = new MainBottomStretchImage(owner);
        FillImage = new MainBottomImage();
    }
    public MainBottomStretchImage StretchImage { get; }
    public MainBottomImage FillImage { get; }
    public int OffsetLeft { get; set; }
    public int OffsetRight { get; set; }
    public bool AutoStretchSize { get; set; } = true;
}

public sealed class DxMainBottomForm : DxControlBase
{
    private bool _isChangingCenterHeight;
    private int _dragStartCenterHeight;
    private int _savedCenterHeight;
    private ImageResolver? _imageResolver;

    public DxMainBottomForm(IGameCanvas canvas)
    {
        Canvas = canvas ?? throw new ArgumentNullException(nameof(canvas));
        AutoSize = false;
        LeftImage = new MainBottomImage();
        CenterSetting = new MainBottomCenter(this);
        RightImage = new MainBottomImage();
        BottomImage = new MainBottomImage();
        Animations = new[] { new MainBottomAnimation(this), new MainBottomAnimation(this), new MainBottomAnimation(this), new MainBottomAnimation(this) };
    }

    public IGameCanvas Canvas { get; }
    public bool AutoSize { get; }
    public MainBottomImage LeftImage { get; }
    public MainBottomCenter CenterSetting { get; }
    public MainBottomImage RightImage { get; }
    public MainBottomImage BottomImage { get; }
    public IReadOnlyList<MainBottomAnimation> Animations { get; }
    public int SavedCenterHeight => _savedCenterHeight;
    public event EventHandler? CenterHeightChanged;
    public delegate void CenterHeightChangingEventHandler(object sender, ref bool canChange);
    public event CenterHeightChangingEventHandler? CenterHeightChangeQuery;

    public new ImageResolver? OnGetImage
    {
        get => _imageResolver;
        set
        {
            _imageResolver = value;
            base.OnGetImage = value;
            LeftImage.OnGetImage = value; CenterSetting.StretchImage.OnGetImage = value;
            CenterSetting.FillImage.OnGetImage = value; RightImage.OnGetImage = value; BottomImage.OnGetImage = value;
            foreach (MainBottomAnimation animation in Animations) animation.OnGetImage = value;
        }
    }

    internal void QueryCenterHeightChange(ref bool canChange) => CenterHeightChangeQuery?.Invoke(this, ref canChange);
    internal void NotifyCenterHeightChanged() => CenterHeightChanged?.Invoke(this, EventArgs.Empty);
    public void StopChangeCenterHeight() => _isChangingCenterHeight = false;
    public void SaveCenterHeight() => _savedCenterHeight = CenterSetting.StretchImage.Height;

    public override void MouseDown(int x, int y)
    {
        base.MouseDown(x, y);
        MainBottomStretchImage stretch = CenterSetting.StretchImage;
        if (!CenterSetting.AutoStretchSize || stretch.DragHeightSize <= 0) return;
        Rectangle hit = VirtualRect;
        IGameTexture? left = LeftImage.Texture, right = RightImage.Texture;
        if (left is not null) hit.X += left.Width - CenterSetting.OffsetLeft;
        if (right is not null) hit.Width -= right.Width - CenterSetting.OffsetRight;
        hit.Y = hit.Bottom - stretch.Height + stretch.DragHeightOffsetY;
        hit.Height = stretch.DragHeightSize;
        _isChangingCenterHeight = hit.Contains(x, y);
        _dragStartCenterHeight = stretch.Height;
    }

    public override void MouseMove(int x, int y)
    {
        int previousY = LastMousePosition.Y;
        base.MouseMove(x, y);
        if (_isChangingCenterHeight)
            CenterSetting.StretchImage.SetHeight(_dragStartCenterHeight + previousY - y);
    }

    public override void MouseUp(int x, int y)
    {
        base.MouseUp(x, y);
        _isChangingCenterHeight = false;
    }

    protected override bool IsRealArea(int x, int y)
    {
        if (Designing) return true;
        Rectangle visible = VisibleRect;
        if (visible.Width <= 0 || visible.Height <= 0) return false;
        x += Left; y += Top;
        Rectangle form = VirtualRect;
        IGameTexture? left = LeftImage.Texture, right = RightImage.Texture, center = null;
        Rectangle centerRect = form;
        if (!CenterSetting.AutoStretchSize)
        {
            center = CenterSetting.FillImage.Texture;
            if (left is null || center is null || right is null) return false;
            int total = left.Width + center.Width + right.Width + CenterSetting.OffsetLeft + CenterSetting.OffsetRight;
            centerRect.X += (Width - total) / 2;
            if (centerRect.Contains(x, y)) return left.IsOpaqueAt(x - centerRect.X, y - centerRect.Y);
            centerRect.X += left.Width + CenterSetting.OffsetLeft;
            if (centerRect.Contains(x, y)) return center.IsOpaqueAt(x - centerRect.X, y - centerRect.Y);
            centerRect.X += center.Width + CenterSetting.OffsetRight;
            return centerRect.Contains(x, y) && right.IsOpaqueAt(x - centerRect.X, y - centerRect.Y);
        }

        if (left is not null)
        {
            Rectangle r = new(form.Left, form.Top + Height - left.Height, left.Width, left.Height);
            if (r.Contains(x, y)) return left.IsOpaqueAt(x - r.X, y - r.Y);
            centerRect.X = form.Left + left.Width - CenterSetting.OffsetLeft;
        }
        if (right is not null)
        {
            Rectangle r = new(form.Right - right.Width, form.Top + Height - right.Height, right.Width, right.Height);
            if (r.Contains(x, y)) return right.IsOpaqueAt(x - r.X, y - r.Y);
            centerRect.Width = form.Right - right.Width + CenterSetting.OffsetRight - centerRect.X;
        }
        centerRect.Y = centerRect.Bottom - CenterSetting.StretchImage.Height;
        return centerRect.Contains(x, y);
    }

    public override void Paint()
    {
        Rectangle visible = VisibleRect, r = VirtualRect;
        if (!Visible || visible.Width <= 0 || visible.Height <= 0) return;
        foreach (MainBottomAnimation animation in Animations) if (animation.DrawBeforeDef) animation.Paint();
        RaiseStartPaint();

        IGameTexture? left = LeftImage.Texture, right = RightImage.Texture, bottom = BottomImage.Texture;
        IGameTexture? center = CenterSetting.AutoStretchSize ? null : CenterSetting.FillImage.Texture;
        int lowerOffset = 0;
        if (!CenterSetting.AutoStretchSize)
        {
            if (bottom is not null)
            {
                int x = r.Left + (Width - bottom.Width) / 2;
                Canvas.Draw(x, r.Top + Height - bottom.Height, bottom);
                lowerOffset -= bottom.Height;
            }
            int totalWidth = CenterSetting.OffsetLeft + CenterSetting.OffsetRight + (left?.Width ?? 0) + (center?.Width ?? 0) + (right?.Width ?? 0);
            int xPos = r.Left + (Width - totalWidth) / 2;
            if (left is not null) { Canvas.Draw(xPos, r.Top + Height - left.Height + lowerOffset, left); xPos += left.Width + CenterSetting.OffsetLeft; }
            if (center is not null) { Canvas.Draw(xPos, r.Top + Height - center.Height + lowerOffset, center); xPos += center.Width + CenterSetting.OffsetRight; }
            if (right is not null) Canvas.Draw(xPos, r.Top + Height - right.Height + lowerOffset, right);
            PaintChildrenAndFinish(r, visible);
            return;
        }

        if (bottom is not null)
        {
            Canvas.Draw(r.Left, r.Top + Height - bottom.Height, bottom);
            lowerOffset -= bottom.Height;
        }
        Rectangle c = r;
        if (left is not null)
        {
            Canvas.Draw(r.Left, r.Top + Height - left.Height + lowerOffset, left);
            c.X = r.Left + left.Width - CenterSetting.OffsetLeft;
        }
        if (right is not null)
        {
            Canvas.Draw(r.Right - right.Width, r.Top + Height - right.Height + lowerOffset, right);
            c.Width = r.Right - right.Width + CenterSetting.OffsetRight - c.X;
        }
        c.Y = c.Bottom - CenterSetting.StretchImage.Height;

        MainBottomStretchImage s = CenterSetting.StretchImage;
        if (s.Image is not null)
        {
            IGameTexture? ul=s.At(s.UpLeft), up=s.At(s.Up), ur=s.At(s.UpRight), cl=s.At(s.Left), cr=s.At(s.Right), dl=s.At(s.DownLeft), dn=s.At(s.Down), dr=s.At(s.DownRight);
            Rectangle top=c, bottomRect=c, leftRect=c, rightRect=c;
            if (ul is not null) { Canvas.Draw(c.Left,c.Top,ul); top.X+=ul.Width; leftRect.Y+=ul.Height; }
            if (ur is not null) { Canvas.Draw(c.Right-ur.Width,c.Top,ur); top.Width-=ur.Width; rightRect.Y+=ur.Height; }
            if (dl is not null) { Canvas.Draw(c.Left,c.Bottom-dl.Height,dl); bottomRect.X+=dl.Width; leftRect.Height-=dl.Height; }
            if (dr is not null) { Canvas.Draw(c.Right-(ur?.Width ?? 0),c.Bottom-dr.Height,dr); bottomRect.Width-=dr.Width; rightRect.Height-=dr.Height; }
            TileHorizontal(up, top.Left, top.Right, top.Top);
            if (dn is not null) { bottomRect.Y=bottomRect.Bottom-dn.Height; TileHorizontal(dn,bottomRect.Left,bottomRect.Right,bottomRect.Top); }
            TileVertical(cl,leftRect.Left,leftRect.Top,leftRect.Bottom);
            if (cr is not null) { rightRect.X=rightRect.Right-cr.Width; TileVertical(cr,rightRect.Left,rightRect.Top,rightRect.Bottom); }
            if (ul is not null && dr is not null && s.FillCenterAlpha > 0)
            {
                Rectangle fill=Rectangle.FromLTRB(c.Left+ul.Width,c.Top+ul.Height,c.Right-dr.Width,c.Bottom-dr.Height);
                fill.Inflate(s.FillCenterExpandHorz,s.FillCenterExpandVert);
                Canvas.FillRectAlpha(fill,s.FillCenterColor,s.FillCenterAlpha);
            }
        }
        PaintChildrenAndFinish(r, visible);
    }

    private void TileHorizontal(IGameTexture? texture, int start, int end, int y)
    {
        if (texture is null || texture.Width <= 0) return;
        for (int x=start; x<end; x+=texture.Width)
        {
            int width=Math.Min(texture.Width,end-x);
            Canvas.Draw(x,y,new Rectangle(0,0,width,texture.Height),texture);
        }
    }
    private void TileVertical(IGameTexture? texture, int x, int start, int end)
    {
        if (texture is null || texture.Height <= 0) return;
        for (int y=start; y<end; y+=texture.Height)
        {
            int height=Math.Min(texture.Height,end-y);
            Canvas.Draw(x,y,new Rectangle(0,0,texture.Width,height),texture);
        }
    }

    private void PaintChildrenAndFinish(Rectangle r, Rectangle visible)
    {
        RaiseStart();
        foreach (MainBottomAnimation animation in Animations) if (!animation.DrawBeforeDef) animation.Paint();
        RaiseStartPaint();
        RaiseStartSubPaint();
        for (int i=Controls.Count-1;i>=0;i--) { if (!Visible) break; if (Controls[i].Visible) Controls[i].Paint(); }
        if (Visible) RaiseStopPaint();
        if (Designing) Canvas.FrameRect(r,r,visible,BorderColor);
        RaiseStop();
    }

    public Rectangle GetLeftRect()
    {
        IGameTexture? left=LeftImage.Texture,right=RightImage.Texture,center=CenterSetting.FillImage.Texture;
        Rectangle r=VirtualRect, result=Rectangle.Empty;
        if (!CenterSetting.AutoStretchSize)
        {
            if(left is not null && center is not null && right is not null)
            {
                int width=left.Width+center.Width+right.Width+CenterSetting.OffsetLeft+CenterSetting.OffsetRight;
                result=Rectangle.FromLTRB(r.Left+(Width-width)/2,r.Top+Height-left.Height,r.Left+(Width-width)/2+left.Width-CenterSetting.OffsetLeft,r.Bottom);
            }
        }
        else if(left is not null) result=Rectangle.FromLTRB(r.Left,r.Top+Height-left.Height,r.Left+left.Width-CenterSetting.OffsetLeft,r.Top+Height);
        return result;
    }

    public Rectangle GetCenterRect()
    {
        IGameTexture? left=LeftImage.Texture,right=RightImage.Texture,center=CenterSetting.FillImage.Texture;
        Rectangle r=VirtualRect, result=Rectangle.Empty;
        if (!CenterSetting.AutoStretchSize)
        {
            if(left is not null && center is not null && right is not null)
            {
                int width=left.Width+center.Width+right.Width+CenterSetting.OffsetLeft+CenterSetting.OffsetRight;
                int x=r.Left+(Width-width)/2+left.Width-CenterSetting.OffsetLeft;
                result=Rectangle.FromLTRB(x,r.Top+Height-center.Height,x+center.Width+CenterSetting.OffsetRight,r.Bottom);
            }
        }
        else
        {
            int x=r.Left, rightEdge=r.Right;
            if(left is not null) x=r.Left+left.Width-CenterSetting.OffsetLeft;
            if(right is not null) rightEdge=r.Right-right.Width+CenterSetting.OffsetRight;
            result=Rectangle.FromLTRB(x,r.Bottom-CenterSetting.StretchImage.Height,rightEdge,r.Bottom);
        }
        return result;
    }

    public Rectangle GetRightRect()
    {
        IGameTexture? left=LeftImage.Texture,right=RightImage.Texture,center=CenterSetting.FillImage.Texture;
        Rectangle r=VirtualRect, result=Rectangle.Empty;
        if (!CenterSetting.AutoStretchSize)
        {
            if(left is not null && center is not null && right is not null)
            {
                int width=left.Width+center.Width+right.Width+CenterSetting.OffsetLeft+CenterSetting.OffsetRight;
                int rightEdge=r.Left+(Width-width)/2+width;
                result=Rectangle.FromLTRB(rightEdge-right.Width+CenterSetting.OffsetRight,r.Top+Height-right.Height,rightEdge,r.Bottom);
            }
        }
        else if(right is not null) result=Rectangle.FromLTRB(r.Right-right.Width+CenterSetting.OffsetRight,r.Bottom-right.Height,r.Right,r.Bottom);
        return result;
    }
}
