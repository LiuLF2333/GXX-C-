namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

[Flags]
public enum DxGridShiftState
{
    None = 0,
    Shift = 1,
    Alt = 2,
    Ctrl = 4,
    Left = 8,
    Right = 16,
    Middle = 32
}

public enum DxGridMouseButton { Left, Right, Middle }

[Flags]
public enum DxGridDrawState { None = 0, Selected = 1 }

/// <summary>TRect-compatible rectangle with the source's inclusive PointInRect edges.</summary>
public readonly record struct DxGridRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
    public bool IsEmpty => Right <= Left || Bottom <= Top;
    public bool Contains(int x, int y) => x >= Left && x <= Right && y >= Top && y <= Bottom;
}

/// <summary>Host geometry and base mouse dispatch for the legacy control tree.</summary>
public interface IDxImageGridHost
{
    DxGridRect VirtualRect { get; }
    DxGridRect VisibleRect { get; }
    void BaseMouseDown(DxGridMouseButton button, DxGridShiftState shift, int x, int y);
    void BaseMouseMove(DxGridShiftState shift, int x, int y);
    void BaseMouseUp(DxGridMouseButton button, DxGridShiftState shift, int x, int y);
}

/// <summary>
/// Rendering bridge for the HGE control tree. Cell callbacks are invoked only
/// when OnGridPaint is assigned, as in Delphi; design frames and child painting
/// are kept as separate host operations.
/// </summary>
public interface IDxImageGridRenderer
{
    void PaintBase(TDxImageGrid grid);
    void DrawCell(TDxImageGrid grid, int col, int row, DxGridRect cell, DxGridDrawState state);
    void DrawDesignCell(TDxImageGrid grid, int col, int row, DxGridRect cell);
    void PaintChildControls(TDxImageGrid grid);
}

/// <summary>
/// Behavior slice of Delphi TDxImageGrid: cell hit testing, selection-on-press
/// and matching-cell release, move callbacks, scroll metadata, and delegated
/// painting. The game host supplies parent/clip geometry and HGE drawing.
/// </summary>
public sealed class TDxImageGrid
{
    private int _colCount = 8;
    private int _rowCount = 5;
    private int _colWidth = 36;
    private int _rowHeight = 32;
    private int _left;
    private int _top;
    private int _viewTopLine;
    private int _selectCol = -1;
    private int _selectRow = -1;

    public TDxImageGrid(IDxImageGridHost host, IDxImageGridRenderer? renderer = null)
    {
        Host = host ?? throw new ArgumentNullException(nameof(host));
        Renderer = renderer;
        Width = _colWidth * _colCount;
        Height = _rowHeight * _rowCount;
    }

    public IDxImageGridHost Host { get; }
    public IDxImageGridRenderer? Renderer { get; set; }
    public bool Designing { get; set; }
    public bool EnableFocus { get; } = false;
    public DxGridShiftState MouseEvents { get; } = DxGridShiftState.Left;

    public int ColCount
    {
        get => _colCount;
        set { if (_colCount != value) { _colCount = value; Width = unchecked(_colCount * _colWidth); } }
    }
    public int RowCount
    {
        get => _rowCount;
        set { if (_rowCount != value) { _rowCount = value; Height = unchecked(_rowCount * _rowHeight); } }
    }
    public int ColWidth
    {
        get => _colWidth;
        set { if (_colWidth != value) { _colWidth = value; Width = unchecked(_colCount * _colWidth); } }
    }
    public int RowHeight
    {
        get => _rowHeight;
        set { if (_rowHeight != value) { _rowHeight = value; Height = unchecked(_rowCount * _rowHeight); } }
    }
    public int ViewTopLine { get => _viewTopLine; set => _viewTopLine = value; }

    public int cx { get; set; }
    public int cy { get; set; }
    public int Col { get; private set; }
    public int Row { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public (int X, int Y) DownPosition { get; private set; }
    public Func<TDxImageGrid, int, int, DxGridShiftState, bool>? OnGridMouseMove { get; set; }
    public Action<TDxImageGrid, int, int, DxGridMouseButton, DxGridShiftState>? OnGridSelect { get; set; }
    public Action<TDxImageGrid, int, int, DxGridRect, DxGridDrawState>? OnGridPaint { get; set; }
    public Func<TDxImageGrid, int, int, bool>? OnInRealArea { get; set; }

    public void Resize(int left, int top, int requestedWidth, int requestedHeight)
    {
        _left = left;
        _top = top;
        // Delphi DoResize overwrites requested dimensions from grid metrics.
        Width = unchecked(_colCount * _colWidth);
        Height = unchecked(_rowCount * _rowHeight);
        _ = requestedWidth;
        _ = requestedHeight;
    }

    public bool InRange(int x, int y)
    {
        if (!Host.VisibleRect.Contains(x, y)) return false;
        DxGridRect virtualRect = Host.VirtualRect;
        return OnInRealArea?.Invoke(this, x - virtualRect.Left, y - virtualRect.Top) ?? true;
    }

    public bool GetColRow(int x, int y, out int col, out int row)
    {
        col = 0;
        row = 0;
        if (!InRange(x, y)) return false;

        DxGridRect virtualRect = Host.VirtualRect;
        if (_colWidth == 0 || _rowHeight == 0)
            throw new DivideByZeroException("Delphi integer division by a zero cell dimension is invalid.");
        col = (x - virtualRect.Left) / _colWidth;
        row = (y - virtualRect.Top) / _rowHeight;
        // The Delphi code intentionally has no lower-bound checks here. A
        // clipped visible rectangle extending before VirtualRect can yield a
        // negative cell that passes these upper-bound comparisons.
        return row < RowCount && col < ColCount;
    }

    public DxGridRect GetCellRect(int col, int row)
    {
        DxGridRect virtualRect = Host.VirtualRect;
        int left = unchecked(virtualRect.Left + col * _colWidth);
        int top = unchecked(virtualRect.Top + row * _rowHeight);
        return new DxGridRect(left, top,
            unchecked(virtualRect.Left + (col + 1) * _colWidth - 1),
            unchecked(virtualRect.Top + (row + 1) * _rowHeight - 1));
    }

    public void MouseDown(DxGridMouseButton button, DxGridShiftState shift, int x, int y)
    {
        if (GetColRow(x, y, out int col, out int row))
        {
            _selectCol = col;
            _selectRow = row;
            DownPosition = (x, y);
        }
        Host.BaseMouseDown(button, shift, x, y);
    }

    public void MouseMove(DxGridShiftState shift, int x, int y)
    {
        if (InRange(x, y) && GetColRow(x, y, out int col, out int row))
            OnGridMouseMove?.Invoke(this, col, row, shift);
        Host.BaseMouseMove(shift, x, y);
    }

    public void MouseUp(DxGridMouseButton button, DxGridShiftState shift, int x, int y)
    {
        Host.BaseMouseUp(button, shift, x, y);
        if (GetColRow(x, y, out int col, out int row) && _selectCol == col && _selectRow == row)
        {
            Col = col;
            Row = row;
            OnGridSelect?.Invoke(this, col, row, button, shift);
        }
    }

    public void ClearSelect()
    {
        _selectCol = -1;
        _selectRow = -1;
    }

    public void Paint()
    {
        DxGridRect visible = Host.VisibleRect;
        if (visible.Bottom <= visible.Top || visible.Right <= visible.Left) return;
        Renderer?.PaintBase(this);
        if (OnGridPaint is not null)
        {
            for (int row = 0; row < _rowCount; row++)
            for (int col = 0; col < _colCount; col++)
            {
                DxGridDrawState state = col == _selectCol && row == _selectRow
                    ? DxGridDrawState.Selected
                    : DxGridDrawState.None;
                Renderer?.DrawCell(this, col, row, GetCellRect(col, row), state);
                OnGridPaint(this, col, row, GetCellRect(col, row), state);
            }
        }

        if (Designing && Renderer is not null)
        {
            for (int row = 0; row < _rowCount; row++)
            for (int col = 0; col < _colCount; col++)
                Renderer.DrawDesignCell(this, col, row, GetCellRect(col, row));
        }
        Renderer?.PaintChildControls(this);
    }
}
