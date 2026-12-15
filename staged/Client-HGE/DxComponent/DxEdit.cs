// Port of GameOfGeeM2/Client-HGE/DxComponent/DxEdit.pas.
// The original control is rendered by the HGE texture-font/GameCanvas stack and
// depends on DxControl, DxPopupMenu, IME helpers, and project-specific clipboard
// wrappers. This Windows Forms port preserves the edit, selection, filtering,
// history, keyboard, and tab-navigation behavior; WinForms supplies native text
// rendering and focus/IME handling in place of the unavailable HGE renderer.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

#pragma warning disable WFO1000 // Staged runtime port; custom edit properties are not designer-serialized yet.

public enum DxEditValueKind
{
    String,
    Integer
}

public struct DxEditSelection
{
    public int StartPos { get; set; }
    public int EndPos { get; set; }

    public DxEditSelection(int startPos, int endPos)
    {
        StartPos = startPos;
        EndPos = endPos;
    }
}

/// <summary>
/// Windows Forms port of the original HGE-backed TDxEdit.
/// Positions are zero-based character offsets, as in the source control.
/// </summary>
public class DxEdit : TextBox
{
    private readonly List<(string Text, DxEditSelection Selection)> _history = new();
    private string _rawText = string.Empty;
    private DxEditSelection _selection;
    private int _maxLength;
    private int _viewPos;
    private int _blinkTicks = 16;
    private char _passwordChar;
    private bool _readOnly;
    private bool _allowSelect = true;
    private bool _allowPaste;
    private DxEditValueKind _inValue;
    private string _hintText = string.Empty;
    private Color _selectedColor = Color.White;
    private Color _selBackColor = Color.Blue;
    private Color _selFontColor = Color.White;
    private Color _disableBackgroundColor = Color.Black;

    public DxEdit()
    {
        base.Width = 100;
        base.Height = 20;
        base.BorderStyle = BorderStyle.FixedSingle;
        base.BackColor = Color.Black;
        base.ForeColor = Color.White;
        base.ShortcutsEnabled = false; // shortcuts are implemented to match TDxEdit.
        base.MaxLength = 0;
        _selection = new DxEditSelection(0, 0);
    }

    /// <summary>Text getter mirrors TDxEdit.GetText: password text is masked.</summary>
    [Browsable(true)]
    [AllowNull]
    public override string Text
    {
        get => _passwordChar == '\0' ? _rawText : new string(_passwordChar, _rawText.Length);
        set => SetText(value ?? string.Empty);
    }

    /// <summary>Unmasked content for trusted application code that needs the stored value.</summary>
    [Browsable(false)]
    public string PlainText => _rawText;

    public event EventHandler? OnChange;
    public event EventHandler? OnUnFocused;

    /// <summary>Raised when the control receives focus (TDxEdit.OnEnter equivalent).</summary>
    public event EventHandler? Entered;

    [DefaultValue(false)]
    public new bool ReadOnly
    {
        get => _readOnly;
        set { _readOnly = value; base.ReadOnly = value; }
    }

    [DefaultValue(0)]
    public override int MaxLength
    {
        get => _maxLength;
        set
        {
            _maxLength = Math.Max(0, value);
            if (_maxLength > 0 && AnsiByteCount(_rawText) > _maxLength)
                SetRawText(TruncateAnsi(_rawText, _maxLength), notify: true, saveHistory: false);
        }
    }

    [DefaultValue('\0')]
    public new char PasswordChar
    {
        get => _passwordChar;
        set
        {
            _passwordChar = value;
            // Keep the stored TextBox contents available to the control while
            // letting the native edit window mask what is painted. Delphi's
            // GetText also exposes only the masked value when PasswordChar is set.
            base.PasswordChar = value;
            Invalidate();
        }
    }

    [DefaultValue(true)]
    public bool AllowSelect { get => _allowSelect; set => _allowSelect = value; }

    [DefaultValue(false)]
    public bool AllowPaste { get => _allowPaste; set => _allowPaste = value; }

    public DxEditValueKind InValue { get => _inValue; set => _inValue = value; }

    public int Value
    {
        get => int.TryParse(_rawText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : 0;
        set => Text = value == 0 && _inValue == DxEditValueKind.Integer ? string.Empty : value.ToString(CultureInfo.InvariantCulture);
    }

    public int SelStart
    {
        get => Math.Min(_selection.StartPos, _selection.EndPos);
        set
        {
            SaveEditHistory();
            _selection = new DxEditSelection(value, value);
            ApplyNativeSelection();
        }
    }

    public int SelLength
    {
        get => Math.Max(0, Math.Max(_selection.StartPos, _selection.EndPos) - Math.Min(_selection.StartPos, _selection.EndPos));
        set
        {
            SaveEditHistory();
            int end = Math.Clamp(_selection.StartPos + value, 0, _rawText.Length);
            _selection = new DxEditSelection(_selection.StartPos, end);
            ApplyNativeSelection();
        }
    }

    public string SelText
    {
        get
        {
            int start = Math.Min(_selection.StartPos, _selection.EndPos);
            int length = Math.Min(SelLength, Math.Max(0, _rawText.Length - start));
            string selected = _rawText.Substring(start, length);
            return _passwordChar == '\0' ? selected : new string(_passwordChar, selected.Length);
        }
        set
        {
            SaveEditHistory();
            string insertion = StripWrong(value ?? string.Empty);
            int start = Math.Min(_selection.StartPos, _selection.EndPos);
            int end = Math.Max(_selection.StartPos, _selection.EndPos);
            string next = _rawText.Remove(start, Math.Min(end - start, _rawText.Length - start)).Insert(start, insertion);
            SetText(next);
        int caret = Math.Min(start + insertion.Length, _rawText.Length);
        _selection = new DxEditSelection(caret, caret);
            ApplyNativeSelection();
        }
    }

    public int ViewPos
    {
        get => _viewPos;
        set { _viewPos = Math.Max(0, value); ScrollToCaret(); }
    }

    [DefaultValue(16)]
    public int BlinkTicks { get => _blinkTicks; set => _blinkTicks = value; }

    public string HintText { get => _hintText; set { _hintText = value ?? string.Empty; Invalidate(); } }
    public Color SelectedColor { get => _selectedColor; set => _selectedColor = value; }
    public Color SelBackColor { get => _selBackColor; set => _selBackColor = value; }
    public Color SelFontColor { get => _selFontColor; set => _selFontColor = value; }
    public Color DisableBackgroundColor { get => _disableBackgroundColor; set => _disableBackgroundColor = value; }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        if (!string.Equals(base.Text, _rawText, StringComparison.Ordinal))
        {
            // Covers native edits and designer initialization; programmatic edits
            // normally pass through SetText and already have the desired history.
            _rawText = base.Text;
            _selection = new DxEditSelection(SelectionStart, SelectionStart);
            OnChange?.Invoke(this, EventArgs.Empty);
        }
        Invalidate();
    }

    protected override void OnEnter(EventArgs e)
    {
        base.OnEnter(e);
        Entered?.Invoke(this, e);
    }

    protected override void OnLeave(EventArgs e)
    {
        base.OnLeave(e);
        OnUnFocused?.Invoke(this, e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        // TextBox uses native painting. HGE texture-font hint rendering from the
        // Delphi unit is unavailable here, so render its placeholder in WinForms.
        if (Enabled && string.IsNullOrEmpty(_rawText) && !string.IsNullOrEmpty(_hintText) && !Focused)
        {
            TextRenderer.DrawText(e.Graphics, _hintText, Font, ClientRectangle,
                SystemColors.GrayText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_readOnly || !Enabled) return;

        if (e.Control)
        {
            switch (e.KeyCode)
            {
                case Keys.A: SelectAllText(); e.Handled = true; e.SuppressKeyPress = true; return;
                case Keys.C: CopyText(); e.Handled = true; e.SuppressKeyPress = true; return;
                case Keys.X: CutText(); e.Handled = true; e.SuppressKeyPress = true; return;
                case Keys.V: PasteText(); e.Handled = true; e.SuppressKeyPress = true; return;
                case Keys.D: BackText(); e.Handled = true; e.SuppressKeyPress = true; return;
                case Keys.Z: RecoveryEditHistory(); e.Handled = true; e.SuppressKeyPress = true; return;
            }
        }

        int caret = _selection.EndPos;
        switch (e.KeyCode)
        {
            case Keys.Left:
                caret = Math.Max(0, caret - 1);
                MoveSelection(caret, e.Shift && _allowSelect);
                e.Handled = true;
                break;
            case Keys.Right:
                caret = Math.Min(_rawText.Length, caret + 1);
                MoveSelection(caret, e.Shift && _allowSelect);
                e.Handled = true;
                break;
            case Keys.Home:
                MoveSelection(0, e.Shift && _allowSelect); e.Handled = true; break;
            case Keys.End:
                MoveSelection(_rawText.Length, e.Shift && _allowSelect); e.Handled = true; break;
            case Keys.Back: BackText(); e.Handled = true; e.SuppressKeyPress = true; break;
            case Keys.Delete: DeleteText(); e.Handled = true; e.SuppressKeyPress = true; break;
            case Keys.Tab:
                SelectNextControl(this, true, true, true, true);
                if (Focused && _allowSelect) SelectAllText();
                e.Handled = true;
                break;
        }
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        base.OnKeyPress(e);
        if (_readOnly || !Enabled || char.IsControl(e.KeyChar)) return;
        if (_inValue == DxEditValueKind.Integer && !char.IsAsciiDigit(e.KeyChar)) { e.Handled = true; return; }
        InsertText(e.KeyChar.ToString());
        e.Handled = true;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            int position = GetCharacterIndexFromPoint(e.Location);
            _selection = new DxEditSelection(position, position);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (e.Button == MouseButtons.Left && _allowSelect)
        {
            _selection = new DxEditSelection(_selection.StartPos, GetCharacterIndexFromPoint(e.Location));
        }
    }

    public void SelectAllText()
    {
        if (!_allowSelect) return;
        _selection = new DxEditSelection(0, _rawText.Length);
        Select(0, _rawText.Length);
    }

    public void DeleteText()
    {
        if (_readOnly || !Enabled) return;
        int start = Math.Min(_selection.StartPos, _selection.EndPos);
        int end = Math.Max(_selection.StartPos, _selection.EndPos);
        if (end == start && end < _rawText.Length) end++;
        if (end <= start) return;
        SaveEditHistory();
        SetText(_rawText.Remove(start, end - start), saveHistory: false);
        _selection = new DxEditSelection(start, start);
        ApplyNativeSelection();
        NotifyChange();
    }

    public void BackText()
    {
        if (_readOnly || !Enabled) return;
        int start = Math.Min(_selection.StartPos, _selection.EndPos);
        int end = Math.Max(_selection.StartPos, _selection.EndPos);
        if (start == end && start > 0) start--;
        if (end <= start) return;
        SaveEditHistory();
        SetText(_rawText.Remove(start, end - start), saveHistory: false);
        _selection = new DxEditSelection(start, start);
        ApplyNativeSelection();
        NotifyChange();
    }

    public void CopyText()
    {
        if (SelLength > 0) Clipboard.SetText(SelText);
    }

    public void CutText()
    {
        if (_readOnly || !Enabled || SelLength == 0) return;
        CopyText();
        DeleteText();
    }

    public void PasteText()
    {
        if (_readOnly || !_allowPaste || !Enabled || !Clipboard.ContainsText()) return;
        string value = StripWrong(Clipboard.GetText());
        InsertText(value);
    }

    public void RecoveryEditHistory()
    {
        if (_history.Count == 0) return;
        var last = _history[^1];
        _history.RemoveAt(_history.Count - 1);
        _rawText = last.Text;
        _selection = last.Selection;
        base.Text = _rawText;
        ApplyNativeSelection();
        NotifyChange();
    }

    private void SetText(string value, bool saveHistory = true)
    {
        if (saveHistory) SaveEditHistory();
        value = StripWrong(value);
        if (_maxLength > 0 && AnsiByteCount(value) > _maxLength)
            value = TruncateAnsi(value, _maxLength);
        _rawText = value;
        _selection = new DxEditSelection(0, 0);
        if (!string.Equals(base.Text, value, StringComparison.Ordinal)) base.Text = value;
        else Invalidate();
    }

    private void SetRawText(string value, bool notify, bool saveHistory)
    {
        if (saveHistory) SaveEditHistory();
        _rawText = value;
        if (!string.Equals(base.Text, value, StringComparison.Ordinal)) base.Text = value;
        if (notify) NotifyChange();
    }

    private void InsertText(string value)
    {
        value = StripWrong(value);
        int start = Math.Min(_selection.StartPos, _selection.EndPos);
        int end = Math.Max(_selection.StartPos, _selection.EndPos);
        string next = _rawText.Remove(start, end - start).Insert(start, value);
        SaveEditHistory();
        // Delphi inserts into the full text and then routes the result through
        // SetText, which truncates the tail by ACP byte count. Truncating only
        // the inserted substring changes middle-of-full-field edits.
        SetText(next, saveHistory: false);
        int caret = Math.Min(start + value.Length, _rawText.Length);
        _selection = new DxEditSelection(caret, caret);
        ApplyNativeSelection();
        NotifyChange();
    }

    private void SaveEditHistory()
    {
        _history.Add((_rawText, _selection));
        if (_history.Count > 100) _history.RemoveRange(0, 50);
    }

    private void NotifyChange()
    {
        OnChange?.Invoke(this, EventArgs.Empty);
        Invalidate();
    }

    private void MoveSelection(int caret, bool extend)
    {
        caret = Math.Clamp(caret, 0, _rawText.Length);
        _selection = extend
            ? new DxEditSelection(_selection.StartPos, caret)
            : new DxEditSelection(caret, caret);
        ApplyNativeSelection();
    }

    private void ApplyNativeSelection()
    {
        int start = Math.Clamp(Math.Min(_selection.StartPos, _selection.EndPos), 0, _rawText.Length);
        int length = Math.Clamp(Math.Abs(_selection.EndPos - _selection.StartPos), 0, _rawText.Length - start);
        Select(start, length);
    }

    private int GetCharacterIndexFromPoint(Point point)
    {
        if (_rawText.Length == 0) return 0;
        int x = Math.Max(0, point.X - Padding.Left);
        int measured = TextRenderer.MeasureText(_rawText, Font, new Size(int.MaxValue, ClientSize.Height),
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        if (x >= measured) return _rawText.Length;
        for (int i = 1; i <= _rawText.Length; i++)
        {
            int width = TextRenderer.MeasureText(_rawText[..i], Font, new Size(int.MaxValue, ClientSize.Height),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
            if (width >= x) return i - (width - x > Math.Max(1, width / i) / 2 ? 1 : 0);
        }
        return _rawText.Length;
    }

    private static string StripWrong(string value)
    {
        // The Delphi routine uses CP_ACP with no-best-fit conversion and keeps
        // only resulting bytes in [32,255]. Encoding.Default is Windows ACP here.
        Encoding encoding = CreateAnsiEncoding();
        var result = new StringBuilder(value.Length);
        foreach (char ch in value)
        {
            try
            {
                byte[] bytes = encoding.GetBytes(new[] { ch });
                if (bytes.Length > 0 && Array.TrueForAll(bytes, b => b >= 32 && b <= 255)) result.Append(ch);
            }
            catch (EncoderFallbackException) { }
        }
        return result.ToString();
    }

    private static int AnsiByteCount(string value)
    {
        Encoding encoding = CreateAnsiEncoding();
        try { return encoding.GetByteCount(value); }
        catch (EncoderFallbackException) { return value.Length; }
    }

    private static string TruncateAnsi(string value, int maxBytes)
    {
        if (maxBytes <= 0) return string.Empty;
        Encoding encoding = CreateAnsiEncoding();
        var result = new StringBuilder();
        int used = 0;
        foreach (char ch in value)
        {
            int count;
            try { count = encoding.GetByteCount(new[] { ch }); }
            catch (EncoderFallbackException) { continue; }
            if (used + count > maxBytes) break;
            result.Append(ch);
            used += count;
        }
        return result.ToString();
    }

    private static Encoding CreateAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows()
            ? checked((int)GetACP())
            : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        return Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}
