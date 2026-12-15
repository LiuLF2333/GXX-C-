using System.Drawing;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>Mouse buttons used by TDxControl's Delphi set-of-TMouseButton property.</summary>
[Flags]
public enum DxControlMouseButtons : uint
{
    None = 0,
    Left = 1,
    Right = 2,
    Middle = 4,
    Extra1 = 8,
    Extra2 = 16
}

/// <summary>Texture dimensions needed by the transparent-control hit-test path.</summary>
public readonly record struct DxControlHitTexture(int Width, int Height, object? NativeTexture = null);

/// <summary>
/// Host services kept outside the portable state machine: render visibility, image lookup,
/// alpha sampling, optional shape-specific hit filtering, and repaint scheduling.
/// </summary>
public interface IDxControlBehaviorHost
{
    bool CanDraw(DxControlBehavior control) => true;
    bool TryGetHitTexture(DxControlBehavior control, int imageIndex, out DxControlHitTexture texture)
    {
        texture = default;
        return false;
    }
    bool CheckTextureAlpha(DxControlBehavior control, DxControlHitTexture texture, int localX, int localY) => true;
    bool OnInRealArea(DxControlBehavior control, int localX, int localY, bool isRealArea) => isRealArea;
    void Invalidate(DxControlBehavior control) { }
}

/// <summary>
/// Portable state, geometry, event dispatch, and hit-testing slice from Delphi TDxControl.
/// Drawing and concrete image libraries remain supplied by IDxControlBehaviorHost.
/// </summary>
public class DxControlBehavior
{
    private readonly List<DxControlBehavior> _children = new();
    private readonly IDxControlBehaviorHost _host;
    private Rectangle _clientRect;
    private bool _visible = true;
    private bool _enabled = true;
    private DxControlMouseButtons _mouseEvents = DxControlMouseButtons.Left | DxControlMouseButtons.Right | DxControlMouseButtons.Middle;

    public DxControlBehavior(IDxControlBehaviorHost host, Rectangle clientRect, DxControlBehavior? owner = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _clientRect = clientRect;
        Owner = owner;
        if (owner is not null)
        {
            if (!ReferenceEquals(owner._host, host))
                throw new ArgumentException("A control tree must use one shared host adapter.", nameof(host));
            owner._children.Add(this);
        }
    }

    public DxControlBehavior? Owner { get; }
    public IReadOnlyList<DxControlBehavior> Controls => _children;
    public int ControlCount => _children.Count;
    public DxControlBehavior this[int index] => _children[index];
    public DxControlBehavior Root => Owner?.Root ?? this;

    public Rectangle ClientRect
    {
        get => _clientRect;
        set { if (_clientRect != value) { _clientRect = value; _host.Invalidate(this); } }
    }

    public virtual Rectangle VirtualRect => Owner is null
        ? ClientRect
        : new Rectangle(Owner.VirtualRect.Left + ClientRect.Left, Owner.VirtualRect.Top + ClientRect.Top,
            ClientRect.Width, ClientRect.Height);

    public virtual Rectangle VisibleRect => Owner is null
        ? ClientRect
        : ShortRectExact(VirtualRect, Owner.VisibleRect);

    // Delphi DxComponents.ShortRect keeps the max-left/top and min-right/bottom values
    // even when the rectangles do not overlap. Rectangle.Intersect normalizes any empty
    // intersection to Rectangle.Empty (0,0,0,0), losing those edge coordinates.
    private static Rectangle ShortRectExact(Rectangle first, Rectangle second) => Rectangle.FromLTRB(
        Math.Max(first.Left, second.Left),
        Math.Max(first.Top, second.Top),
        Math.Min(first.Right, second.Right),
        Math.Min(first.Bottom, second.Bottom));

    public bool Visible
    {
        get => _visible;
        set
        {
            if (_visible == value) return;
            _visible = value;
            if (value) { DoShow(); OnShow?.Invoke(this); }
            else { OnHide?.Invoke(this); DoHide(); }
            _host.Invalidate(this);
        }
    }

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value) return;
            _enabled = value;
            if (value) DoEnable(); else DoDisable();
            _host.Invalidate(this);
        }
    }

    public bool EnableMouse { get; set; } = true;
    public bool Designing { get; set; } = true;
    public bool Transparent { get; set; } = true;
    public bool CanMouse { get; private set; } = true;
    public bool MouseDowned => ReferenceEquals(Root.MouseDownControl, this);
    public bool MouseMoveed => ReferenceEquals(Root.MouseMoveControl, this);
    public DxControlMouseButtons MouseEvents { get => _mouseEvents; set => _mouseEvents = value; }
    public int ImageUp { get; set; } = -1;
    public int ImageHot { get; set; } = -1;
    public int ImageDown { get; set; } = -1;
    public int ImageChecked { get; set; } = -1;

    public Action<DxControlBehavior>? OnShow { get; set; }
    public Action<DxControlBehavior>? OnHide { get; set; }
    public Action<DxControlBehavior, DxControlMouseButtons, int, int, int>? OnMouseDown { get; set; }
    public Action<DxControlBehavior, int, int, int>? OnMouseMove { get; set; }
    public Action<DxControlBehavior, DxControlMouseButtons, int, int, int>? OnMouseUp { get; set; }
    public Action<DxControlBehavior, int, int>? OnClick { get; set; }
    public Action<DxControlBehavior, int, int>? OnDoubleClick { get; set; }
    public Action<DxControlBehavior>? OnMouseEnter { get; set; }
    public Action<DxControlBehavior>? OnMouseLeave { get; set; }
    public Action<DxControlBehavior>? OnMove { get; set; }
    public Func<DxControlBehavior, int, int, DxControlBehavior?>? OnFindActiveControl { get; set; }
    public Func<DxControlBehavior, int, int, bool, bool>? OnInRealArea { get; set; }
    public Action<DxControlBehavior>? OnRepaint { get; set; }

    public DxControlBehavior? MouseDownControl { get => Root._mouseDownControl; set => Root._mouseDownControl = value; }
    public DxControlBehavior? MouseMoveControl { get => Root._mouseMoveControl; set => Root._mouseMoveControl = value; }
    private DxControlBehavior? _mouseDownControl;
    private DxControlBehavior? _mouseMoveControl;

    public virtual bool InRange(int x, int y)
    {
        if (!VisibleRect.Contains(x, y)) return false;

        bool inRange = true;
        if (Transparent && (ImageUp >= 0 || ImageHot >= 0 || ImageDown >= 0 || ImageChecked >= 0))
        {
            int face = ImageUp >= 0 ? ImageUp : ImageHot >= 0 ? ImageHot : ImageDown >= 0 ? ImageDown : ImageChecked;
            if (_host.TryGetHitTexture(this, face, out var texture) && (long)texture.Width * texture.Height > 4)
            {
                Rectangle virtualRect = VirtualRect;
                inRange = _host.CheckTextureAlpha(this, texture, x - virtualRect.Left, y - virtualRect.Top);
            }
        }

        Rectangle bounds = VirtualRect;
        int localX = x - bounds.Left;
        int localY = y - bounds.Top;
        inRange = _host.OnInRealArea(this, localX, localY, inRange);
        if (OnInRealArea is not null) inRange = OnInRealArea(this, localX, localY, inRange);
        return inRange;
    }

    public virtual DxControlBehavior? FindActiveControl(int x, int y)
    {
        if (OnFindActiveControl is not null) return OnFindActiveControl(this, x, y);

        DxControlBehavior? result = null;
        Rectangle visible = VisibleRect;
        if (!Visible || !EnableMouse || (!Enabled && !Designing) || !CanDraw() || !visible.Contains(x, y))
            return null;

        if (InRange(x, y)) result = this;
        // Delphi scans in reverse index order but overwrites every hit; index zero has final priority.
        for (int i = ControlCount - 1; i >= 0; i--)
        {
            DxControlBehavior? found = Controls[i].FindActiveControl(x, y);
            if (found is not null) result = found;
        }
        return result;
    }

    public virtual void MouseDown(DxControlMouseButtons button, int shift, int x, int y) =>
        OnMouseDown?.Invoke(this, button, shift, x, y);

    public virtual void MouseMove(int shift, int x, int y) =>
        OnMouseMove?.Invoke(this, shift, x, y);

    public virtual void MouseUp(DxControlMouseButtons button, int shift, int x, int y)
    {
        CanMouse = button is DxControlMouseButtons.Left or DxControlMouseButtons.Right
            && (_mouseEvents & button) != 0;
        if (CanMouse) OnMouseUp?.Invoke(this, button, shift, x, y);
        if (CanMouse) DoClick(x, y);
    }

    public virtual void DoubleClick(int x, int y) => OnDoubleClick?.Invoke(this, x, y);

    public void SetMouseMoveed(bool value)
    {
        DxControlBehavior root = Root;
        if (value)
        {
            if (root.MouseMoveControl is not null && !ReferenceEquals(root.MouseMoveControl, this))
                root.MouseMoveControl.DoMouseLeave();
            DxControlBehavior? previous = root.MouseMoveControl;
            root.MouseMoveControl = this;
            if (!ReferenceEquals(previous, this)) DoMouseEnter();
            DoMouseMove();
        }
        else
        {
            root.MouseMoveControl?.DoMouseLeave();
            root.MouseMoveControl = null;
        }
    }

    public void SetMouseDowned(bool value)
    {
        DxControlBehavior root = Root;
        if (value)
        {
            if (root.MouseDownControl is not null && !ReferenceEquals(root.MouseDownControl, this))
                root.MouseDownControl.DoMouseUp();
            root.MouseDownControl = this;
            DoMouseDown();
        }
        else
        {
            root.MouseDownControl?.DoMouseUp();
            root.MouseDownControl = null;
        }
    }

    protected virtual bool CanDraw()
    {
        Rectangle visible = VisibleRect;
        return visible.Width > 0 && visible.Height > 0 && _host.CanDraw(this);
    }
    protected virtual void DoShow() { }
    protected virtual void DoHide() { }
    protected virtual void DoEnable() { }
    protected virtual void DoDisable() { }
    protected virtual void DoMouseEnter() { OnMouseEnter?.Invoke(this); }
    protected virtual void DoMouseLeave() { OnMouseLeave?.Invoke(this); }
    protected virtual void DoMouseDown() => Repaint();
    protected virtual void DoMouseMove() => Repaint();
    protected virtual void DoMouseUp() => Repaint();
    protected virtual void DoClick(int x, int y) => OnClick?.Invoke(this, x, y);
    protected void Repaint() { _host.Invalidate(this); OnRepaint?.Invoke(this); }
}
