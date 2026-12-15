using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>One logical Delphi TDxItemMenu entry.</summary>
public sealed class DxPopupMenuItem
{
    internal DxPopupMenuItem(string text, object? value)
    {
        Text = text;
        Value = value;
        Enabled = text != "-";
        Visible = true;
    }

    public string Text { get; internal set; }
    public object? Value { get; }
    public bool Enabled { get; set; }
    public bool Visible { get; set; }
    public bool Checked { get; set; }
}

/// <summary>
/// Owns the metadata records that Delphi stores behind TStringList.Objects. Mutations notify
/// the popup so it can resize just as TStringList.OnChange did in the source unit.
/// </summary>
public sealed class TDxItemMenuList : IDisposable
{
    private readonly List<DxPopupMenuItem> _items = new();
    private bool _disposed;
    private int _updateDepth;
    private bool _changedWhileUpdating;

    public event Action? Changed;
    public int Count { get { ThrowIfDisposed(); return _items.Count; } }
    public string this[int index] { get { ThrowIfDisposed(); return _items[index].Text; } }
    public DxPopupMenuItem GetItem(int index) { ThrowIfDisposed(); return _items[index]; }
    public bool Enabled(int index) => GetItem(index).Enabled;
    public void SetEnabled(int index, bool value) => Mutate(index, item => item.Enabled = value);
    public bool Visible(int index) => GetItem(index).Visible;
    public void SetVisible(int index, bool value) => Mutate(index, item => item.Visible = value);
    public bool Checked(int index) => GetItem(index).Checked;
    public void SetChecked(int index, bool value) => Mutate(index, item => item.Checked = value);

    public int AddObject(string text, object? value = null)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(text);
        _items.Add(new DxPopupMenuItem(text, value));
        ChangedCore();
        return _items.Count - 1;
    }

    public void AddStrings(IEnumerable<(string Text, object? Value)> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        BeginUpdate();
        try
        {
            foreach ((string text, object? value) in values) AddObject(text, value);
        }
        finally { EndUpdate(); }
    }

    public void Assign(TDxItemMenuList source)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(source);
        if (ReferenceEquals(source, this)) return;
        BeginUpdate();
        try
        {
            Clear();
            for (int i = 0; i < source.Count; i++)
            {
                DxPopupMenuItem item = source.GetItem(i);
                int index = AddObject(item.Text, item.Value);
                _items[index].Enabled = item.Enabled;
                _items[index].Visible = item.Visible;
                _items[index].Checked = item.Checked;
            }
        }
        finally { EndUpdate(); }
    }

    public void Clear()
    {
        ThrowIfDisposed();
        if (_items.Count == 0) return;
        _items.Clear();
        ChangedCore();
    }

    public void Delete(int index)
    {
        ThrowIfDisposed();
        _items.RemoveAt(index);
        ChangedCore();
    }

    public void BeginUpdate() { ThrowIfDisposed(); _updateDepth++; }
    public void EndUpdate()
    {
        ThrowIfDisposed();
        if (_updateDepth == 0) throw new InvalidOperationException("EndUpdate has no matching BeginUpdate.");
        _updateDepth--;
        if (_updateDepth == 0 && _changedWhileUpdating)
        {
            _changedWhileUpdating = false;
            Changed?.Invoke();
        }
    }

    private void Mutate(int index, Action<DxPopupMenuItem> mutation)
    {
        ThrowIfDisposed();
        DxPopupMenuItem item = _items[index];
        mutation(item);
    }

    private void ChangedCore()
    {
        if (_updateDepth > 0) _changedWhileUpdating = true;
        else Changed?.Invoke();
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
    public void Dispose()
    {
        if (_disposed) return;
        _items.Clear();
        Changed = null;
        _disposed = true;
    }
}

/// <summary>Host bridge for owner, focus, active-menu, and child-control lifecycle.</summary>
public interface IDxPopupMenuHost
{
    bool Designing { get; }
    int CurrentFontHeight { get; }
    int RootHeight { get; }
    bool HasPopupMenu { get; }
    bool OwnerIsPopupMenu { get; }
    void BringToFront();
    void SetFocus();
    void FocusPopupMenu();
    void SetActiveMenu(TDxPopupMenu? menu);
    void ClearActiveMenu(TDxPopupMenu menu);
    void SetOwnerVisible(bool visible);
    void PaintVisibleChildren();
}

public enum DxPopupMenuTextState { Normal, Hot, Disabled }
public enum DxPopupMenuBorderState { Normal, Hot, Down, Disabled }
public enum DxPopupMenuDrawKind { Background, ItemSelection, ItemText, Separator, Border }
public delegate void DxPopupMenuMouseMoveEvent(TDxPopupMenu sender, uint shift, int x, int y);
public delegate void DxPopupMenuKeyEvent(TDxPopupMenu sender, ref ushort key, uint shift);
public delegate void DxPopupMenuKeyPressEvent(TDxPopupMenu sender, ref char key);

/// <summary>A renderer-neutral drawing operation. Rectangles use the original HGE virtual coordinates.</summary>
public readonly record struct DxPopupMenuDrawCommand(
    DxPopupMenuDrawKind Kind, Rectangle Rectangle, string? Text, int Color, byte Alpha,
    int VisibleIndex, int ItemIndex, DxPopupMenuTextState TextState, bool Bold = false)
{
    public Rectangle TextRectangle { get; init; }
    public Rectangle ClipRectangle { get; init; }
}

/// <summary>HGE canvas/font adapter; text clipping and glyph rasterization stay with the original renderer.</summary>
public interface IDxPopupMenuRenderer
{
    bool Enabled { get; }
    bool MouseDowned { get; }
    bool MouseMoveed { get; }
    void BeforePaint();
    bool HasFont(DxPopupMenuTextState state);
    Size MeasureText(DxPopupMenuTextState state, string text);
    int TextHeight(DxPopupMenuTextState state, string sample);
    void Draw(DxPopupMenuDrawCommand command, Rectangle virtualRect, Rectangle visibleRect);
}

/// <summary>
/// Renderer-neutral behavioral port of TDxPopupMenu. Source has no arrow-key navigation
/// override: key events are forwarded to assigned handlers and selection remains unchanged.
/// </summary>
public sealed class TDxPopupMenu : IDisposable
{
    private readonly IDxPopupMenuHost _host;
    private readonly IDxPopupMenuRenderer _renderer;
    private TDxItemMenuList _items;
    private bool _disposed;
    private int _itemHeight = 20;
    private int _itemIndex = -1;
    private Rectangle _clientRect = new(0, 0, 150, 200);

    public TDxPopupMenu(IDxPopupMenuHost host, IDxPopupMenuRenderer renderer)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
        _items = new TDxItemMenuList();
        _items.Changed += ItemChange;
        ItemColor = new DxPopupMenuColors();
        Width = 150;
        Height = 200;
        BackgroundColor = unchecked((int)0x00FFFFFF);
        DrawBorder = true;
        SelectColor = unchecked((int)0x00FF0000); // Delphi clBlue (TColor is BGR).
        Alpha = 255;
        ItemColor.NormalColor = 0x000000;
        ItemColor.HotColor = 0xFFFFFF;
        ItemColor.DownColor = 0xFFFFFF;
        ItemColor.DisabledColor = 0x808080;
        ItemColor.BorderUpColor = ItemColor.BorderHotColor = ItemColor.BorderDownColor = ItemColor.BorderDisabledColor = 0x808080;
        ItemColor.NormalBold = ItemColor.HotBold = ItemColor.DownBold = ItemColor.DisabledBold = true;
        ItemColor.BorderUpBold = ItemColor.BorderHotBold = ItemColor.BorderDownBold = ItemColor.BorderDisabledBold = false;
    }

    public event Action<TDxPopupMenu, int, int>? OnClick;
    public event DxPopupMenuMouseMoveEvent? OnMouseMove;
    public event DxPopupMenuKeyEvent? OnKeyDown;
    public event DxPopupMenuKeyPressEvent? OnKeyPress;
    public event DxPopupMenuKeyEvent? OnKeyUp;

    public int Left { get => _clientRect.Left; set => SetRect(Rectangle.FromLTRB(value, Top, value + Width, Bottom)); }
    public int Top { get => _clientRect.Top; set => SetRect(Rectangle.FromLTRB(Left, value, Right, value + Height)); }
    public int Width { get => _clientRect.Width; set => SetRect(Rectangle.FromLTRB(Left, Top, Left + value, Bottom)); }
    public int Height { get => _clientRect.Height; set => SetRect(Rectangle.FromLTRB(Left, Top, Right, Top + value)); }
    public int Right => _clientRect.Right;
    public int Bottom => _clientRect.Bottom;
    public Rectangle ClientRect => _clientRect;
    public Rectangle VirtualRect { get; set; } = new(0, 0, 150, 200);
    public Rectangle VisibleRect { get; set; } = new(0, 0, 150, 200);
    public bool Visible { get; private set; }
    public bool Designing => _host.Designing;
    public bool DrawBorder { get; set; }
    public int BackgroundColor { get; set; }
    public int SelectColor { get; set; }
    public byte Alpha { get; set; }
    public DxPopupMenuColors ItemColor { get; }
    public TDxItemMenuList Items
    {
        get => _items;
        set
        {
            ThrowIfDisposed();
            ArgumentNullException.ThrowIfNull(value);
            if (ReferenceEquals(_items, value)) return;
            _items.Assign(value);
        }
    }
    public int ItemHeight
    {
        get => _itemHeight;
        set { ThrowIfDisposed(); _itemHeight = Math.Max(value, _host.CurrentFontHeight); }
    }
    public int ItemIndex
    {
        get => _itemIndex;
        set { ThrowIfDisposed(); _itemIndex = value; if (_itemIndex >= ItemCount) _itemIndex = -1; }
    }
    public int ItemCount
    {
        get
        {
            ThrowIfDisposed();
            int count = 0;
            for (int i = 0; i < _items.Count; i++) if (_items.Visible(i)) count++;
            return count;
        }
    }

    public void AddStrings(IEnumerable<(string Text, object? Value)> values) => _items.AddStrings(values);
    public void SetItems(TDxItemMenuList value) => Items = value;

    public void Show()
    {
        ThrowIfDisposed();
        Visible = true;
        Rectangle newRect = ClientRect;
        DoResize(ref newRect);
        _clientRect = newRect;
        VirtualRect = newRect;
        BringToFrontAndFocus();
        _host.SetActiveMenu(this);
    }

    public void Hide()
    {
        ThrowIfDisposed();
        Visible = false;
        if (_host.OwnerIsPopupMenu) _host.SetOwnerVisible(false);
        _host.ClearActiveMenu(this);
    }

    public void Close() => Hide();

    private void BringToFrontAndFocus()
    {
        _host.BringToFront();
        _host.SetFocus();
    }

    public void Resize(Rectangle newRect)
    {
        ThrowIfDisposed();
        _clientRect = newRect;
        VirtualRect = newRect;
        Rectangle adjusted = newRect;
        DoResize(ref adjusted);
        _clientRect = adjusted;
        VirtualRect = adjusted;
    }

    private void DoResize(ref Rectangle rect)
    {
        if (Designing && ItemCount == 0) return;
        rect.Height = ItemCount * ItemHeight + 6;
    }

    private void ItemChange()
    {
        if (Designing && ItemCount == 0) return;
        _clientRect.Height = ItemCount * ItemHeight + 6;
        VirtualRect = _clientRect;
    }

    public void MouseMove(uint shift, int x, int y)
    {
        ThrowIfDisposed();
        OnMouseMove?.Invoke(this, shift, x, y);
        int selected = (y - VirtualRect.Top) / ItemHeight;
        ItemIndex = selected >= ItemCount ? -1 : selected;
    }

    public void Click(int x, int y)
    {
        ThrowIfDisposed();
        if (_itemIndex >= 0 && _itemIndex < ItemCount && _items.Enabled(_itemIndex) && _items.Visible(_itemIndex))
        {
            if (!Designing)
            {
                if (_host.HasPopupMenu) _host.FocusPopupMenu();
                Close();
            }
        }
        OnClick?.Invoke(this, x, y);
    }

    public void KeyDown(ref ushort key, uint shift)
    {
        ThrowIfDisposed();
        OnKeyDown?.Invoke(this, ref key, shift);
    }

    public void KeyPress(ref char key)
    {
        ThrowIfDisposed();
        OnKeyPress?.Invoke(this, ref key);
    }

    public void KeyUp(ref ushort key, uint shift)
    {
        ThrowIfDisposed();
        OnKeyUp?.Invoke(this, ref key, shift);
    }

    public IReadOnlyList<DxPopupMenuDrawCommand> BuildPaintPlan()
    {
        ThrowIfDisposed();
        if (VisibleRect.Height <= 0 || VisibleRect.Width <= 0) return Array.Empty<DxPopupMenuDrawCommand>();
        List<DxPopupMenuDrawCommand> commands = new();
        if (ItemCount > 0)
            commands.Add(new DxPopupMenuDrawCommand(DxPopupMenuDrawKind.Background, VirtualRect, null,
                BackgroundColor, Alpha, -1, -1, DxPopupMenuTextState.Normal));

        int visibleIndex = 0;
        for (int index = 0; index < _items.Count; index++)
        {
            if (!_items.Visible(index)) continue;
            Rectangle itemRect = new(VirtualRect.Left + 3, VirtualRect.Top + 3 + visibleIndex * ItemHeight,
                Math.Max(0, Width - 6), ItemHeight);
            bool selected = _itemIndex == visibleIndex;
            DxPopupMenuTextState state = selected
                ? (_items.Enabled(index) ? DxPopupMenuTextState.Hot : DxPopupMenuTextState.Disabled)
                : (_items.Enabled(index) ? DxPopupMenuTextState.Normal : DxPopupMenuTextState.Disabled);

            if (_items[index] == "-")
            {
                int y = itemRect.Top + (itemRect.Bottom - itemRect.Top) / 2;
                commands.Add(new DxPopupMenuDrawCommand(DxPopupMenuDrawKind.Separator,
                    Rectangle.FromLTRB(itemRect.Left, y, itemRect.Right, y + 1), null,
                    ItemColor.BorderColorFor(DxPopupMenuBorderState.Normal), Alpha, visibleIndex, index, state));
            }
            else
            {
                if (selected && _renderer.HasFont(state))
                    commands.Add(new DxPopupMenuDrawCommand(DxPopupMenuDrawKind.ItemSelection, itemRect,
                        null, SelectColor, Alpha, visibleIndex, index, state));
                if (_renderer.HasFont(state))
                {
                    Size glyphSize = _renderer.MeasureText(state, _items[index]);
                    int glyphHeight = _renderer.TextHeight(state, "Pp");
                    int textTop = itemRect.Top + (ItemHeight - glyphHeight) / 2;
                    Rectangle textRect = new(itemRect.Left, textTop, glyphSize.Width, glyphHeight);
                    commands.Add(new DxPopupMenuDrawCommand(DxPopupMenuDrawKind.ItemText, itemRect,
                        _items[index], ItemColor.ColorFor(state), Alpha, visibleIndex, index, state,
                        ItemColor.BoldFor(state)) with
                    {
                        TextRectangle = textRect,
                        // Delphi's ReallyPaintRect/ShortRect keeps independently
                        // calculated edges even for a disjoint clip.  Rectangle.Intersect
                        // normalizes that case to Empty and loses the edge coordinates
                        // observed by the HGE renderer.
                        ClipRectangle = ShortRect(textRect, VisibleRect)
                    });
                }
            }
            visibleIndex++;
        }

        if (DrawBorder)
        {
            DxPopupMenuBorderState border = !_renderer.Enabled ? DxPopupMenuBorderState.Disabled
                : _renderer.MouseDowned ? DxPopupMenuBorderState.Down
                : _renderer.MouseMoveed ? DxPopupMenuBorderState.Hot
                : DxPopupMenuBorderState.Normal;
            bool bold = ItemColor.BorderBoldFor(border);
            commands.Add(new DxPopupMenuDrawCommand(DxPopupMenuDrawKind.Border, VirtualRect, null,
                ItemColor.BorderColorFor(border), Alpha, -1, -1, DxPopupMenuTextState.Normal, bold));
            if (bold)
                commands.Add(new DxPopupMenuDrawCommand(DxPopupMenuDrawKind.Border,
                    Rectangle.Inflate(VirtualRect, -1, -1), null, ItemColor.BorderColorFor(border), Alpha,
                    -1, -1, DxPopupMenuTextState.Normal, true));
        }
        return commands;
    }

    public void Paint()
    {
        ThrowIfDisposed();
        if (VisibleRect.Height <= 0 || VisibleRect.Width <= 0) return;
        _renderer.BeforePaint();
        foreach (DxPopupMenuDrawCommand command in BuildPaintPlan())
            _renderer.Draw(command, VirtualRect, VisibleRect);
        _host.PaintVisibleChildren();
    }

    private void SetRect(Rectangle value)
    {
        ThrowIfDisposed();
        _clientRect = value;
        VirtualRect = value;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private static Rectangle ShortRect(Rectangle first, Rectangle second) => Rectangle.FromLTRB(
        Math.Max(first.Left, second.Left),
        Math.Max(first.Top, second.Top),
        Math.Min(first.Right, second.Right),
        Math.Min(first.Bottom, second.Bottom));

    public void Dispose()
    {
        if (_disposed) return;
        Visible = false;
        _host.ClearActiveMenu(this);
        _items.Changed -= ItemChange;
        _items.Dispose();
        OnClick = null;
        OnMouseMove = null;
        OnKeyDown = null;
        OnKeyPress = null;
        OnKeyUp = null;
        _disposed = true;
    }
}

public sealed class DxPopupMenuColors
{
    public int NormalColor { get; set; } = 0x000000;
    public int HotColor { get; set; } = 0xFFFFFF;
    public int DownColor { get; set; } = 0xFFFFFF;
    public int DisabledColor { get; set; } = 0x808080;
    public bool NormalBold { get; set; } = true;
    public bool HotBold { get; set; } = true;
    public bool DownBold { get; set; } = true;
    public bool DisabledBold { get; set; } = true;
    public int BorderUpColor { get; set; } = 0x808080;
    public int BorderHotColor { get; set; } = 0x808080;
    public int BorderDownColor { get; set; } = 0x808080;
    public int BorderDisabledColor { get; set; } = 0x808080;
    public bool BorderUpBold { get; set; }
    public bool BorderHotBold { get; set; }
    public bool BorderDownBold { get; set; }
    public bool BorderDisabledBold { get; set; }

    public int ColorFor(DxPopupMenuTextState state) => state switch
    {
        DxPopupMenuTextState.Hot => HotColor,
        DxPopupMenuTextState.Disabled => DisabledColor,
        _ => NormalColor
    };

    public bool BoldFor(DxPopupMenuTextState state) => state switch
    {
        DxPopupMenuTextState.Hot => HotBold,
        DxPopupMenuTextState.Disabled => DisabledBold,
        _ => NormalBold
    };

    public int BorderColorFor(DxPopupMenuBorderState state) => state switch
    {
        DxPopupMenuBorderState.Hot => BorderHotColor,
        DxPopupMenuBorderState.Down => BorderDownColor,
        DxPopupMenuBorderState.Disabled => BorderDisabledColor,
        _ => BorderUpColor
    };

    public bool BorderBoldFor(DxPopupMenuBorderState state) => state switch
    {
        DxPopupMenuBorderState.Hot => BorderHotBold,
        DxPopupMenuBorderState.Down => BorderDownBold,
        DxPopupMenuBorderState.Disabled => BorderDisabledBold,
        _ => BorderUpBold
    };
}
