using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.MircroServer;

public enum AddProtectIndexParseError
{
    None,
    Empty,
    InvalidInteger,
    Negative
}

public readonly record struct AddProtectIndexParseResult(
    bool Success, nint[] Indexes, AddProtectIndexParseError Error, string ErrorToken)
{
    public static AddProtectIndexParseResult Valid(nint[] indexes) =>
        new(true, indexes, AddProtectIndexParseError.None, string.Empty);

    public static AddProtectIndexParseResult Invalid(AddProtectIndexParseError error, string token = "") =>
        new(false, [], error, token);
}

/// <summary>
/// Host boundary for the VCL Application.MessageBox calls. Returning from a
/// validation error leaves the dialog open and preserves the prior selection.
/// </summary>
public interface IAddProtectFileIndexHost
{
    void ShowInformation(IWin32Window? owner, string message, string caption, MessageBoxIcon icon);
}

/// <summary>Default desktop message adapter matching the legacy information dialog.</summary>
public sealed class WinFormsAddProtectFileIndexHost : IAddProtectFileIndexHost
{
    public void ShowInformation(IWin32Window? owner, string message, string caption, MessageBoxIcon icon) =>
        MessageBox.Show(owner, message, caption, MessageBoxButtons.OK, icon);
}

/// <summary>
/// Parser matching the recovered Delphi handler's ExtractStrings([',',';','|'], [' '], ...)
/// followed by Trim/TryStrToInt/non-negative validation. Empty fields are dropped by
/// ExtractStrings; commas, semicolons, pipes, spaces, CR/LF, NUL, double quotes, and
/// apostrophes delimit fields. Quote characters do not group or escape content.
/// </summary>
public static class AddProtectFileIndexParser
{
    public static AddProtectIndexParseResult Parse(string? input)
    {
        string trimmed = TrimDelphi(input ?? string.Empty);
        if (trimmed.Length == 0) return AddProtectIndexParseResult.Invalid(AddProtectIndexParseError.Empty);

        List<string> tokens = ExtractStrings(trimmed);
        var indexes = new nint[tokens.Count];
        for (int i = 0; i < tokens.Count; i++)
        {
            string token = TrimDelphi(tokens[i]);
            if (!TryParseDelphiInteger(token, out int value))
                return AddProtectIndexParseResult.Invalid(AddProtectIndexParseError.InvalidInteger, token);
            if (value < 0)
                return AddProtectIndexParseResult.Invalid(AddProtectIndexParseError.Negative);
            indexes[i] = value;
        }

        return AddProtectIndexParseResult.Valid(indexes);
    }

    private static string TrimDelphi(string value)
    {
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value.Substring(start, end - start);
    }

    private static List<string> ExtractStrings(string text)
    {
        var result = new List<string>();
        var token = new System.Text.StringBuilder();
        foreach (char ch in text)
        {
            // Delphi's ExtractStrings folds NUL/CR/LF/quotes into Separators,
            // while the supplied space (plus CR/LF) belongs to WhiteSpace.
            // It stops at the first PChar NUL and does not implement quoted grouping.
            if (ch == '\0') break;
            if (ch is ',' or ';' or '|' or '"' or '\'' or '\r' or '\n')
            {
                AddNonEmpty(result, token);
                continue;
            }
            if (ch == ' ')
            {
                AddNonEmpty(result, token);
                continue;
            }
            token.Append(ch);
        }
        AddNonEmpty(result, token);
        return result;
    }

    private static void AddNonEmpty(List<string> target, System.Text.StringBuilder token)
    {
        string value = token.ToString();
        if (value.Length != 0) target.Add(value);
        token.Clear();
    }

    private static bool TryParseDelphiInteger(string token, out int value)
    {
        value = 0;
        if (token.Length == 0) return false;

        bool negative = false;
        int offset = 0;
        if (token[0] is '+' or '-')
        {
            negative = token[0] == '-';
            offset++;
            if (offset == token.Length) return false;
        }

        string digits = token[offset..];
        bool hexadecimal = false;
        if (digits.StartsWith("$", StringComparison.Ordinal))
        {
            hexadecimal = true;
            digits = digits[1..];
        }
        else if (digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            hexadecimal = true;
            digits = digits[2..];
        }

        if (digits.Length == 0) return false;
        if (!hexadecimal)
        {
            if (!int.TryParse((negative ? "-" : string.Empty) + digits,
                    NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value))
                return false;
            return true;
        }

        if (!uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint raw))
            return false;
        if (negative)
        {
            if (raw > 0x80000000U) return false;
            value = raw == 0x80000000U ? int.MinValue : -(int)raw;
            return true;
        }
        value = unchecked((int)raw);
        return true;
    }
}

/// <summary>
/// C# WinForms port of the recovered TFrmAddProtectFileIndex dialog. Invalid
/// input reports the source message and keeps the dialog open without replacing
/// the last accepted index array.
/// </summary>
public sealed class FrmAddProtectFileIndex : Form
{
    private readonly IAddProtectFileIndexHost _host;
    private readonly TextBox _indexEditor = new();
    private readonly Button _ok = new();
    private readonly Button _cancel = new();
    private nint[] _indexes = [];

    public FrmAddProtectFileIndex(IAddProtectFileIndexHost? host = null)
    {
        _host = host ?? new WinFormsAddProtectFileIndexHost();
        Text = "添加图片序号";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(324, 100);
        Font = new Font("Tahoma", 8.25F, FontStyle.Regular, GraphicsUnit.Point);

        var title = new Label
        {
            Text = "请输入要添加的图片序号（多个序号之间用;或,分隔）",
            Left = 11,
            Top = 8,
            Width = 284,
            Height = 13,
            AutoSize = false
        };
        _indexEditor.SetBounds(11, 32, 305, 21);
        _ok.Text = "确定";
        _ok.SetBounds(156, 67, 75, 25);
        _ok.Click += (_, _) => AcceptIndexes();
        _cancel.Text = "取消";
        _cancel.SetBounds(241, 67, 75, 25);
        _cancel.DialogResult = DialogResult.Cancel;
        Controls.AddRange([title, _indexEditor, _ok, _cancel]);
        AcceptButton = _ok;
        CancelButton = _cancel;
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    [System.ComponentModel.Browsable(false)]
    public string IndexText { get => _indexEditor.Text; set => _indexEditor.Text = value ?? string.Empty; }
    public nint[] Indexes => (nint[])_indexes.Clone();
    public TextBox IndexEditor => _indexEditor;
    public Button OkButton => _ok;
    public Button CancelDialogButton => _cancel;

    /// <summary>Run the original OK handler; useful to the host and deterministic tests.</summary>
    public AddProtectIndexParseResult AcceptIndexes()
    {
        AddProtectIndexParseResult parsed = AddProtectFileIndexParser.Parse(_indexEditor.Text);
        if (!parsed.Success)
        {
            string message = parsed.Error switch
            {
                AddProtectIndexParseError.Empty => "图片序号不能为空",
                AddProtectIndexParseError.InvalidInteger => $"{parsed.ErrorToken} 不是一个有效的数字",
                AddProtectIndexParseError.Negative => "图片序号不能小于0",
                _ => string.Empty
            };
            _host.ShowInformation(this, message, "提示", MessageBoxIcon.Information);
            return parsed;
        }

        _indexes = parsed.Indexes;
        DialogResult = DialogResult.OK;
        return parsed;
    }
}
