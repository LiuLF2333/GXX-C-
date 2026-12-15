using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;
using GameOfGeeM2.CSharp.ClientHge.DxComponent.RecoveredSlices;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent.ComboBox;

/// <summary>Font value used by the HGE combo-box renderer.</summary>
public sealed record DxComboBoxFont(string Name, int Size, int Style, bool Bold, int Color);

public sealed class DxComboBoxFontSet
{
    private const int DelphiWhite = 0x00FFFFFF;
    private const int DelphiButtonFace = unchecked((int)0x8000000F);

    // TDxCaptionColor.Create builds each state from TDxFont.Create, then sets all
    // states bold and uses clBtnFace only for Disabled.
    public DxComboBoxFont Up { get; set; } = new(string.Empty, 9, 0, true, DelphiWhite);
    public DxComboBoxFont Hot { get; set; } = new(string.Empty, 9, 0, true, DelphiWhite);
    public DxComboBoxFont Down { get; set; } = new(string.Empty, 9, 0, true, DelphiWhite);
    public DxComboBoxFont Checked { get; set; } = new(string.Empty, 9, 0, true, DelphiWhite);
    public DxComboBoxFont Disabled { get; set; } = new(string.Empty, 9, 0, true, DelphiButtonFace);

    public DxComboBoxFont For(bool enabled, bool mouseDown, bool mouseMove) => !enabled
        ? Disabled
        : mouseDown ? Down : mouseMove ? Hot : Up;
}

/// <summary>Glyph row metrics returned by the original HGEFont.GetImageInfos call.</summary>
public readonly record struct DxComboBoxGlyphLine(int Width, int Height, object? GlyphData = null);

/// <summary>Renderer bridge for HGE fonts and canvas operations used by TDxComboBox.Paint.</summary>
public interface IDxComboBoxRenderer
{
    bool Enabled { get; }
    bool Transparent { get; }
    bool MouseDowned { get; }
    bool MouseMoveed { get; }
    bool DrawBorder { get; }
    int BackgroundColor { get; }
    DxComboBoxFontSet BorderFonts { get; }
    void DoPaint();
    void RaisePaint(TDxComboBox sender);
    void FillRect(Rectangle rectangle, int color);
    void FrameRect(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, int color);
    DxComboBoxFont? FindFont(DxComboBoxFont font);
    IReadOnlyList<DxComboBoxGlyphLine> GetImageInfos(DxComboBoxFont font, string text);
    int TextHeight(DxComboBoxFont font, string sample);
    void DrawCaption(DxComboBoxFont font, IReadOnlyList<DxComboBoxGlyphLine> lines,
        Rectangle destination, Rectangle clip, Rectangle virtualRect);
    void FillTriangle(Point p1, Point p2, Point p3, int color1, int color2, int color3);
    void BaseMouseDown(MouseButton button, int shift, int x, int y);
}

public enum MouseButton { Left, Right, Middle, None }

/// <summary>
/// Popup contract corresponding to TDxPopupMenu. Its concrete owner, focus and message-pump
/// semantics remain in the Delphi/HGE host; this port preserves the combo's geometry and
/// selection protocol without substituting a WinForms or GDI popup.
/// </summary>
public interface IDxComboPopupMenu
{
    IList<string> Items { get; }
    int ItemIndex { get; set; }
    bool Visible { get; set; }
    int Height { get; }
    int RootHeight { get; }
    int Left { get; set; }
    int Top { get; set; }
    int Width { get; set; }
    event Action<int, int>? Clicked;
    void SetOwner(TDxComboBox? owner);
}

/// <summary>
/// Renderer-neutral state and behavior port of Delphi TDxComboBox. The source uses a custom
/// TDxPopupMenu, TextureFonts and HGECanvas. These are supplied as explicit host contracts.
/// </summary>
public sealed class TDxComboBox : IDisposable
{
    private readonly IDxComboBoxRenderer _renderer;
    private readonly ObservableCollection<string> _items = new();
    private IDxComboPopupMenu? _popupMenu;
    private string _caption = string.Empty;
    private int _itemIndex = -1;
    private bool _disposed;
    private int _width = 200;
    private int _height = 20;
    private int _left;
    private int _top;
    private bool _updatingItems;

    public TDxComboBox(IDxComboBoxRenderer renderer, IDxComboPopupMenu popupMenu,
        Rectangle initialRect = default)
    {
        _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
        _items.CollectionChanged += (_, _) => { if (!_updatingItems) ItemChange(); };
        _popupMenu = popupMenu ?? throw new ArgumentNullException(nameof(popupMenu));
        if (!initialRect.IsEmpty)
        {
            _left = initialRect.Left;
            _top = initialRect.Top;
            _width = initialRect.Width;
            _height = initialRect.Height;
        }
        Rect = new Rectangle(_left, _top, _width, _height);
        TextColor = new DxComboBoxFontSet();
        ButtonColor = _renderer.BorderFonts.Up.Color;
        ShowButton = true;
        popupMenu.SetOwner(this);
        popupMenu.Visible = false;
        popupMenu.ItemIndex = -1;
        popupMenu.Clicked += PopupMenuClick;
    }

    public event Action<TDxComboBox>? OnSelect;

    public string Name { get; set; } = string.Empty;
    public Rectangle Rect { get; private set; }
    public Rectangle VisibleRect { get; set; }
    public bool ShowButton { get; set; } = true;
    public bool Transparent { get; set; } = true;
    public bool DrawBorder { get; set; } = true;
    public int ButtonColor { get; set; }
    public DxComboBoxFontSet TextColor { get; }
    public ObservableCollection<string> Items => _items;
    public IDxComboPopupMenu? PopupMenu
    {
        get => _popupMenu;
        set
        {
            if (ReferenceEquals(_popupMenu, value)) return;
            if (_popupMenu is not null)
            {
                _popupMenu.Clicked -= PopupMenuClick;
                _popupMenu.SetOwner(null);
            }
            _popupMenu = value;
            if (_popupMenu is not null)
            {
                _popupMenu.SetOwner(this);
                _popupMenu.Clicked += PopupMenuClick;
                _popupMenu.Items.Clear();
                foreach (string item in _items) _popupMenu.Items.Add(item);
            }
        }
    }

    /// <summary>The Delphi published Text property maps directly to Caption.</summary>
    public string Text { get => _caption; set => _caption = value ?? string.Empty; }
    public string Caption { get => _caption; set => _caption = value ?? string.Empty; }
    public int ItemIndex
    {
        get => _itemIndex;
        set => SetItemIndex(value);
    }

    public int Left => Rect.Left;
    public int Top => Rect.Top;
    public int Width => Rect.Width;
    public int Height => Rect.Height;

    public void SetItems(IEnumerable<string>? items)
    {
        ThrowIfDisposed();
        _updatingItems = true;
        try
        {
            _items.Clear();
            if (items is not null)
                foreach (string item in items) _items.Add(item ?? string.Empty);
        }
        finally { _updatingItems = false; }
        ItemChange();
    }

    private void SetItemIndex(int value)
    {
        if (_itemIndex == value) return;
        _itemIndex = value;
        // This follows the active Delphi behavior: the menu must already have copied Items.
        if (value >= 0 && _popupMenu is not null && value < _popupMenu.Items.Count)
            _caption = _popupMenu.Items[value];
        else
            _caption = string.Empty;
    }

    private void PopupMenuClick(int x, int y)
    {
        if (_popupMenu is not null)
        {
            _itemIndex = _popupMenu.ItemIndex;
            if (_popupMenu.ItemIndex >= 0 && _popupMenu.ItemIndex < _popupMenu.Items.Count)
                _caption = _popupMenu.Items[_popupMenu.ItemIndex];
        }
        OnSelect?.Invoke(this);
    }

    /// <summary>Equivalent to the source's TDxControl mouse-down override.</summary>
    public void MouseDown(MouseButton button, int shift, int x, int y)
    {
        ThrowIfDisposed();
        if (ShowButton && _popupMenu is not null)
        {
            PositionPopup();
            _popupMenu.ItemIndex = -1;
            _popupMenu.Visible = true;
        }
        _renderer.BaseMouseDown(button, shift, x, y);
    }

    /// <summary>Apply a resized/moved virtual rectangle, preserving Delphi's 16 px minimum.</summary>
    public void Resize(Rectangle newRect)
    {
        ThrowIfDisposed();
        int width = Math.Max(16, newRect.Width);
        int height = Math.Max(16, newRect.Height);
        Rect = new Rectangle(newRect.Left, newRect.Top, width, height);
        _left = Rect.Left;
        _top = Rect.Top;
        _width = width;
        _height = height;
        if (_popupMenu is { Visible: true })
        {
            PositionPopup();
            _popupMenu.Visible = true;
        }
    }

    private void ItemChange()
    {
        if (_popupMenu is null) return;
        _popupMenu.Items.Clear();
        foreach (string item in _items) _popupMenu.Items.Add(item);
        if (_popupMenu.Visible)
        {
            PositionPopup();
            // Source behavior intentionally closes an open list after its item set changes.
            _popupMenu.Visible = false;
        }
    }

    private void PositionPopup()
    {
        if (_popupMenu is null) return;
        _popupMenu.Top = Rect.Bottom + _popupMenu.Height > _popupMenu.RootHeight
            ? Rect.Top - _popupMenu.Height
            : Rect.Bottom;
        _popupMenu.Left = Rect.Left;
        _popupMenu.Width = Rect.Width;
    }

    public void Paint()
    {
        ThrowIfDisposed();
        Rectangle visible = VisibleRect;
        if (visible.Bottom <= visible.Top || visible.Right <= visible.Left) return;

        Rectangle virtualRect = Rect;
        _renderer.DoPaint();
        _renderer.RaisePaint(this);
        if (!Transparent)
            _renderer.FillRect(visible, _renderer.BackgroundColor);

        DxComboBoxFont borderFont = _renderer.BorderFonts.For(
            _renderer.Enabled, _renderer.MouseDowned, _renderer.MouseMoveed);
        if (DrawBorder)
        {
            Rectangle paintRect = virtualRect;
            _renderer.FrameRect(paintRect, virtualRect, visible, borderFont.Color);
            if (borderFont.Bold)
            {
                paintRect.Inflate(-1, -1);
                if (paintRect.Width > 0 && paintRect.Height > 0)
                    _renderer.FrameRect(paintRect, virtualRect, visible, borderFont.Color);
            }
        }

        DxComboBoxFont textFont = TextColor.For(_renderer.Enabled,
            _renderer.MouseDowned, _renderer.MouseMoveed);
        if (_renderer.FindFont(textFont) is { } resolved)
        {
            IReadOnlyList<DxComboBoxGlyphLine> lines = _renderer.GetImageInfos(resolved, _caption);
            int textWidth = 0;
            int textHeight = 0;
            foreach (DxComboBoxGlyphLine line in lines)
            {
                textWidth = Math.Max(textWidth, line.Width);
                textHeight += line.Height <= 0 ? _renderer.TextHeight(resolved, "0") : line.Height;
            }

            Rectangle textRect = Wave9_044_DxComboBoxTextViewportPolicy.Get(virtualRect, ShowButton);
            Rectangle textDestination = new(textRect.Left, virtualRect.Top, textWidth, textHeight);
            // Delphi passes ShortRect(visible, textRect) directly. Unlike
            // Rectangle.Intersect, this preserves the computed edge order for
            // fully disjoint rectangles, which the renderer observes in its clip.
            Rectangle clipped = ShortRect(visible, textRect);
            _renderer.DrawCaption(resolved, lines, textDestination, clipped, textRect);
        }

        if (ShowButton)
        {
            Rectangle button = new(virtualRect.Left + virtualRect.Width - 14,
                virtualRect.Top + (virtualRect.Height - 6) / 2, 14, virtualRect.Height);
            Point first;
            Point second;
            Point third;
            if (_renderer.MouseDowned)
            {
                first = new Point(button.Left + 2, button.Top + 1);
                second = new Point(button.Left + 10, button.Top + 1);
                third = new Point(button.Left + 6, button.Top + 7);
            }
            else
            {
                first = new Point(button.Left + 2, button.Top);
                second = new Point(button.Left + 10, button.Top);
                third = new Point(button.Left + 6, button.Top + 6);
            }
            _renderer.FillTriangle(first, second, third, ButtonColor, ButtonColor, ButtonColor);
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(TDxComboBox));
    }

    private static Rectangle ShortRect(Rectangle first, Rectangle second) => Rectangle.FromLTRB(
        Math.Max(first.Left, second.Left), Math.Max(first.Top, second.Top),
        Math.Min(first.Right, second.Right), Math.Min(first.Bottom, second.Bottom));

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_popupMenu is not null)
        {
            _popupMenu.Clicked -= PopupMenuClick;
            _popupMenu.SetOwner(null);
            _popupMenu.Visible = false;
            _popupMenu = null;
        }
        _items.Clear();
        OnSelect = null;
    }
}
