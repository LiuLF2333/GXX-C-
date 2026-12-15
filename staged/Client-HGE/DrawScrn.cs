using System;
using System.Collections.Generic;
using System.Linq;

namespace GameOfGeeM2.CSharp.ClientHGE;

/// <summary>Small immutable rectangle used by the DrawScrn hint-window layout port.</summary>
public readonly record struct DrawScreenRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
    public static DrawScreenRect FromXYWH(int x, int y, int width, int height) =>
        new(x, y, unchecked(x + width), unchecked(y + height));
    public DrawScreenRect Offset(int dx, int dy) => new(
        unchecked(Left + dx), unchecked(Top + dy), unchecked(Right + dx), unchecked(Bottom + dy));
}

public enum DrawScreenTextAlignment
{
    Left = 0,
    Right = 1,
    Center = 2
}

public readonly record struct DrawScreenInsets(int Left, int Top, int Right, int Bottom);

/// <summary>Measurements and layout flags supplied by the parsed Delphi THintLines content.</summary>
public sealed record DrawScreenHintRow(
    object? Content,
    int Width,
    int ItemHeight,
    int MinimumWidth = 0,
    bool IsItemIconText = false,
    DrawScreenTextAlignment Alignment = DrawScreenTextAlignment.Left);

public readonly record struct DrawScreenHintPlacement(DrawScreenRect OwnerRect, DrawScreenRect LineRect);

/// <summary>
/// Renderer boundary for the two-pass hint-row drawing in THintWindow.Draw. The first method
/// draws non-window-image content and sets haveTopLayerImage when a row contains one; the second
/// paints those special images after all normal rows have been composed.
/// </summary>
public interface IDrawScreenHintRenderer
{
    void DrawBackground(DrawScreenRect hintRect, bool showBackground);
    void PaintWithoutTopLayerImages(DrawScreenHintRow row, DrawScreenHintPlacement placement,
        ref bool haveTopLayerImage);
    void PaintTopLayerImages(DrawScreenHintRow row, DrawScreenHintPlacement placement);
}

/// <summary>
/// Layout and draw behavior taken from DrawScrn.pas THintWindow. It deliberately retains the
/// original border adjustments (-6 width, -5 height), 20-pixel minimum draw rect, clamping order,
/// and second pass for top-layer window images.
/// </summary>
public sealed class DrawScreenHintWindow
{
    private readonly List<DrawScreenHintRow> _rows = new();

    public bool Visible { get; set; } = true;
    public bool ShowBackground { get; private set; } = true;
    public bool DrawUp { get; private set; }
    public int X { get; private set; }
    public int Y { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public DrawScreenRect HintRect { get; private set; }
    public IReadOnlyList<DrawScreenHintRow> Rows => _rows;

    public void Show(int x, int y, IEnumerable<DrawScreenHintRow> rows, int screenWidth, int screenHeight,
        DrawScreenInsets border, bool drawUp = false, bool drawLeft = false, bool showBackground = true)
    {
        ArgumentNullException.ThrowIfNull(rows);
        _rows.Clear();
        _rows.AddRange(rows);
        ShowCore(x, y, screenWidth, screenHeight, border, drawUp, drawLeft, showBackground, includeMinimumWidth: true);
    }

    /// <summary>Moves an already composed hint and preserves the Delphi setter's lower-only clamp.</summary>
    public void SetPosition(int x, int y)
    {
        X = Math.Max(x, 0);
        Y = Math.Max(y, 0);
        HintRect = DrawScreenRect.FromXYWH(X, Y, Math.Max(Width, 20), Math.Max(Height, 20));
    }

    public IReadOnlyList<DrawScreenHintPlacement> GetPlacements()
    {
        var placements = new List<DrawScreenHintPlacement>(_rows.Count);
        var iconWidth = 0;
        foreach (var row in _rows)
            if (row.IsItemIconText) iconWidth = Math.Max(iconWidth, row.Width);

        var y = HintRect.Top;
        foreach (var row in _rows)
        {
            var owner = HintRect;
            int lineWidth;
            int offset;
            switch (row.Alignment)
            {
                case DrawScreenTextAlignment.Right:
                    lineWidth = row.IsItemIconText ? iconWidth : row.Width;
                    offset = HintRect.Width - lineWidth - _lastBorderRight - 6;
                    break;
                case DrawScreenTextAlignment.Center:
                    lineWidth = row.IsItemIconText ? iconWidth : row.Width;
                    offset = (HintRect.Width - lineWidth - _lastBorderRight - 6) / 2;
                    break;
                default:
                    lineWidth = HintRect.Width;
                    offset = 0;
                    break;
            }

            placements.Add(new DrawScreenHintPlacement(owner,
                DrawScreenRect.FromXYWH(unchecked(HintRect.Left + offset), y, lineWidth, row.ItemHeight)));
            y = unchecked(y + row.ItemHeight);
            if (y > _lastScreenHeight) break; // source stops only after adding/painting an overrun row
        }
        return placements;
    }

    public void Draw(IDrawScreenHintRenderer renderer, int screenWidth, int screenHeight)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        // DrawBackground occurs before the source's off-screen early return.
        renderer.DrawBackground(HintRect, ShowBackground);
        if (HintRect.Left > screenWidth || HintRect.Top > screenHeight) return;

        var placements = GetPlacements();
        var count = Math.Min(placements.Count, _rows.Count);
        var haveTopLayerImage = false;
        for (var i = 0; i < count; i++)
            renderer.PaintWithoutTopLayerImages(_rows[i], placements[i], ref haveTopLayerImage);

        if (!haveTopLayerImage) return;
        for (var i = 0; i < count; i++)
            renderer.PaintTopLayerImages(_rows[i], placements[i]);
    }

    private int _lastBorderRight;
    private int _lastScreenHeight;

    private void ShowCore(int x, int y, int screenWidth, int screenHeight, DrawScreenInsets border,
        bool drawUp, bool drawLeft, bool showBackground, bool includeMinimumWidth)
    {
        _lastBorderRight = border.Right;
        _lastScreenHeight = screenHeight;
        Width = 0;
        Height = 0;
        foreach (var row in _rows)
        {
            Width = Math.Max(Width, row.Width);
            Height = unchecked(Height + row.ItemHeight);
            if (includeMinimumWidth && row.MinimumWidth > 0)
                Width = Math.Max(row.MinimumWidth, Width);
        }

        Width = unchecked(Width + border.Left + border.Right - 6);
        Height = unchecked(Height + border.Top + border.Bottom - 5);
        DrawUp = drawUp;
        ShowBackground = showBackground;
        X = x;
        Y = drawUp ? unchecked(y - Height) : y;
        if (drawLeft) X = unchecked(X - Width);
        if (X < 0) X = 0;
        if (unchecked(X + Width) > screenWidth) X = unchecked(screenWidth - Width);
        if (Y < 0) Y = 0;
        if (unchecked(Y + Height) > screenHeight) Y = unchecked(screenHeight - Height);
        HintRect = DrawScreenRect.FromXYWH(X, Y, Math.Max(Width, 20), Math.Max(Height, 20));
    }
}

/// <summary>Scene callbacks forwarded by TDrawScreen's keyboard and mouse methods.</summary>
public interface IDrawScreenSceneInput
{
    void KeyPress(char key);
    void KeyDown(ushort key, uint shiftState);
    void MouseMove(uint shiftState, int x, int y);
    void MouseDown(int button, uint shiftState, int x, int y);
}

/// <summary>Thread-safe active-hint manager corresponding to Delphi THintWindows.</summary>
public sealed class DrawScreenHintManager : IDisposable
{
    private readonly object _gate = new();
    private readonly List<DrawScreenHintWindow> _windows = new();
    private readonly Action? _resetLastHintMakeIndex;
    private bool _disposed;

    public DrawScreenHintManager(Action? resetLastHintMakeIndex = null) =>
        _resetLastHintMakeIndex = resetLastHintMakeIndex;

    public int Count { get { lock (_gate) return _windows.Count; } }

    public DrawScreenHintWindow? this[int index]
    {
        get { lock (_gate) return index >= 0 && index < _windows.Count ? _windows[index] : null; }
    }

    public DrawScreenHintWindow Show(int x, int y, IEnumerable<DrawScreenHintRow> rows,
        int screenWidth, int screenHeight, DrawScreenInsets border,
        bool drawUp = false, bool drawLeft = false, bool showBackground = true)
    {
        var window = new DrawScreenHintWindow();
        window.Show(x, y, rows, screenWidth, screenHeight, border, drawUp, drawLeft, showBackground);
        lock (_gate)
        {
            ThrowIfDisposed();
            foreach (var old in _windows) old.Visible = false;
            _windows.Add(window);
        }
        return window;
    }

    public void Add(DrawScreenHintWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        lock (_gate) { ThrowIfDisposed(); _windows.Add(window); }
    }

    public void Draw(IDrawScreenHintRenderer renderer, int screenWidth, int screenHeight)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            if (_windows.Count == 0) return;

            // Delphi first removes hidden history only when the newest entry is visible.
            if (_windows[^1].Visible) RemoveHiddenReverse();
            foreach (var window in _windows) window.Draw(renderer, screenWidth, screenHeight);
            RemoveHiddenReverse();
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            foreach (var window in _windows) window.Visible = false;
            _windows.Clear();
            _resetLastHintMakeIndex?.Invoke();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            foreach (var window in _windows) window.Visible = false;
            _windows.Clear();
            _disposed = true;
        }
    }

    private void RemoveHiddenReverse()
    {
        for (var i = _windows.Count - 1; i >= 0; i--)
            if (!_windows[i].Visible) _windows.RemoveAt(i);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(DrawScreenHintManager));
    }
}

/// <summary>Keyboard and mouse forwarding behavior of TDrawScreen.</summary>
public sealed class DrawScreenInputRouter
{
    public IDrawScreenSceneInput? CurrentScene { get; set; }
    public void KeyPress(char key) => CurrentScene?.KeyPress(key);
    public void KeyDown(ushort key, uint shiftState) => CurrentScene?.KeyDown(key, shiftState);
    public void MouseMove(uint shiftState, int x, int y) => CurrentScene?.MouseMove(shiftState, x, y);
    public void MouseDown(int button, uint shiftState, int x, int y) => CurrentScene?.MouseDown(button, shiftState, x, y);
}
