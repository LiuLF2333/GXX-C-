// Behavior slice from Client-HGE/DxComponent/DxMemo.pas: the chat memo's
// source/draw lines, markup tokenization, wrapping, scrolling, and item hit tests.
// HGE fonts, canvas drawing, clock, and Delphi color conversion are host adapters.

using System.Drawing;
using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent.Memo;

public enum DxMemoTokenType { Text, Item }

public sealed record DxMemoToken(string Text, DxMemoTokenType Type, int ForeColor, int BackColor, int Flag);
public sealed record DxMemoSourceLine(string Text, int ForeColor, int BackColor, uint ExpireTick = 0);
public sealed record DxMemoDrawLine(string Text, IReadOnlyList<DxMemoToken> Tokens,
    int ForeColor, int BackColor, int LineBackColor, int SourceIndex, bool IsTop,
    uint ExpireTick = 0);

public interface IDxMemoRenderer
{
    int MeasureText(string fontName, int fontSize, string text);

    /// <summary>Renders one styled token inside a row. Implementations own glyph clipping.</summary>
    void DrawToken(DxMemoDrawLine row, DxMemoToken token, Rectangle bounds,
        Rectangle visibleBounds, bool selected, bool fontBackTransparent);
}

public interface IDxMemoHost
{
    IDxMemoRenderer Renderer { get; }
    int ColorIndexToColor(int colorIndex);
    IReadOnlyList<string> ReadAllLines(string fileName);
    bool FileExists(string fileName);
    uint TickCount { get; }
}

/// <summary>
/// Managed model of Delphi TDxChatMemo. It deliberately separates layout and
/// interaction state from the DirectX/VCL control base and delegates drawing.
/// </summary>
public sealed class TDxChatMemo
{
    private readonly object _gate = new();
    private readonly IDxMemoHost _host;
    private readonly List<DxMemoSourceLine> _normal = [];
    private readonly List<DxMemoSourceLine> _top = [];
    private readonly List<DxMemoDrawLine> _drawNormal = [];
    private readonly List<DxMemoDrawLine> _drawTop = [];
    private int _selectedLine = -1;
    private int _hoverLine = -1;
    private int _position;
    private int _width = 388;
    private int _height = 108;
    private int _itemHeight = 12;
    private int _showItemCount = 9;
    private int _scrollSize = 16;
    private int _offsetX;
    private int _offsetY;
    private bool _showScroll;
    private bool _autoShowScroll;
    private bool _autoScroll;
    private bool _fontBackTransparent;
    private string _fontName = string.Empty;
    private int _fontSize = 9;
    private int _bagItemForeColor = unchecked((int)0x000000FF);
    private int _bagItemBackColor = unchecked((int)0x00FFFFFF);

    public TDxChatMemo(IDxMemoHost host) => _host = host ?? throw new ArgumentNullException(nameof(host));

    public event Action? Changed;
    public event Action<string, int, Rectangle>? ItemClick;
    public event Action<string, int, Rectangle>? ItemMouseMove;
    public event Action? ItemMouseLeave;

    public bool AutoScroll { get { lock (_gate) return _autoScroll; } set { lock (_gate) _autoScroll = value; } }
    public bool FontBackTransparent { get { lock (_gate) return _fontBackTransparent; } set { lock (_gate) _fontBackTransparent = value; } }
    public int OffsetX { get { lock (_gate) return _offsetX; } set { lock (_gate) { _offsetX = value; Rebuild(); } } }
    public int OffsetY { get { lock (_gate) return _offsetY; } set { lock (_gate) { _offsetY = value; Rebuild(); } } }
    public string FontName { get { lock (_gate) return _fontName; } set { lock (_gate) { if (_fontName != value) { _fontName = value; Rebuild(); } } } }
    public int FontSize { get { lock (_gate) return _fontSize; } set { lock (_gate) { if (_fontSize != value) { _fontSize = value; Rebuild(); } } } }
    public int Position { get { lock (_gate) return _position; } set { lock (_gate) _position = Math.Clamp(value, 0, MaxValueLocked()); } }
    public int TopIndex { get { lock (_gate) return _position / Math.Max(_itemHeight, 1); } }
    public bool ShowScroll { get { lock (_gate) return _showScroll; } set { lock (_gate) { if (_showScroll != value) { _showScroll = value; Rebuild(); } } } }
    public bool AutoShowScroll { get { lock (_gate) return _autoShowScroll; } set { lock (_gate) { _autoShowScroll = value; Rebuild(); } } }
    public int Count { get { lock (_gate) return _normal.Count; } }
    public int TopCount { get { lock (_gate) return _top.Count; } }
    public int DrawLineCount { get { lock (_gate) return _drawNormal.Count; } }
    public int DrawTopLineCount { get { lock (_gate) return _drawTop.Count; } }
    public int SelectedLine { get { lock (_gate) return _selectedLine; } }
    public int MaxValue { get { lock (_gate) return MaxValueLocked(); } }

    public void Resize(int width, int height)
    {
        lock (_gate)
        {
            _width = Math.Max(0, width);
            _height = Math.Max(0, height);
            Rebuild();
        }
    }

    public void SetItemHeight(int height)
    {
        lock (_gate)
        {
            _itemHeight = Math.Max(1, height);
            Rebuild();
        }
    }

    public void SetShowItemCount(int count)
    {
        lock (_gate) _showItemCount = Math.Max(0, count);
    }

    public void SetLines(IEnumerable<string> lines)
    {
        lock (_gate)
        {
            _normal.Clear();
            _normal.AddRange(lines.Select(s => new DxMemoSourceLine(s, 0x000000FF, 0x00000000)));
            _selectedLine = _hoverLine = -1;
            Rebuild();
        }
        Changed?.Invoke();
    }

    public void SetTopLines(IEnumerable<string> lines)
    {
        lock (_gate)
        {
            _top.Clear();
            _top.AddRange(lines.Select(s => new DxMemoSourceLine(s, 0x000000FF, 0x00000000)));
            _selectedLine = _hoverLine = -1;
            Rebuild();
        }
        Changed?.Invoke();
    }

    public void Add(string text, int foreColor, int backColor)
    {
        lock (_gate)
        {
            _normal.Add(new DxMemoSourceLine(text, foreColor, backColor));
            Rebuild();
            if (_autoScroll) ScrollToEndLocked();
        }
        Changed?.Invoke();
    }

    /// <summary>
    /// Adds a pinned line. The legacy Delphi TimeOut argument is in seconds and is
    /// converted to the millisecond DWORD tick domain by multiplying by 1000.
    /// </summary>
    public void AddTop(string text, int foreColor, int backColor, int timeoutSeconds)
    {
        lock (_gate)
        {
            uint expire = unchecked(_host.TickCount + (uint)(timeoutSeconds * 1000));
            _top.Add(new DxMemoSourceLine(text, foreColor, backColor, expire));
            Rebuild();
            if (_autoScroll) ScrollToEndLocked();
        }
        Changed?.Invoke();
    }

    // The source Delphi methods Insert and InsertTop are empty; keep that behavior explicit.
    public void Insert(int index, string text, int foreColor, int backColor) { }
    public void InsertTop(int index, string text, int foreColor, int backColor, int timeoutMilliseconds) { }

    public bool Delete(int index)
    {
        lock (_gate)
        {
            if ((uint)index >= (uint)_normal.Count) return false;
            _normal.RemoveAt(index);
            Rebuild();
            _position = Math.Clamp(_position, 0, MaxValueLocked());
        }
        Changed?.Invoke();
        return true;
    }

    public bool DeleteTop(int index)
    {
        lock (_gate)
        {
            if ((uint)index >= (uint)_top.Count) return false;
            _top.RemoveAt(index);
            Rebuild();
        }
        Changed?.Invoke();
        return true;
    }

    public void RemoveDelete() { }
    public void RemoveDeleteTop() { }

    public void Clear()
    {
        lock (_gate)
        {
            _normal.Clear();
            _top.Clear();
            _drawNormal.Clear();
            _drawTop.Clear();
            _position = 0;
            _selectedLine = _hoverLine = -1;
        }
        Changed?.Invoke();
    }

    public void LoadFromFile(string fileName)
    {
        lock (_gate)
        {
            _normal.Clear();
            _top.Clear();
            if (_host.FileExists(fileName))
                _normal.AddRange(_host.ReadAllLines(fileName).Select(s => new DxMemoSourceLine(s, 0x000000FF, 0x00000000)));
            _selectedLine = _hoverLine = -1;
            Rebuild();
        }
    }

    public void ScrollTo(int position)
    {
        lock (_gate) _position = Math.Clamp(position, 0, MaxValueLocked());
    }

    public void ScrollBy(int delta) => ScrollTo(unchecked(Position + delta));

    public void PageUp() => ScrollBy(-_height);
    public void PageDown() => ScrollBy(_height);
    public void First() => ScrollTo(0);
    public void Last() { lock (_gate) ScrollTo(MaxValueLocked()); }

    /// <summary>Returns the line/token at an absolute memo-local point and raises item callbacks.</summary>
    public bool PointerDown(int x, int y)
    {
        (DxMemoDrawLine? row, DxMemoToken? token, Rectangle bounds) hit;
        lock (_gate)
        {
            hit = HitTestLocked(x, y);
            _selectedLine = hit.row is null ? -1 : hit.row.IsTop ? hit.row.SourceIndex : _drawTop.Count + hit.row.SourceIndex;
        }
        if (hit.row is null || hit.token is null || hit.token.Type != DxMemoTokenType.Item) return false;
        ItemClick?.Invoke(hit.token.Text, hit.token.Flag, hit.bounds);
        return true;
    }

    public bool PointerMove(int x, int y)
    {
        (DxMemoDrawLine? row, DxMemoToken? token, Rectangle bounds) hit;
        bool item;
        lock (_gate)
        {
            hit = HitTestLocked(x, y);
            item = hit.token?.Type == DxMemoTokenType.Item;
            _hoverLine = hit.row is null ? -1 : hit.row.IsTop ? hit.row.SourceIndex : _drawTop.Count + hit.row.SourceIndex;
        }
        if (item && hit.token is not null)
            ItemMouseMove?.Invoke(hit.token.Text, hit.token.Flag, hit.bounds);
        else
            ItemMouseLeave?.Invoke();
        return item;
    }

    public void PointerUp() { lock (_gate) _selectedLine = _hoverLine = -1; }

    public IReadOnlyList<DxMemoDrawLine> GetVisibleRows()
    {
        lock (_gate)
        {
            int first = _position / Math.Max(1, _itemHeight);
            int visible = Math.Max(0, (_height - _offsetY) / Math.Max(1, _itemHeight));
            var rows = new List<DxMemoDrawLine>();
            rows.AddRange(_drawTop.Take(visible));
            int normalStart = Math.Max(0, first - _drawTop.Count);
            int slots = Math.Max(0, visible - rows.Count);
            rows.AddRange(_drawNormal.Skip(normalStart).Take(slots));
            return rows;
        }
    }

    public void Paint(Rectangle bounds, Rectangle visibleBounds)
    {
        List<(DxMemoDrawLine Row, bool Selected, int Y)> work;
        lock (_gate)
        {
            int first = _position / Math.Max(1, _itemHeight);
            int visible = Math.Max(0, (_height - _offsetY + _itemHeight - 1) / _itemHeight);
            work = [];
            int y = bounds.Top + _offsetY;
            for (int i = 0; i < _drawTop.Count && i < visible; i++, y += _itemHeight)
                work.Add((_drawTop[i], _selectedLine == i, y));

            int start = Math.Max(0, first - _drawTop.Count);
            int end = Math.Min(_drawNormal.Count, start + Math.Max(0, visible - _drawTop.Count));
            for (int i = start; i < end; i++, y += _itemHeight)
                work.Add((_drawNormal[i], _selectedLine == _drawTop.Count + i, y));
        }

        foreach (var entry in work)
        {
            int x = bounds.Left + _offsetX;
            foreach (DxMemoToken token in entry.Row.Tokens)
            {
                int width = Math.Max(0, _host.Renderer.MeasureText(_fontName, _fontSize, token.Text));
                var tokenRect = Rectangle.FromLTRB(x, entry.Y, x + width, entry.Y + _itemHeight);
                _host.Renderer.DrawToken(entry.Row, token, tokenRect, visibleBounds, entry.Selected, _fontBackTransparent);
                x += width;
            }
        }
    }

    private int MaxValueLocked() => (_drawTop.Count + _drawNormal.Count + 1) * _itemHeight;

    private void ScrollToEndLocked() => _position = Math.Clamp(MaxValueLocked() - _height, 0, MaxValueLocked());

    private void Rebuild()
    {
        _drawTop.Clear();
        _drawNormal.Clear();
        _selectedLine = _hoverLine = -1;
        int width = _width - (_showScroll ? _scrollSize : 0) - _offsetX;
        for (int i = 0; i < _top.Count; i++)
            AddWrappedRows(_drawTop, _top[i], i, true, width, _top[i].BackColor);
        for (int i = 0; i < _normal.Count; i++)
            AddWrappedRows(_drawNormal, _normal[i], i, false, width, unchecked((int)0xFFFFFFFF));

        if (_autoShowScroll)
            _showScroll = (_drawNormal.Count + _drawTop.Count) > Math.Min(Math.Max(0, (_height - _offsetY) / _itemHeight), _showItemCount);
        _position = Math.Clamp(_position, 0, MaxValueLocked());
    }

    private void AddWrappedRows(List<DxMemoDrawLine> destination, DxMemoSourceLine source,
        int sourceIndex, bool top, int maxWidth, int lineBackground)
    {
        List<DxMemoToken> tokens = Tokenize(source.Text, source.ForeColor, source.BackColor);
        var current = new List<DxMemoToken>();
        var lineText = new StringBuilder();
        int currentWidth = 0;

        void Flush()
        {
            if (current.Count == 0)
            {
                current.Add(new DxMemoToken(string.Empty, DxMemoTokenType.Text, source.ForeColor, source.BackColor, 0));
            }
            destination.Add(new DxMemoDrawLine(lineText.ToString(), current.ToArray(), source.ForeColor,
                source.BackColor, lineBackground, sourceIndex, top, source.ExpireTick));
            current = [];
            lineText.Clear();
            currentWidth = 0;
        }

        foreach (DxMemoToken token in tokens)
        {
            if (token.Text.Length == 0) continue;
            var part = new StringBuilder();
            foreach (char ch in token.Text)
            {
                string candidate = part.ToString() + ch;
                int candidateWidth = _host.Renderer.MeasureText(_fontName, _fontSize, candidate);
                if (maxWidth > 0 && currentWidth + candidateWidth > maxWidth &&
                    (current.Count > 0 || part.Length > 0))
                {
                    if (part.Length > 0)
                    {
                        current.Add(token with { Text = part.ToString() });
                        lineText.Append(part);
                        currentWidth += _host.Renderer.MeasureText(_fontName, _fontSize, part.ToString());
                        part.Clear();
                    }
                    Flush();
                    candidateWidth = _host.Renderer.MeasureText(_fontName, _fontSize, ch.ToString());
                }
                part.Append(ch);
            }
            if (part.Length > 0)
            {
                string text = part.ToString();
                current.Add(token with { Text = text });
                lineText.Append(text);
                currentWidth += _host.Renderer.MeasureText(_fontName, _fontSize, text);
            }
        }

        if (current.Count > 0 || destination.Count == 0) Flush();
    }

    private List<DxMemoToken> Tokenize(string text, int foreColor, int backColor)
    {
        var tokens = new List<DxMemoToken>();
        int cursor = 0;
        while (cursor < text.Length)
        {
            int open = text.IndexOf('{', cursor);
            if (open < 0)
            {
                tokens.Add(new DxMemoToken(text[cursor..], DxMemoTokenType.Text, foreColor, backColor, 0));
                break;
            }
            if (open > cursor)
                tokens.Add(new DxMemoToken(text[cursor..open], DxMemoTokenType.Text, foreColor, backColor, 0));
            int close = text.IndexOf('}', open + 1);
            if (close < 0)
            {
                tokens.Add(new DxMemoToken(text[open..], DxMemoTokenType.Text, foreColor, backColor, 0));
                break;
            }

            string body = text[(open + 1)..close];
            int bar = body.IndexOf('|');
            if (bar >= 0)
            {
                string payload = body[(bar + 1)..];
                if (payload.Length == 0)
                {
                    tokens.Add(new DxMemoToken(text[open..(close + 1)], DxMemoTokenType.Text, foreColor, backColor, 0));
                }
                else
                {
                    string[] fields = payload.Split([' ', '\t', ':'], StringSplitOptions.RemoveEmptyEntries);
                    int f = ParseInt(fields.ElementAtOrDefault(0), 255);
                    int b = ParseInt(fields.ElementAtOrDefault(1), 255);
                    int flag = ParseInt(fields.ElementAtOrDefault(2), 0);
                    tokens.Add(new DxMemoToken(body[..bar], DxMemoTokenType.Text,
                        _host.ColorIndexToColor(f), _host.ColorIndexToColor(b), flag));
                }
            }
            else
            {
                int slash = body.IndexOf('/');
                if (slash < 0)
                    tokens.Add(new DxMemoToken(text[open..(close + 1)], DxMemoTokenType.Text, foreColor, backColor, 0));
                else
                    tokens.Add(new DxMemoToken(body[..slash], DxMemoTokenType.Item,
                        _bagItemForeColor, _bagItemBackColor, ParseInt(body[(slash + 1)..], 0)));
            }
            cursor = close + 1;
        }
        if (text.Length == 0) tokens.Add(new DxMemoToken(string.Empty, DxMemoTokenType.Text, foreColor, backColor, 0));
        return tokens;
    }

    private (DxMemoDrawLine? row, DxMemoToken? token, Rectangle bounds) HitTestLocked(int x, int y)
    {
        int rowIndex = (y - _offsetY) / Math.Max(1, _itemHeight);
        int first = _position / Math.Max(1, _itemHeight);
        DxMemoDrawLine? row = rowIndex >= 0 && rowIndex < _drawTop.Count
            ? _drawTop[rowIndex]
            : null;
        if (row is null)
        {
            int normalIndex = rowIndex + first - _drawTop.Count;
            if ((uint)normalIndex < (uint)_drawNormal.Count) row = _drawNormal[normalIndex];
        }
        if (row is null) return (null, null, Rectangle.Empty);

        int left = _offsetX;
        foreach (DxMemoToken token in row.Tokens)
        {
            int width = _host.Renderer.MeasureText(_fontName, _fontSize, token.Text);
            if (x >= left && x <= left + width)
                return (row, token, new Rectangle(left, _offsetY + rowIndex * _itemHeight, width, _itemHeight));
            left += width;
        }
        return (row, null, Rectangle.Empty);
    }

    private static int ParseInt(string? text, int fallback) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : fallback;
}
