using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent.PageControl;

/// <summary>
/// Managed port of the tab/page behavior in DxPageControl.pas. Rendering is
/// intentionally delegated to <see cref="IDxPageControlRenderer"/> because the
/// Delphi unit draws through HGECanvas and the game's custom DirectX controls.
/// </summary>
public enum DxTabPosition { Top, Bottom, Left, Right }
public enum DxMouseButton { Left, Right, Middle, None }

public readonly record struct DxPoint(int X, int Y);
public readonly record struct DxSize(int Width, int Height);
public readonly record struct DxRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
    public bool IsEmpty => Width <= 0 || Height <= 0;
    public bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;
    public static DxRect FromXYWH(int x, int y, int width, int height) => new(x, y, x + width, y + height);
    public DxRect Offset(int x, int y) => new(Left + x, Top + y, Right + x, Bottom + y);
    public DxRect Intersect(DxRect other) => new(
        Math.Max(Left, other.Left), Math.Max(Top, other.Top),
        Math.Min(Right, other.Right), Math.Min(Bottom, other.Bottom));
}

public sealed record DxFontSpec(string Name, int Size, bool Bold = false, bool Italic = false,
    bool Underline = false, bool Strikeout = false);

public sealed class DxCaptionColor
{
    public DxFontSpec Up { get; set; } = new("default", 12);
    public DxFontSpec Hot { get; set; } = new("default", 12);
    public DxFontSpec Down { get; set; } = new("default", 12, Bold: true);

    public void Assign(DxCaptionColor source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Up = source.Up with { };
        Hot = source.Hot with { };
        Down = source.Down with { };
    }
}

/// <summary>Image selection compatible with the Image/Up/Down fields used by the Delphi tab sheet.</summary>
public sealed class DxTabImage
{
    public IReadOnlyList<DxTexture?>? Image { get; set; }
    public int Up { get; set; } = -1;
    public int Down { get; set; } = -1;
}

public sealed record DxTexture(int Width, int Height, object? NativeHandle = null);

/// <summary>Drawing and text measurement bridge to the HGE/DirectX host.</summary>
public interface IDxPageControlRenderer
{
    void DrawFrame(DxRect virtualRect, DxRect visibleRect);
    void DrawImage(DxRect destination, DxTexture texture);
    DxSize MeasureCaption(string text, DxFontSpec font);
    void DrawCaption(string text, DxFontSpec font, DxRect layoutRect,
        DxRect virtualRect, DxRect clipRect, int offsetX, int offsetY);
}

public abstract class DxControl : IDisposable
{
    private readonly List<DxControl> _controls = new();
    private bool _disposed;

    protected DxControl(DxControl? owner = null)
    {
        Owner = owner;
    }

    public DxControl? Owner { get; private set; }
    public IReadOnlyList<DxControl> Controls => _controls;
    public int ControlCount => _controls.Count;
    public DxControl this[int index] => _controls[index];
    public string Name { get; set; } = string.Empty;
    public string Caption { get; set; } = string.Empty;
    public bool Visible { get; set; } = true;
    public bool Designing { get; set; }
    public bool AutoSize { get; set; }
    public bool OwnerMove { get; set; }
    public int TabOrder { get; set; }
    public int Left { get; set; }
    public int Top { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public object? Align { get; set; }
    public IDxPageControlRenderer? Renderer { get; set; }
    public DxFontSpec BorderFont { get; set; } = new("default", 10);
    public DxTexture?[]? ImageList { get; set; }
    public DxTabImage ImageIndex { get; } = new();

    public Action<DxControl>? OnPaint { get; set; }
    public Action<DxControl>? OnStartPaint { get; set; }
    public Action<DxControl>? OnStopPaint { get; set; }
    public Func<DxControl, int, int, bool>? OnInRealArea { get; set; }
    public Action<DxControl>? OnGetImage { get; set; }

    public virtual DxRect VirtualRect
    {
        get
        {
            int x = Left, y = Top;
            for (DxControl? parent = Owner; parent is not null; parent = parent.Owner)
            {
                x += parent.Left;
                y += parent.Top;
            }
            return DxRect.FromXYWH(x, y, Width, Height);
        }
    }

    public virtual DxRect VisibleRect => VirtualRect;

    protected void AddOwnedControl(DxControl control)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!ReferenceEquals(control.Owner, this))
            throw new InvalidOperationException("A child control must be constructed with this owner.");
        if (_controls.Contains(control)) return;
        _controls.Add(control);
        control.Renderer ??= Renderer;
    }

    protected void RemoveOwnedControl(DxControl control) => _controls.Remove(control);

    public virtual void Assign(DxControl source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Caption = source.Caption;
        Visible = source.Visible;
        Left = source.Left;
        Top = source.Top;
        Width = source.Width;
        Height = source.Height;
        Designing = source.Designing;
        AutoSize = source.AutoSize;
        TabOrder = source.TabOrder;
        Align = source.Align;
        ImageIndex.Image = source.ImageIndex.Image;
        ImageIndex.Up = source.ImageIndex.Up;
        ImageIndex.Down = source.ImageIndex.Down;
    }

    protected virtual void DoPaint() { }
    public virtual bool CanDraw() => Visible;
    public virtual bool InRange(int x, int y) => Visible && VisibleRect.Contains(x, y);
    public virtual void Paint() { }
    public virtual void MouseDown(DxMouseButton button, int x, int y) { }
    public virtual void MouseMove(int x, int y) { }
    public virtual void MouseUp(DxMouseButton button, int x, int y) { }

    public virtual void Resize(int width, int height)
    {
        Width = width;
        Height = height;
    }

    public virtual void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (DxControl child in _controls.ToArray()) child.Dispose();
        _controls.Clear();
        if (Owner is { } owner)
        {
            owner.RemoveOwnedControl(this);
            Owner = null;
        }
        GC.SuppressFinalize(this);
    }
}

public sealed class DxTabSheet : DxControl
{
    private bool _tabVisible = true;

    public DxTabSheet(DxPageControl? owner = null) : base(owner)
    {
        AutoSize = false;
        OwnerMove = true;
        Caption = Name;
        CaptionColor = new DxCaptionColor();
        TabOrder = GetMaxTabOrder() + 1;
        if (owner is not null) owner.AddTabSheet(this);
    }

    public DxCaptionColor CaptionColor { get; }
    public int OffSetX { get; set; }
    public int OffSetY { get; set; }
    public bool TabVisible
    {
        get => _tabVisible;
        set
        {
            if (_tabVisible == value) return;
            _tabVisible = value;
            Visible = value;
            if (Owner is DxPageControl page)
            {
                if (value) page.AddTabSheet(this);
                else page.RemoveTabSheet(this);
            }
        }
    }

    private int GetMaxTabOrder() => Owner?.Controls.OfType<DxTabSheet>()
        .Select(sheet => sheet.TabOrder).DefaultIfEmpty(0).Max() ?? 0;

    public override void Assign(DxControl source)
    {
        base.Assign(source);
        if (source is DxTabSheet sheet)
        {
            OffSetX = sheet.OffSetX;
            OffSetY = sheet.OffSetY;
            TabVisible = sheet.TabVisible;
            CaptionColor.Assign(sheet.CaptionColor);
        }
    }

    public override bool CanDraw() => _tabVisible && Owner is DxPageControl page &&
        ReferenceEquals(page.ActivePage, this) && base.CanDraw();

    public override bool InRange(int x, int y)
    {
        if (!_tabVisible || !VisibleRect.Contains(x, y)) return false;
        return OnInRealArea?.Invoke(this, x - VirtualRect.Left, y - VirtualRect.Top) ?? true;
    }

    public override void Paint()
    {
        DxRect visible = VisibleRect;
        if (visible.IsEmpty) return;
        DoPaint();
        if (Designing) Renderer?.DrawFrame(VirtualRect, visible);
        OnPaint?.Invoke(this);
        for (int i = ControlCount - 1; i >= 0; --i)
            if (this[i].Visible) this[i].Paint();
    }

    public override void Resize(int width, int height)
    {
        if (Owner is DxPageControl page)
        {
            Left = page.ClientLeft;
            Top = page.ClientTop;
            Width = page.ClientWidth;
            Height = page.ClientHeight;
        }
        else base.Resize(width, height);
    }

    public override void Dispose()
    {
        if (Owner is DxPageControl page)
        {
            page.RemoveTabSheet(this);
        }
        base.Dispose();
    }
}

public sealed class DxTabButtonMouseEventArgs : EventArgs
{
    public DxTabButtonMouseEventArgs(DxMouseButton button, int x, int y)
    { Button = button; X = x; Y = y; }
    public DxMouseButton Button { get; }
    public int X { get; }
    public int Y { get; }
}

public sealed class DxPageControl : DxControl
{
    private readonly object _criticalSection = new();
    private readonly List<DxTabSheet> _visiblePages = new();
    private bool[] _buttonDown = Array.Empty<bool>();
    private bool[] _buttonMove = Array.Empty<bool>();
    private DxControl? _activePage;
    private int _activePageIndex = -1;
    private int _clientLeft, _clientTop = 40, _clientWidth = 394, _clientHeight = 216;
    private int _buttonWidth = 48, _buttonHeight = 20;
    private bool _showButton = true, _drawButton = true;
    private DxTabPosition _tabPosition = DxTabPosition.Top;

    public DxPageControl(DxControl? owner = null) : base(owner)
    {
        Width = 394;
        Height = 230;
        OwnerMove = true;
    }

    private Action<DxPageControl>? _onTabSheetCreate;
    // Delphi publishes this callback but never raises it from Add; explicit
    // accessors retain subscription compatibility without an unused-event
    // warning in strict builds.
    public event Action<DxPageControl>? OnTabSheetCreate
    {
        add => _onTabSheetCreate += value;
        remove => _onTabSheetCreate -= value;
    }
#pragma warning disable CS0067 // Delphi exposes this callback; destruction intentionally does not raise it.
    public event Action<DxPageControl>? OnTabSheetDestroy;
#pragma warning restore CS0067
    public event Action<DxPageControl>? OnActivePageChange;
    public event EventHandler<DxTabButtonMouseEventArgs>? OnTabButtonMouseDown;

    public bool ShowButton
    {
        get => _showButton;
        set { if (_showButton != value) { _showButton = value; ReTabsize(Width, Height); } }
    }
    public bool DrawButton { get => _drawButton; set => _drawButton = value; }
    public int ClientLeft { get => _showButton ? _clientLeft : 0; set { if (_clientLeft != value) { _clientLeft = value; ReTabsize(Width, Height); } } }
    public int ClientTop { get => _showButton ? _clientTop : 0; set { if (_clientTop != value) { _clientTop = value; ReTabsize(Width, Height); } } }
    public int ClientWidth { get => _showButton ? _clientWidth : Width; set { if (_clientWidth != value) { _clientWidth = value; ReTabsize(Width, Height); } } }
    public int ClientHeight { get => _showButton ? _clientHeight : Height; set { if (_clientHeight != value) { _clientHeight = value; ReTabsize(Width, Height); } } }
    public DxTabPosition TabPosition
    {
        get => _tabPosition;
        set { if (_tabPosition != value) { _tabPosition = value; ReTabsize(Width, Height); } }
    }
    public int ActivePageIndex
    {
        get => _activePageIndex;
        set => SetActivePageIndex(value);
    }
    public DxControl? ActivePage
    {
        get => _activePage;
        set => SetActivePage(value);
    }
    public int ButtonWidth { get => _buttonWidth; set { if (_buttonWidth != value) { _buttonWidth = value; ReTabsize(Width, Height); } } }
    public int ButtonHeight { get => _buttonHeight; set { if (_buttonHeight != value) { _buttonHeight = value; ReTabsize(Width, Height); } } }
    public int OffSetX { get; set; }
    public int OffSetY { get; set; }
    public int CaptionOffsetX { get; set; }
    public int CaptionOffsetY { get; set; }
    public int DownCaptionOffsetX { get; set; }
    public int DownCaptionOffsetY { get; set; }
    public bool ReverseDrawButton { get; set; }
    public int PageCount => ControlCount;
    public IReadOnlyList<DxTabSheet> VisiblePages { get { lock (_criticalSection) return _visiblePages.ToArray(); } }

    public void Lock() => Monitor.Enter(_criticalSection);
    public void UnLock() => Monitor.Exit(_criticalSection);

    public void Clear()
    {
        Lock();
        try
        {
            while (ControlCount > 0) this[0].Dispose();
            _buttonDown = Array.Empty<bool>();
            _buttonMove = Array.Empty<bool>();
            _visiblePages.Clear();
            _activePage = null;
            _activePageIndex = -1;
        }
        finally { UnLock(); }
    }

    private void ClearButtonState()
    {
        Lock();
        try
        {
            _buttonDown = new bool[_visiblePages.Count];
            _buttonMove = new bool[_visiblePages.Count];
        }
        finally { UnLock(); }
    }

    public void AddTabSheet(DxTabSheet tabSheet)
    {
        ArgumentNullException.ThrowIfNull(tabSheet);
        Lock();
        try
        {
            if (!Controls.Contains(tabSheet)) AddOwnedControl(tabSheet);
            _visiblePages.Clear();
            _visiblePages.AddRange(Controls.OfType<DxTabSheet>().Where(page => page.TabVisible));
            tabSheet.Renderer ??= Renderer;
        }
        finally { UnLock(); }
    }

    public void RemoveTabSheet(DxTabSheet tabSheet)
    {
        ArgumentNullException.ThrowIfNull(tabSheet);
        Lock();
        try
        {
            _visiblePages.Remove(tabSheet);
            if (ReferenceEquals(ActivePage, tabSheet))
            {
                if (_visiblePages.Count > 0) SetActivePageIndex(0);
                else { _activePage = null; _activePageIndex = -1; }
            }
        }
        finally { UnLock(); }
    }

    public DxTabSheet Add()
    {
        var page = new DxTabSheet(this) { Designing = false, Renderer = Renderer };
        page.OnGetImage = OnGetImage;
        page.Left = _clientLeft;
        page.Top = _clientTop;
        page.Width = _clientWidth;
        page.Height = _clientHeight;
        // Delphi's TDxPageControl.Add creates the sheet but does not raise
        // OnTabSheetCreate; the callback is published for host code that
        // manages its own creation notifications.
        return page;
    }

    public void SetPageCount(int value) { /* Delphi property is read-only; retained for API compatibility. */ }

    private bool InButtonRange(int x, int y, DxRect rect)
    {
        if (!ShowButton) return false;
        return TabPosition switch
        {
            DxTabPosition.Top => y <= rect.Top + ButtonHeight && x >= rect.Left + OffSetX,
            DxTabPosition.Bottom => y >= rect.Bottom - ButtonHeight && x >= rect.Left + OffSetX,
            DxTabPosition.Left => x <= rect.Left + ButtonWidth && y >= rect.Top + OffSetY,
            DxTabPosition.Right => x >= rect.Right - ButtonWidth && y >= rect.Top + OffSetY,
            _ => false
        };
    }

    private void SetButtonState(int index, bool down)
    {
        bool[] state = down ? _buttonDown : _buttonMove;
        if (state.Length != _visiblePages.Count) state = new bool[_visiblePages.Count];
        Array.Clear(state);
        if (index >= 0 && index < state.Length) state[index] = true;
        if (down) _buttonDown = state;
        else _buttonMove = state;
    }

    private int SetButtonIndex(int x, int y, DxRect rect, bool down)
    {
        Lock();
        try
        {
            if (!InButtonRange(x, y, rect)) return -1;
            int index = TabPosition is DxTabPosition.Top or DxTabPosition.Bottom
                ? (ButtonWidth == 0 ? -1 : (x - rect.Left - OffSetX) / ButtonWidth)
                : (ButtonHeight == 0 ? -1 : (y - rect.Top - OffSetY) / ButtonHeight);
            if (index < 0 || index >= _visiblePages.Count) return -1;
            SetButtonState(index, down);
            return index;
        }
        finally { UnLock(); }
    }

    private bool ButtonState(bool[] state, int index) => index >= 0 && index < state.Length && state[index];

    public override bool InRange(int x, int y)
    {
        if (!VisibleRect.Contains(x, y)) return false;
        return OnInRealArea?.Invoke(this, x - VirtualRect.Left, y - VirtualRect.Top) ?? true;
    }

    public override void MouseDown(DxMouseButton button, int x, int y)
    {
        if (button == DxMouseButton.Left && ShowButton)
        {
            int index = SetButtonIndex(x, y, VirtualRect, down: true);
            if (index >= 0)
            {
                ActivePageIndex = index;
                OnTabButtonMouseDown?.Invoke(this, new DxTabButtonMouseEventArgs(button, x, y));
            }
        }
        base.MouseDown(button, x, y);
    }

    public override void MouseMove(int x, int y)
    {
        if (ShowButton) SetButtonIndex(x, y, VirtualRect, down: false);
        base.MouseMove(x, y);
    }

    public override void MouseUp(DxMouseButton button, int x, int y)
    {
        ClearButtonState();
        base.MouseUp(button, x, y);
    }

    public override void Paint()
    {
        DxRect visible = VisibleRect;
        if (visible.IsEmpty) return;
        DoPaint();
        if (Designing) Renderer?.DrawFrame(VirtualRect, visible);
        OnStartPaint?.Invoke(this);
        if (OnPaint is not null) OnPaint(this);
        else if (ShowButton && DrawButton)
        {
            Lock();
            try
            {
                IEnumerable<int> order = ReverseDrawButton
                    ? Enumerable.Range(0, _visiblePages.Count).Reverse()
                    : Enumerable.Range(0, _visiblePages.Count);
                foreach (int index in order)
                    if (index != ActivePageIndex) DrawTabSheetButton(_visiblePages[index], index);
                if (ActivePageIndex >= 0 && ActivePageIndex < _visiblePages.Count)
                    DrawTabSheetButton(_visiblePages[ActivePageIndex], ActivePageIndex);
            }
            finally { UnLock(); }
        }
        OnStopPaint?.Invoke(this);
        DxControl? page;
        Lock();
        try { page = _activePage; }
        finally { UnLock(); }
        page?.Paint();
    }

    private void DrawTabSheetButton(DxTabSheet page, int index)
    {
        DxRect virtualRect = VirtualRect;
        IReadOnlyList<DxTexture?>? images = page.ImageIndex.Image;
        if (images is not null)
        {
            int faceIndex = index == ActivePageIndex
                ? (page.ImageIndex.Down < 0 && page.ImageIndex.Up >= 0 ? page.ImageIndex.Up : page.ImageIndex.Down)
                : page.ImageIndex.Up;
            if (faceIndex >= 0 && faceIndex < images.Count && images[faceIndex] is { } texture)
            {
                DxRect imageRect = TabPosition switch
                {
                    DxTabPosition.Top => DxRect.FromXYWH(virtualRect.Left + index * ButtonWidth + OffSetX + page.OffSetX + (ButtonWidth - texture.Width) / 2,
                        virtualRect.Top + page.OffSetY + (ButtonHeight - texture.Height) / 2, texture.Width, texture.Height),
                    DxTabPosition.Bottom => DxRect.FromXYWH(virtualRect.Left + index * ButtonWidth + OffSetX + page.OffSetX + (ButtonWidth - texture.Width) / 2,
                        virtualRect.Top + Height - ButtonHeight + page.OffSetY + (ButtonHeight - texture.Height) / 2, texture.Width, texture.Height),
                    DxTabPosition.Left => DxRect.FromXYWH(virtualRect.Left + page.OffSetX + (ButtonWidth - texture.Width) / 2,
                        virtualRect.Top + index * ButtonHeight + OffSetY + page.OffSetY + (ButtonHeight - texture.Height) / 2, texture.Width, texture.Height),
                    _ => DxRect.FromXYWH(virtualRect.Left + Width - ButtonWidth + page.OffSetX + (ButtonWidth - texture.Width) / 2,
                        virtualRect.Top + index * ButtonHeight + OffSetY + page.OffSetY + (ButtonHeight - texture.Height) / 2, texture.Width, texture.Height)
                };
                Renderer?.DrawImage(imageRect, texture);
            }
        }

        if (page.Caption.Length == 0 || Renderer is null) return;
        DxRect textRect = TabPosition switch
        {
            DxTabPosition.Top => DxRect.FromXYWH(index * ButtonWidth + OffSetX + page.OffSetX, page.OffSetY, ButtonWidth, ButtonHeight),
            DxTabPosition.Bottom => DxRect.FromXYWH(index * ButtonWidth + OffSetX + page.OffSetX, Height - ButtonHeight + page.OffSetY, ButtonWidth, ButtonHeight),
            DxTabPosition.Left => DxRect.FromXYWH(page.OffSetX, index * ButtonHeight + OffSetY + page.OffSetY, ButtonWidth, ButtonHeight),
            _ => DxRect.FromXYWH(Width - ButtonWidth + page.OffSetX, index * ButtonHeight + OffSetY + page.OffSetY, ButtonWidth, ButtonHeight)
        };
        textRect = textRect.Offset(virtualRect.Left, virtualRect.Top);
        bool active = index == ActivePageIndex;
        DxFontSpec font = active || ButtonState(_buttonDown, index)
            ? page.CaptionColor.Down
            : ButtonState(_buttonMove, index) ? page.CaptionColor.Hot : page.CaptionColor.Up;
        int offsetX = active ? DownCaptionOffsetX : CaptionOffsetX;
        int offsetY = active ? DownCaptionOffsetY : CaptionOffsetY;
        DxSize measured = Renderer.MeasureCaption(page.Caption, font);
        int textWidth = measured.Width, textHeight = measured.Height;
        if (font.Bold) { textWidth += 2; textHeight += 2; }
        DxRect layout = DxRect.FromXYWH(textRect.Left, textRect.Top,
            Math.Min(textWidth, ButtonWidth), Math.Min(textHeight, ButtonHeight));
        Renderer.DrawCaption(page.Caption, font, layout, virtualRect, textRect, offsetX, offsetY);
    }

    private void SetActivePageIndex(int value)
    {
        if (value >= 0 && value < _visiblePages.Count)
        {
            _activePageIndex = value;
            foreach (DxTabSheet page in Controls.OfType<DxTabSheet>()) page.Visible = false;
            Lock();
            try
            {
                SetButtonState(value, down: true);
                _activePage = _visiblePages[value];
                _activePage.Visible = true;
            }
            finally { UnLock(); }
            OnActivePageChange?.Invoke(this);
        }
        else if (ControlCount == 0)
        {
            _activePageIndex = -1;
            _activePage = null;
        }
    }

    private void SetActivePage(DxControl? value)
    {
        if (ReferenceEquals(_activePage, value)) return;
        if (value is not null && ReferenceEquals(value.Owner, this))
        {
            int index = value is DxTabSheet tabSheet ? _visiblePages.IndexOf(tabSheet) : -1;
            if (index >= 0) ActivePageIndex = index;
            else
            {
                Lock();
                try
                {
                    _activePage = value;
                    foreach (DxTabSheet page in Controls.OfType<DxTabSheet>()) page.Visible = false;
                    _activePage.Visible = true;
                }
                finally { UnLock(); }
            }
        }
        else if (ControlCount == 0) _activePage = value;
    }

    private void ReTabsize(int width, int height)
    {
        if (ShowButton)
        {
            switch (TabPosition)
            {
                case DxTabPosition.Top: _clientLeft = 0; _clientTop = ButtonHeight; _clientWidth = width; _clientHeight = height - ButtonHeight; break;
                case DxTabPosition.Bottom: _clientLeft = 0; _clientTop = 0; _clientWidth = width; _clientHeight = height - ButtonHeight; break;
                case DxTabPosition.Left: _clientLeft = ButtonWidth; _clientTop = 0; _clientWidth = width - ButtonWidth; _clientHeight = height; break;
                case DxTabPosition.Right: _clientLeft = 0; _clientTop = 0; _clientWidth = width - ButtonWidth; _clientHeight = height; break;
            }
        }
        else { _clientLeft = 0; _clientTop = 0; _clientWidth = width; _clientHeight = height; }
        foreach (DxControl control in Controls)
        {
            control.Left = _clientLeft;
            control.Top = _clientTop;
            control.Width = _clientWidth;
            control.Height = _clientHeight;
        }
        SetActivePageIndex(_activePageIndex);
    }

    public override void Resize(int width, int height)
    {
        base.Resize(width, height);
        ReTabsize(width, height);
    }

    public override void Dispose()
    {
        Clear();
        base.Dispose();
    }
}
