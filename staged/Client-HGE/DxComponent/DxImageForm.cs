using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>
/// Port of DxImageForm.pas. The original is a custom HGE/DirectX control, not a VCL Form.
/// Rendering and image-library access are expressed as interfaces so the original engine can
/// be adapted without substituting GDI+ or changing texture/blend semantics.
/// </summary>
public enum ModalResult { None, Ok, Cancel, Abort, Retry, Ignore, Yes, No }
public delegate void AnimationFrameChangedHandler(DxImageForm sender, int animationIndex, int playCount, int frame);

/// <summary>Small integration surface corresponding to the relevant TDxControl state.</summary>
public class DxControl
{
    private readonly List<DxControl> _controls = new();
    private bool _visible = true;
    public static IGameCanvas? Canvas { get; set; }
    public static IMessagePump? MessagePump { get; set; }
    public Rectangle VirtualRect { get; set; }
    public Rectangle VisibleRect { get; set; }
    public int Left { get => VirtualRect.Left; set => VirtualRect = new Rectangle(value, VirtualRect.Top, VirtualRect.Width, VirtualRect.Height); }
    public int Top { get => VirtualRect.Top; set => VirtualRect = new Rectangle(VirtualRect.Left, value, VirtualRect.Width, VirtualRect.Height); }
    public int Width { get => VirtualRect.Width; set => VirtualRect = new Rectangle(VirtualRect.Left, VirtualRect.Top, value, VirtualRect.Height); }
    public int Height { get => VirtualRect.Height; set => VirtualRect = new Rectangle(VirtualRect.Left, VirtualRect.Top, VirtualRect.Width, value); }
    public bool Enabled { get; set; } = true;
    public virtual bool Visible
    {
        get => _visible;
        set
        {
            if (_visible == value) return;
            _visible = value;
            OnVisibleChanged(value);
        }
    }
    public bool Transparent { get; set; }
    public bool EnableFocus { get; set; }
    public bool Floating { get; set; }
    public bool OwnerMove { get; set; }
    public bool Designing { get; set; }
    public bool Center { get; set; }
    public bool AutoSize { get; set; }
    public bool TopAlignment { get; set; }
    /// <summary>VCL TMouseEvents bit set copied by TDxSexPanel.Assign.</summary>
    public uint MouseEvents { get; set; } = 7;
    /// <summary>VCL TAlign ordinal copied by TDxSexPanel.Assign.</summary>
    public int Align { get; set; }
    public int ReferenceX { get; set; }
    public int AdjustYByHeight { get; set; }
    public int BackgroundColor { get; set; }
    public ImageSlot ImageIndex { get; } = new();
    public Action<DxControl>? StartPaint { get; set; }
    public Action<DxControl>? StartSubPaint { get; set; }
    public Action<DxControl>? StopPaint { get; set; }
    public Action<DxControl>? PaintEvent { get; set; }
    public IList<DxControl> Controls => _controls;
    public virtual bool InRange(int x, int y) => VisibleRect.Contains(x, y);
    public virtual void Paint() { }
    public virtual void BringToFront() { }
    protected virtual void OnVisibleChanged(bool visible) { }
    protected void DoPaint() { }
    protected void DrawRect(Rectangle destination, Rectangle virtualBounds, Rectangle clip, IGameTexture texture)
    {
        var clipped = Rectangle.Intersect(destination, clip);
        if (clipped.Width <= 0 || clipped.Height <= 0) return;
        var client = texture.ClientRectangle;
        var source = new Rectangle(client.Left + clipped.Left - destination.Left, client.Top + clipped.Top - destination.Top, clipped.Width, clipped.Height);
        Canvas?.Draw(clipped.Left, clipped.Top, source, texture, 2);
    }
    public virtual bool CanMove() => true;
}

public sealed class ImageSlot
{
    public IGameImages? Image { get; set; }
    public int Up { get; set; } = -1;
    public int Hot { get; set; } = -1;
    public int Down { get; set; } = -1;
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }
    public void Assign(ImageSlot other) { Image = other.Image; Up = other.Up; Hot = other.Hot; Down = other.Down; OffsetX = other.OffsetX; OffsetY = other.OffsetY; }
}

public sealed class FormShapeImage
{
    private ImageType _imageType = ImageType.PrguseWil;
    private IGameImages? _image;
    private int _imageIndex = -1;
    private Rectangle _sourceRect;
    private Rectangle _destRect;
    public event Action<FormShapeImage>? Changed;
    public GetImageHandler? OnGetImage { get; set; }
    public IGameImages? Image { get => _image; set { if (!ReferenceEquals(_image, value)) { _image = value; Changed?.Invoke(this); } } }
    public ImageType ImageType
    {
        get => _imageType;
        set { if (_imageType == value) return; _imageType = value; ResolveImage(); Changed?.Invoke(this); }
    }
    public int ImageIndex
    {
        get => _imageIndex;
        set
        {
            if (_imageIndex == value) return;
            _imageIndex = value;
            var texture = value >= 0 ? _image?[value] : null;
            if (texture is not null && (long)texture.Width * texture.Height > 4)
            {
                _sourceRect = texture.ClientRectangle;
                if (_sourceRect.IsEmpty) { _sourceRect = texture.ClientRectangle; _destRect = texture.ClientRectangle; }
                if (AutoDestRectSize) _destRect = new Rectangle(_destRect.Left, _destRect.Top, texture.Width, texture.Height);
            }
            Changed?.Invoke(this);
        }
    }
    public AlignEx Align { get; set; }
    public bool Draw { get; set; }
    public bool Stretch { get; set; }
    public bool Center { get; set; }
    public bool AutoDestRectSize { get; set; }
    private int _blendMode = int.MinValue;
    public int BlendMode { get => _blendMode == int.MinValue ? DxControl.Canvas?.BlendDefault ?? 0 : _blendMode; set => _blendMode = value; }
    public Rectangle SourceRect { get => _sourceRect; set => _sourceRect = value; }
    public Rectangle DestRect { get => _destRect; set => _destRect = value; }
    public int SourceLeft { get => _sourceRect.Left; set => _sourceRect = new Rectangle(value, _sourceRect.Top, _sourceRect.Width, _sourceRect.Height); }
    public int SourceTop { get => _sourceRect.Top; set => _sourceRect = new Rectangle(_sourceRect.Left, value, _sourceRect.Width, _sourceRect.Height); }
    public int SourceWidth { get => _sourceRect.Width; set => _sourceRect = new Rectangle(_sourceRect.Left, _sourceRect.Top, value, _sourceRect.Height); }
    public int SourceHeight { get => _sourceRect.Height; set => _sourceRect = new Rectangle(_sourceRect.Left, _sourceRect.Top, _sourceRect.Width, value); }
    public int DestLeft { get => _destRect.Left; set => _destRect = new Rectangle(value, _destRect.Top, _destRect.Width, _destRect.Height); }
    public int DestTop { get => _destRect.Top; set => _destRect = new Rectangle(_destRect.Left, value, _destRect.Width, _destRect.Height); }
    public int DestWidth { get => _destRect.Width; set => _destRect = new Rectangle(_destRect.Left, _destRect.Top, value, _destRect.Height); }
    public int DestHeight { get => _destRect.Height; set => _destRect = new Rectangle(_destRect.Left, _destRect.Top, _destRect.Width, value); }
    public void Assign(FormShapeImage source)
    {
        Image = source.Image; OnGetImage = source.OnGetImage; ImageType = source.ImageType; ImageIndex = source.ImageIndex;
        Align = source.Align; Draw = source.Draw; Stretch = source.Stretch; Center = source.Center;
        SourceRect = source.SourceRect; DestRect = source.DestRect; AutoDestRectSize = source.AutoDestRectSize; BlendMode = source.BlendMode;
        Changed?.Invoke(this);
    }
    internal void ResolveImage() { if (OnGetImage is not null) OnGetImage(this, _imageType, ref _image); }
}

public sealed class Animation
{
    private readonly DxImageForm _owner;
    private ImageType _imageType = ImageType.PrguseWil;
    private IGameImages? _image;
    private int _currentFrame;
    private uint _lastFrameTick = TickCount;
    private int _currentCount;
    internal Animation(DxImageForm owner, int index) { _owner = owner; AnimationIndex = index; }
    private static uint TickCount => unchecked((uint)Environment.TickCount);
    public int AnimationIndex { get; }
    public event Action<Animation>? Changed;
    public GetImageHandler? OnGetImage { get; set; }
    public IGameImages? Image => _image;
    public ImageType ImageType { get => _imageType; set { if (_imageType == value) return; _imageType = value; ResolveImage(); Changed?.Invoke(this); } }
    public int StartIndex { get; set; } = -1;
    public int EndIndex { get; set; } = -1;
    public int FrameTime { get; set; } = 200;
    public int PlayCount { get; set; }
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }
    public bool UseImageOffset { get; set; } = true;
    public bool OutsideAreaDraw { get; set; }
    public bool Draw { get; set; }
    public bool BlendDraw { get; set; }
    public bool DrawBeforeDef { get; set; }
    public void SetDraw(bool value)
    {
        if (Draw == value) return;
        Draw = value; _currentFrame = StartIndex; _lastFrameTick = TickCount; _currentCount = 0;
    }
    public void Reset() { _currentFrame = StartIndex; _lastFrameTick = TickCount; _currentCount = 0; }
    public void Assign(Animation other)
    {
        OnGetImage = other.OnGetImage; ImageType = other.ImageType; StartIndex = other.StartIndex; EndIndex = other.EndIndex;
        FrameTime = other.FrameTime; PlayCount = other.PlayCount; UseImageOffset = other.UseImageOffset;
        OffsetX = other.OffsetX; OffsetY = other.OffsetY; OutsideAreaDraw = other.OutsideAreaDraw;
        BlendDraw = other.BlendDraw; Draw = other.Draw; DrawBeforeDef = other.DrawBeforeDef;
        _currentFrame = other._currentFrame; _lastFrameTick = other._lastFrameTick; _currentCount = other._currentCount; Changed?.Invoke(this);
    }
    internal void ResolveImage() { if (OnGetImage is not null) OnGetImage(this, _imageType, ref _image); }
    public void Paint()
    {
        if (_image is null || StartIndex < 0 || EndIndex < 0 || StartIndex > EndIndex || !Draw) return;
        if (PlayCount > 0 && _currentCount >= PlayCount) return;
        if (_currentFrame < StartIndex || _currentFrame > EndIndex) _currentFrame = StartIndex;
        var now = TickCount;
        if (unchecked(now - _lastFrameTick) >= (uint)Math.Max(0, FrameTime))
        {
            _currentFrame++;
            _owner.OnAnimationFrameChanged?.Invoke(_owner, AnimationIndex, _currentCount, _currentFrame);
            if (_currentFrame > EndIndex) { _currentFrame = StartIndex; if (PlayCount > 0) _currentCount++; }
            _lastFrameTick = TickCount;
        }
        var texture = _image.GetCachedImage(_currentFrame, out var imageX, out var imageY);
        if (texture is null) return;
        var parent = _owner.VirtualRect;
        var source = texture.ClientRectangle;
        var x = parent.Left + OffsetX + (UseImageOffset ? imageX : 0);
        var y = parent.Top + OffsetY + (UseImageOffset ? imageY : 0);
        var canvas = DxControl.Canvas;
        if (canvas is null) return;
        var blend = BlendDraw ? canvas.BlendSrcAlphaColor : canvas.BlendDefault;
        if (OutsideAreaDraw) { canvas.Draw(x, y, texture, blend); return; }
        var destination = new Rectangle(x, y, texture.Width, texture.Height);
        var clip = Rectangle.Intersect(destination, parent);
        if (clip.Width <= 0 || clip.Height <= 0) return;
        source = new Rectangle(source.Left + clip.Left - destination.Left, source.Top + clip.Top - destination.Top, clip.Width, clip.Height);
        canvas.Draw(clip.Left, clip.Top, source, texture, blend);
    }
}

public class DxImageForm : DxControl
{
    private byte _backgroundAlpha;
    public DxImageForm()
    {
        Floating = true; Width = 200; Height = 100; IsBringToFront = true;
        Animation1 = new Animation(this, 0); Animation2 = new Animation(this, 1); Animation3 = new Animation(this, 2);
    }
    public bool IsBringToFront { get; set; }
    public bool NoMove { get; set; }
    public byte BackgroundAlpha { get => _backgroundAlpha; set => _backgroundAlpha = value; }
    public ModalResult DialogResult { get; set; }
    public Animation Animation1 { get; }
    public Animation Animation2 { get; }
    public Animation Animation3 { get; }
    public Action<DxImageForm>? OnBringToFront { get; set; }
    public Action<DxImageForm>? OnAfterBringToFront { get; set; }
    public AnimationFrameChangedHandler? OnAnimationFrameChanged { get; set; }
    public GetImageHandler? GetImage { get; private set; }
    public override bool CanMove() => !NoMove;
    protected override void OnVisibleChanged(bool visible)
    {
        // TDxImageForm.DoHide removes the form from RootCtrl's modal ordering
        // before running the inherited hide behavior. The engine owns that list.
        if (!visible) MessagePump?.DeleteModalForm(this);
    }
    public override bool InRange(int x, int y) => !Designing ? base.InRange(x, y) : VisibleRect.Contains(x, y);
    public override void BringToFront()
    {
        if (!IsBringToFront) return;
        OnBringToFront?.Invoke(this); base.BringToFront(); OnAfterBringToFront?.Invoke(this);
    }
    public void BringToFrontEx() { if (IsBringToFront) base.BringToFront(); }
    public void SetOnGetImage(GetImageHandler? handler)
    {
        GetImage = handler;
        Animation1.OnGetImage = handler; Animation2.OnGetImage = handler; Animation3.OnGetImage = handler;
    }
    public void ShowModalEx() { DialogResult = ModalResult.None; Visible = true; MessagePump?.SetModalForm(this); }
    public int ShowModal(Action<DxImageForm>? process = null)
    {
        ShowModalEx();
        var pump = MessagePump;
        if (pump is null) throw new InvalidOperationException("A game-loop IMessagePump adapter is required to run this modal control.");
        while (Visible && !pump.IsTerminated)
        {
            pump.ProcessPendingMessages();
            if (!Visible || pump.IsTerminated) break;
            Thread.Sleep(1); process?.Invoke(this);
        }
        return 0; // The Delphi implementation always returned 0; DialogResult carries the actual state.
    }
    public override void Paint()
    {
        var visible = VisibleRect;
        if (visible.Height <= 0 || visible.Width <= 0) return;
        var virtualBounds = VirtualRect;
        if (Animation1.DrawBeforeDef) Animation1.Paint();
        if (Animation2.DrawBeforeDef) Animation2.Paint();
        if (Animation3.DrawBeforeDef) Animation3.Paint();
        StartPaint?.Invoke(this);
        DoPaint();
        StartPaint?.Invoke(this); // Kept to match the two OnStartPaint calls in the Delphi source.
        if (PaintEvent is not null) PaintEvent(this);
        else if (ImageIndex.Image is not null && ImageIndex.Up >= 0)
        {
            var texture = ImageIndex.Image[ImageIndex.Up];
            if (texture is not null)
            {
                // Delphi copies VirtualRect to vtRect2, adjusts only Left/Top,
                // then passes it to DrawRect.  Its width/height therefore stay
                // equal to the form bounds; using the texture dimensions here
                // changes clipping and source-coordinate calculation whenever a
                // texture is smaller or larger than the form.
                var destination = new Rectangle(
                    virtualBounds.Left + ImageIndex.OffsetX,
                    virtualBounds.Top + ImageIndex.OffsetY,
                    virtualBounds.Width,
                    virtualBounds.Height);
                DrawRect(destination, virtualBounds, visible, texture);
            }
        }
        else if (_backgroundAlpha > 0) Canvas?.FillRectAlpha(visible, BackgroundColor, _backgroundAlpha);
        if (!Animation1.DrawBeforeDef) Animation1.Paint();
        if (!Animation2.DrawBeforeDef) Animation2.Paint();
        if (!Animation3.DrawBeforeDef) Animation3.Paint();
        StartSubPaint?.Invoke(this);
        for (var i = Controls.Count - 1; i >= 0; i--) { if (!Visible) break; if (Controls[i].Visible) Controls[i].Paint(); }
        if (Visible) StopPaint?.Invoke(this);
        if (Designing) Canvas?.FrameRect(virtualBounds, unchecked((int)0xFFFFFFFF));
    }
}

public sealed class DxImageFormShape : DxImageForm
{
    private readonly FormShapeImage[] _items = new FormShapeImage[8];
    public DxImageFormShape()
    {
        for (var i = 0; i < _items.Length; i++)
        {
            _items[i] = new FormShapeImage();
            _items[i].Changed += UpdateItemImage;
            _items[i].OnGetImage = GetImage;
        }
    }
    public int ImageCount => _items.Length;
    public FormShapeImage this[int index] => _items[index];
    public FormShapeImage Draw1 => _items[0]; public FormShapeImage Draw2 => _items[1];
    public FormShapeImage Draw3 => _items[2]; public FormShapeImage Draw4 => _items[3];
    public FormShapeImage Draw5 => _items[4]; public FormShapeImage Draw6 => _items[5];
    public FormShapeImage Draw7 => _items[6]; public FormShapeImage Draw8 => _items[7];
    public new void SetOnGetImage(GetImageHandler? handler)
    {
        foreach (var item in _items) item.OnGetImage = handler;
        base.SetOnGetImage(handler);
    }
    private static Rectangle ClipTo(Rectangle bounds, Rectangle requested)
    {
        var clipped = Rectangle.Intersect(bounds, requested);
        return clipped;
    }
    private void UpdateItemImage(FormShapeImage item)
    {
        if (item.Image is null || item.ImageIndex < 0) return;
        var texture = item.Image[item.ImageIndex];
        if (texture is null || (long)texture.Width * texture.Height <= 4) return;
        item.SourceRect = texture.ClientRectangle;
        if (item.SourceRect.IsEmpty) { item.SourceRect = texture.ClientRectangle; item.DestRect = texture.ClientRectangle; }
        if (item.AutoDestRectSize) item.DestRect = new Rectangle(item.DestRect.Left, item.DestRect.Top, texture.Width, texture.Height);
    }
    public override void Paint()
    {
        var clip = VisibleRect;
        if (clip.Width <= 0 || clip.Height <= 0) return;
        var bounds = VirtualRect;
        DoPaint(); StartPaint?.Invoke(this);
        if (PaintEvent is not null) PaintEvent(this);
        else if (ImageIndex.Image is not null && ImageIndex.Up >= 0)
        {
            var background = ImageIndex.Image[ImageIndex.Up];
            if (background is not null) DrawRect(bounds, bounds, clip, background);
        }
        foreach (var item in _items)
        {
            if (!item.Draw || item.Image is null || item.ImageIndex < 0) continue;
            var texture = item.Image[item.ImageIndex];
            if (texture is null || (long)texture.Width * texture.Height <= 4) continue;
            var source = ClipTo(texture.ClientRectangle, item.SourceRect);
            var destination = ClipTo(new Rectangle(0, 0, Width, Height), item.DestRect);
            if (source.Width <= 0 || source.Height <= 0 || destination.Width <= 0 || destination.Height <= 0) continue;
            var x = bounds.Left + destination.Left; var y = bounds.Top + destination.Top;
            switch (item.Align)
            {
                case AlignEx.Top: case AlignEx.TopLeft: case AlignEx.Left: case AlignEx.None: break;
                case AlignEx.Bottom: case AlignEx.BottomLeft: y = bounds.Bottom - source.Height; break;
                case AlignEx.Right: case AlignEx.TopRight: x = bounds.Right - source.Width; break;
                case AlignEx.BottomRight: x = bounds.Right - source.Width; y = bounds.Bottom - source.Height; break;
                case AlignEx.Client: x = bounds.Left; y = bounds.Top; if (item.Stretch) destination = bounds; break;
            }
            if (item.Align == AlignEx.None && item.Center)
            { x = bounds.Left + (bounds.Width - source.Width) / 2; y = bounds.Top + (bounds.Height - source.Height) / 2; }
            if (item.Stretch)
            {
                var target = new Rectangle(x, y, destination.Width, destination.Height);
                Canvas?.StretchDraw(target, source, texture, item.BlendMode);
            }
            else Canvas?.Draw(x, y, source, texture, item.BlendMode);
        }
        StartSubPaint?.Invoke(this);
        for (var i = Controls.Count - 1; i >= 0; i--) { if (!Visible) break; if (Controls[i].Visible) Controls[i].Paint(); }
        if (Visible) StopPaint?.Invoke(this);
        if (Designing) Canvas?.FrameRect(bounds, unchecked((int)0xFFFFFFFF));
    }
}
