// Behavior slice port of Client-HGE/DxComponent/DxImageEdit.pas.
// The legacy control renders through HGE texture fonts and DxControl. This managed
// state machine keeps the edit/token/index/selection behavior and routes text
// measurement, token parsing, clipboard, focus, and repaint through host contracts.

using System.Collections.ObjectModel;
using System.Globalization;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

public enum DxImageEditValueKind { Integer, String }

public readonly record struct DxImageEditSelection(int StartPos, int EndPos)
{
    public int Min => Math.Min(StartPos, EndPos);
    public int Max => Math.Max(StartPos, EndPos);
    public int Length => Math.Max(0, Max - Min);
}

/// <summary>A visible text run; image-item runs serialize as {text/flag}.</summary>
public sealed record DxImageEditToken(string Text, bool IsItem = false, int Flag = 0)
{
    public string SerializedText => IsItem ? $"{{{Text}/{Flag.ToString(CultureInfo.InvariantCulture)}}}" : Text;
}

public interface IDxImageEditRenderer
{
    int TextWidth(string text);
    void Invalidate();
}

public interface IDxImageEditHost
{
    IReadOnlyList<DxImageEditToken> ParseTokens(string serializedText);
    string ReadClipboardText();
    void WriteClipboardText(string text);
    void OnChange(TDxImageEdit edit);
    void Focus(TDxImageEdit edit);
    bool FocusNextEdit(TDxImageEdit edit, bool selectAllNext);
}

/// <summary>
/// Small parser for the two inline token forms consumed by DxImageEdit: image
/// items ({name/id}) and custom-color runs ({visible text|...}). A host may replace
/// it with the project's complete TStringLineEx parser.
/// </summary>
public static class DxImageEditTokenParser
{
    public static IReadOnlyList<DxImageEditToken> Parse(string serializedText)
    {
        ArgumentNullException.ThrowIfNull(serializedText);
        var tokens = new List<DxImageEditToken>();
        var plain = new System.Text.StringBuilder();
        void FlushPlain()
        {
            if (plain.Length == 0) return;
            tokens.Add(new DxImageEditToken(plain.ToString()));
            plain.Clear();
        }

        for (int i = 0; i < serializedText.Length;)
        {
            if (serializedText[i] != '{') { plain.Append(serializedText[i++]); continue; }
            int close = serializedText.IndexOf('}', i + 1);
            if (close < 0) { plain.Append(serializedText[i++]); continue; }
            string content = serializedText.Substring(i + 1, close - i - 1);
            int pipe = content.IndexOf('|');
            int slash = pipe < 0 ? content.IndexOf('/') : -1;
            if (slash > 0)
            {
                // TStringLineEx parses any {name/flag} as an item and uses
                // StrToIntDef(flag, 0), so invalid flag text still becomes item 0.
                int.TryParse(content.AsSpan(slash + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int flag);
                FlushPlain();
                tokens.Add(new DxImageEditToken(content[..slash], true, flag));
                i = close + 1;
            }
            else
            {
                if (pipe > 0)
                {
                    FlushPlain();
                    tokens.Add(new DxImageEditToken(content[..pipe]));
                    i = close + 1;
                }
                else plain.Append(serializedText[i++]);
            }
        }
        FlushPlain();
        return tokens;
    }
}

/// <summary>
/// HGE-backed single-line editor state machine. Selection positions index visible
/// UTF-16 text, while Text retains serialized inline item tokens just like Delphi.
/// </summary>
public sealed class TDxImageEdit
{
    private readonly IDxImageEditHost _host;
    private readonly IDxImageEditRenderer _renderer;
    private readonly List<DxImageEditToken> _tokens = new();
    private readonly List<EditSnapshot> _history = new();
    private DxImageEditSelection _selection;
    private bool _focused;
    private int _viewPos;
    private int _maxLength;
    private string _hintText = string.Empty;
    private char _passwordChar;
    private int _ticks;

    private sealed record EditSnapshot(string Text, DxImageEditSelection Selection);

    public TDxImageEdit(IDxImageEditHost host, IDxImageEditRenderer renderer)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
        Width = 100;
        Height = 20;
        BlinkTicks = 20;
        AllowSelect = true;
        AllowPaste = false;
        SelectedColor = unchecked((int)0xFFFFFFFF);
        SelBackColor = unchecked((int)0xFF0000FF);
        SelFontColor = unchecked((int)0xFFFFFFFF);
        ValueKind = DxImageEditValueKind.String;
        _selection = default;
    }

    public int Width { get; set; }
    public int Height { get; set; }
    public bool Enabled { get; set; } = true;
    public bool ReadOnly { get; set; }
    public bool AllowSelect { get; set; }
    public bool AllowPaste { get; set; }
    public DxImageEditValueKind ValueKind { get; set; }
    public int BlinkTicks { get; set; }
    public int Tick() => ++_ticks;
    public int SelectedColor { get; set; }
    public int SelBackColor { get; set; }
    public int SelFontColor { get; set; }
    public string HintText { get => _hintText; set { _hintText = value ?? string.Empty; _renderer.Invalidate(); } }
    public char PasswordChar { get => _passwordChar; set { _passwordChar = value; _renderer.Invalidate(); } }
    public bool Focused => _focused;
    public int ViewPos { get => _viewPos; set => SetViewPos(value); }
    public int MaxLength
    {
        get => _maxLength;
        set
        {
            _maxLength = Math.Max(0, value);
            if (_maxLength > 0 && Text.Length > _maxLength) SetText(Text[.._maxLength]);
        }
    }
    public int HistoryCount => _history.Count;
    public IReadOnlyList<DxImageEditToken> Tokens => new ReadOnlyCollection<DxImageEditToken>(_tokens);
    public DxImageEditSelection Selection => _selection;
    public string Text => string.Concat(_tokens.Select(token => token.SerializedText));
    public string DisplayText
    {
        get
        {
            string text = string.Concat(_tokens.Select(token => token.Text));
            return _passwordChar == '\0' ? text : new string(_passwordChar, text.Length);
        }
    }
    public int SelStart => _selection.Min;
    public int SelLength => _selection.Length;
    public string SelText
    {
        get
        {
            string text = DisplayText;
            int start = Math.Min(_selection.Min, text.Length);
            int length = Math.Min(_selection.Length, text.Length - start);
            return text.Substring(start, length);
        }
    }
    public int Value => int.TryParse(Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : 0;

    public void SetValue(int value) => SetText(value == 0 && ValueKind == DxImageEditValueKind.Integer ? string.Empty : value.ToString(CultureInfo.InvariantCulture));

    public void SetText(string value)
    {
        SaveEditHistory();
        value = StripWrong(value ?? string.Empty);
        if (_maxLength > 0 && value.Length > _maxLength) value = value[.._maxLength];
        ParseIntoTokens(value);
        _selection = default;
        if (_renderer.TextWidth(DisplayText) < Math.Max(0, Width - 4)) _viewPos = 0;
        Changed();
    }

    public void SetSelStart(int value)
    {
        SaveEditHistory();
        if (value < 1) value = 1; // preserve source setter's zero-based off-by-one behavior
        else value = Math.Min(value, DisplayText.Length);
        _selection = new DxImageEditSelection(value, value);
        MoveCursor(value);
    }

    public void SetSelLength(int value)
    {
        SaveEditHistory();
        int end = Math.Clamp(_selection.StartPos + value, 0, DisplayText.Length);
        _selection = _selection with { EndPos = end };
    }

    public void SetSelectionRange(int start, int end)
    {
        SaveEditHistory();
        int length = DisplayText.Length;
        _selection = new DxImageEditSelection(Math.Clamp(start, 0, length), Math.Clamp(end, 0, length));
        MoveCursor(_selection.EndPos);
        _renderer.Invalidate();
    }

    public void SelectAll()
    {
        if (!AllowSelect) return;
        SaveEditHistory();
        _selection = new DxImageEditSelection(0, DisplayText.Length);
        _renderer.Invalidate();
    }

    public void Focus()
    {
        _focused = true;
        _host.Focus(this);
        _renderer.Invalidate();
    }

    public void Blur()
    {
        _focused = false;
        CollapseSelectionAtCaret();
        _renderer.Invalidate();
    }

    public int SelectionPosToRealPos(int position)
    {
        string display = DisplayText;
        position = Math.Clamp(position, 0, display.Length);
        int remaining = position;
        int real = 0;
        foreach (var token in _tokens)
        {
            if (remaining <= 0) break;
            int take = Math.Min(remaining, token.Text.Length);
            if (take == token.Text.Length) real += token.SerializedText.Length;
            else real += take; // Delphi adds TokenPos even when the run is a formatted item.
            remaining -= take;
            if (take < token.Text.Length) break;
        }
        return real;
    }

    /// <summary>Returns the token index when position is inside a token or at its end.</summary>
    public int GetBeforePosItem(int position)
    {
        if (position <= 0) return -1;
        int end = 0;
        for (int i = 0; i < _tokens.Count; i++)
        {
            end += _tokens[i].Text.Length;
            if (end == position) return _tokens[i].IsItem ? i : -1;
            if (end > position) return -1;
        }
        return -1;
    }

    /// <summary>Returns token index (+1 at its end) for navigation; -1 for plain text.</summary>
    public int GetPosInItem(int position)
    {
        if (position <= 0) return -1;
        int end = 0;
        for (int i = 0; i < _tokens.Count; i++)
        {
            end += _tokens[i].Text.Length;
            if (end == position) return _tokens[i].IsItem ? i + 1 : -1;
            if (end > position) return _tokens[i].IsItem ? i : -1;
        }
        return -1;
    }

    public void MoveLeft(bool extendSelection = false)
    {
        int position = _selection.EndPos;
        if (position > 0)
        {
            int item = GetPosInItem(position - 1);
            if (item >= 0 && item < _tokens.Count)
                position = DisplayLengthThrough(item - 1);
            else position--;
        }
        SetCaret(position, extendSelection);
    }

    public void MoveRight(bool extendSelection = false)
    {
        int position = _selection.EndPos;
        if (position < DisplayText.Length)
        {
            int item = GetPosInItem(position + 1);
            if (item >= 0 && item < _tokens.Count)
                position = DisplayLengthThrough(item);
            else position++;
        }
        SetCaret(position, extendSelection);
    }

    public void MoveHome(bool extendSelection = false) => SetCaret(0, extendSelection);
    public void MoveEnd(bool extendSelection = false) => SetCaret(DisplayText.Length, extendSelection);

    public void TypeCharacter(char key)
    {
        if (ReadOnly || !Enabled) return;
        if (key == '\t')
        {
            _host.FocusNextEdit(this, AllowSelect);
            return;
        }
        if (key <= 31) return;
        string data = key <= 255 ? key.ToString() : string.Empty; // StripWrong also rejects > #255 in Delphi.
        int minimum = _selection.Min;
        int realStart = SelectionPosToRealPos(minimum);
        int realEnd = SelectionPosToRealPos(_selection.Max);
        string raw = Text;
        if (realEnd > realStart)
        {
            raw = raw.Remove(realStart, realEnd - realStart);
            SetText(raw);
            _selection = new DxImageEditSelection(minimum, minimum);
        }
        if (data.Length > 0 && (ValueKind == DxImageEditValueKind.String || IsStringNumber(data)))
        {
            raw = Text.Insert(realStart, data);
            SetText(raw);
            minimum++;
            _viewPos += _renderer.TextWidth(data);
            Changed();
        }
        minimum = Math.Min(minimum, DisplayText.Length);
        _selection = new DxImageEditSelection(minimum, minimum);
    }

    public void Backspace()
    {
        if (ReadOnly || !Enabled) return;
        int minimum = _selection.Min;
        int maximum = _selection.Max;
        int realStart = SelectionPosToRealPos(minimum);
        int realEnd = SelectionPosToRealPos(maximum);
        if (realEnd > realStart)
        {
            string selected = SelText;
            SetText(Text.Remove(realStart, realEnd - realStart));
            _selection = new DxImageEditSelection(minimum, minimum);
            _viewPos = Math.Max(0, _viewPos - _renderer.TextWidth(selected));
            Changed();
            return;
        }
        if (minimum <= 0) return;
        int item = GetBeforePosItem(minimum);
        if (item >= 0 && item < _tokens.Count)
        {
            int tokenLength = _tokens[item].Text.Length;
            _tokens.RemoveAt(item);
            minimum -= tokenLength;
            _selection = new DxImageEditSelection(minimum, minimum);
        }
        else
        {
            string raw = Text;
            int oneBasedStart = realStart;
            if (oneBasedStart > 0 && oneBasedStart <= raw.Length) raw = raw.Remove(oneBasedStart - 1, 1);
            SetText(raw);
            minimum--;
            _selection = new DxImageEditSelection(minimum, minimum);
        }
        Changed();
    }

    public void DeleteText()
    {
        if (ReadOnly || !Enabled) return;
        int minimum = _selection.Min;
        int maximum = _selection.Max;
        string raw = Text;
        if (_selection.Length > 0)
        {
            // Delphi DeleteText uses visible offsets directly here, unlike BackText/CutText.
            // Keep that legacy distinction for serialized inline-image tokens.
            int start = Math.Min(minimum, raw.Length);
            int length = Math.Min(_selection.Length, raw.Length - start);
            string selected = SelText;
            SetText(raw.Remove(start, length));
            _selection = new DxImageEditSelection(minimum, minimum);
            _viewPos = Math.Max(0, _viewPos - _renderer.TextWidth(selected));
            Changed();
        }
        else if (maximum < raw.Length)
        {
            SetText(raw.Remove(maximum, 1));
            _selection = new DxImageEditSelection(maximum, maximum);
            if (_renderer.TextWidth(Text) <= _viewPos) _viewPos = Math.Max(0, _viewPos - Width);
            Changed();
        }
    }

    public void CopyText()
    {
        if (_selection.Length > 0) _host.WriteClipboardText(SelText);
    }

    public void CutText()
    {
        if (ReadOnly || !Enabled || _selection.Length <= 0) return;
        int minimum = _selection.Min;
        int realStart = SelectionPosToRealPos(minimum);
        int realEnd = SelectionPosToRealPos(_selection.Max);
        if (realEnd <= realStart) return;
        string selected = SelText;
        _host.WriteClipboardText(selected);
        SetText(Text.Remove(realStart, realEnd - realStart));
        _selection = new DxImageEditSelection(minimum, minimum);
        _viewPos = Math.Max(0, _viewPos - _renderer.TextWidth(selected));
        Changed();
    }

    public void PasteText()
    {
        if (ReadOnly || !AllowPaste || !Enabled) return;
        int minimum = _selection.Min;
        int realStart = SelectionPosToRealPos(minimum);
        int realEnd = SelectionPosToRealPos(_selection.Max);
        string raw = Text;
        string selected = SelText;
        if (realEnd > realStart)
        {
            raw = raw.Remove(realStart, realEnd - realStart);
            SetText(raw);
            _viewPos = Math.Max(0, _viewPos - _renderer.TextWidth(selected));
        }
        string insertion = StripWrong(_host.ReadClipboardText());
        raw = Text.Insert(Math.Min(realStart, Text.Length), insertion);
        SetText(raw);
        // The source paste path does not enforce Integer mode's digit-only key filter.
        int caret = Math.Min(minimum, DisplayText.Length);
        caret = Math.Min(DisplayText.Length, caret + insertion.Length);
        _selection = new DxImageEditSelection(caret, caret);
        _viewPos += _renderer.TextWidth(insertion);
        Focus();
        Changed();
    }

    public void Undo()
    {
        if (_history.Count == 0) return;
        EditSnapshot snapshot = _history[^1];
        _history.RemoveAt(_history.Count - 1);
        ParseIntoTokens(snapshot.Text);
        _selection = snapshot.Selection;
        MoveCursor(_selection.EndPos);
        Changed();
    }

    public void HandleControlKey(char key)
    {
        switch (char.ToUpperInvariant(key))
        {
            case 'A': SelectAll(); break;
            case 'C': CopyText(); break;
            case 'X': CutText(); break;
            case 'V': PasteText(); break;
            case 'Z': Undo(); break;
        }
    }

    public void SetCaretFromMouse(int x, int visibleWidth)
    {
        SaveEditHistory();
        int textWidth = 0;
        int position = 0;
        string display = DisplayText;
        for (int i = 0; i < display.Length; i++)
        {
            string character = display[i].ToString();
            int characterWidth = _renderer.TextWidth(character);
            if (textWidth + characterWidth - _viewPos > x)
            {
                int remainder = textWidth + characterWidth - _viewPos - x;
                position = GetSnappedTextPosition(i + (remainder > characterWidth / 2 ? 0 : 1));
                break;
            }
            textWidth += characterWidth;
            position = i + 1;
        }
        position = Math.Clamp(position, 0, display.Length);
        _selection = new DxImageEditSelection(position, position);
        MoveCursor(position);
        _renderer.Invalidate();
    }

    public void DragSelectFromMouse(int x, int visibleWidth)
    {
        if (!_focused || !Enabled || !AllowSelect) return;
        if (x <= 1) _viewPos = Math.Max(0, _viewPos - Math.Max(1, visibleWidth / 3));
        else if (x >= visibleWidth - 1) _viewPos += Math.Max(1, visibleWidth / 3);
        int anchor = _selection.StartPos;
        int oldStart = _selection.StartPos;
        SetCaretFromMouse(x, visibleWidth);
        _selection = new DxImageEditSelection(anchor, _selection.EndPos);
        _renderer.Invalidate();
    }

    public void SetFocused(bool focused)
    {
        _focused = focused;
        if (!focused) CollapseSelectionAtCaret();
        _renderer.Invalidate();
    }

    public void SetViewPos(int value)
    {
        _viewPos = Math.Max(0, value);
        int visibleWidth = Math.Max(0, Width - 4);
        int textWidth = _renderer.TextWidth(DisplayText);
        if (textWidth < visibleWidth) _viewPos = 0;
        else _viewPos = Math.Min(_viewPos, Math.Max(0, textWidth - visibleWidth + _renderer.TextWidth("0")));
    }

    private void SetCaret(int position, bool extend)
    {
        position = Math.Clamp(position, 0, DisplayText.Length);
        _selection = extend && AllowSelect
            ? _selection with { EndPos = position }
            : new DxImageEditSelection(position, position);
        MoveCursor(position);
        _renderer.Invalidate();
    }

    private void MoveCursor(int position)
    {
        int visibleWidth = Math.Max(0, Width - 4);
        int x = _renderer.TextWidth(DisplayText[..Math.Clamp(position, 0, DisplayText.Length)]) - _viewPos;
        int zeroWidth = _renderer.TextWidth("0");
        if (x < 0) SetViewPos(_viewPos + x);
        else if (x > visibleWidth - zeroWidth) SetViewPos(_viewPos + x - (visibleWidth - zeroWidth));
    }

    private int GetSnappedTextPosition(int position)
    {
        if (position <= 0) return 0;
        int sum = 0;
        for (int i = 0; i < _tokens.Count; i++)
        {
            sum += _tokens[i].Text.Length;
            if (sum == position) return position;
            if (sum > position) return _tokens[i].IsItem ? sum - _tokens[i].Text.Length : position;
        }
        return Math.Min(position, DisplayText.Length);
    }

    private int DisplayLengthThrough(int tokenIndex)
    {
        int length = 0;
        for (int i = 0; i <= tokenIndex && i < _tokens.Count; i++) length += _tokens[i].Text.Length;
        return length;
    }

    private void ParseIntoTokens(string text)
    {
        _tokens.Clear();
        foreach (var token in _host.ParseTokens(text))
            if (token.Text.Length > 0) _tokens.Add(token);
    }

    private void SaveEditHistory()
    {
        _history.Add(new EditSnapshot(Text, _selection));
        if (_history.Count > 100) _history.RemoveRange(0, 50);
    }

    private void Changed()
    {
        _renderer.Invalidate();
        _host.OnChange(this);
    }

    private void CollapseSelectionAtCaret() => _selection = new DxImageEditSelection(_selection.EndPos, _selection.EndPos);

    private static bool IsStringNumber(string value) => value.All(character => character is >= '0' and <= '9');

    private static string StripWrong(string value) => new(value.Where(character => character is >= ' ' and <= '\u00FF').ToArray());
}
