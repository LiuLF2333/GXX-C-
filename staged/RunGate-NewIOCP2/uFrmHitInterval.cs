using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>Host access to the shared hit interval array and its INI file.</summary>
public interface IHitIntervalHost
{
    int Count { get; }
    uint GetInterval(int index);
    void SetInterval(int index, uint value);
    string IniFileName { get; }
    void WriteInteger(string fileName, string section, string key, int value);
    void ShowInvalidValue(string message, string title);
}

/// <summary>Grid behavior from uFrmHitInterval.pas, kept separate for validation.</summary>
public static class HitIntervalRules
{
    public static string RowLabel(int index) => "攻击加速+" + index.ToString(CultureInfo.InvariantCulture);

    /// <summary>Parses the integer formats accepted by Delphi SysUtils.StrToIntDef.</summary>
    public static int ParseDelphiInteger(string? text, int defaultValue = 0)
    {
        if (text is null) return defaultValue;
        int start = 0;
        int end = text.Length;
        while (start < end && text[start] <= '\u0020') start++;
        while (end > start && text[end - 1] <= '\u0020') end--;
        string value = text[start..end];
        if (value.Length == 0) return defaultValue;
        string signedValue = value;

        int sign = 1;
        if (value[0] is '+' or '-')
        {
            if (value[0] == '-') sign = -1;
            value = value[1..];
        }
        if (value.Length == 0) return defaultValue;

        if (value[0] == '$')
        {
            ReadOnlySpan<char> digits = value.AsSpan(1);
            if (digits.IsEmpty || !uint.TryParse(digits, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint hex))
                return defaultValue;
            if (sign < 0)
            {
                if (hex > 0x80000000U) return defaultValue;
                return hex == 0x80000000U ? int.MinValue : -(int)hex;
            }
            return unchecked((int)hex);
        }

        return int.TryParse(signedValue, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : defaultValue;
    }

    /// <summary>
    /// Parses values in order and updates shared values immediately, matching the Delphi
    /// loop: if a later cell is zero or invalid, earlier entries have already changed.
    /// Delphi checks only zero (despite the message saying greater than zero), so negative
    /// Int32 values are accepted and narrowed to the DWORD representation unchecked.
    /// </summary>
    public static bool TryApply(
        IReadOnlyList<string?> cellValues,
        IHitIntervalHost host,
        out int invalidIndex)
    {
        ArgumentNullException.ThrowIfNull(cellValues);
        ArgumentNullException.ThrowIfNull(host);
        invalidIndex = -1;

        int count = host.Count;
        for (int i = 0; i < count; i++)
        {
            string? text = i < cellValues.Count ? cellValues[i] : null;
            int value = ParseDelphiInteger(text);

            if (value == 0)
            {
                invalidIndex = i;
                return false;
            }

            host.SetInterval(i, unchecked((uint)value));
        }

        for (int i = 0; i < count; i++)
            host.WriteInteger(host.IniFileName, "Intervals", "Speed" + i.ToString(CultureInfo.InvariantCulture),
                unchecked((int)host.GetInterval(i)));

        return true;
    }
}

/// <summary>WinForms port of the fixed-size hit-interval editor dialog.</summary>
public sealed class TFrmHitInterval : Form
{
    private readonly IHitIntervalHost _host;
    private readonly DataGridView _grid;

    public TFrmHitInterval(IHitIntervalHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "攻击间隔设置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(195, 518);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Tahoma", 8.25f, FontStyle.Regular, GraphicsUnit.Point);

        var group = new GroupBox
        {
            Text = "攻击间隔设置",
            Location = Point.Empty,
            Size = new Size(195, 487),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };
        _grid = new DataGridView
        {
            Location = new Point(6, 20),
            Size = new Size(183, 460),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            ColumnHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            MultiSelect = false,
            AutoGenerateColumns = false,
            BackgroundColor = SystemColors.Control,
            GridColor = SystemColors.ControlDark,
            BorderStyle = BorderStyle.None,
            RowTemplate = { Height = 18 },
            ColumnHeadersHeight = 18,
            EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2
        };
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Action", Width = 80, SortMode = DataGridViewColumnSortMode.NotSortable });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Interval", Width = 80, SortMode = DataGridViewColumnSortMode.NotSortable });

        _grid.Rows.Add("攻击加速", "间隔检测");
        for (int i = 0; i < host.Count; i++)
            _grid.Rows.Add(HitIntervalRules.RowLabel(i), host.GetInterval(i).ToString(CultureInfo.InvariantCulture));
        group.Controls.Add(_grid);
        Controls.Add(group);

        var bottom = new Panel
        {
            Location = new Point(0, 487),
            Size = new Size(195, 31),
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
        };
        var ok = new Button { Text = "确定", Location = new Point(119, 4), Size = new Size(75, 25) };
        ok.Click += SaveAndClose;
        bottom.Controls.Add(ok);
        Controls.Add(bottom);
    }

    public static bool ShowFrmHitInterval(IHitIntervalHost host, IWin32Window? owner = null)
    {
        using var form = new TFrmHitInterval(host);
        return form.ShowDialog(owner) == DialogResult.OK;
    }

    private void SaveAndClose(object? sender, EventArgs e)
    {
        var values = new string?[_host.Count];
        for (int i = 0; i < values.Length; i++)
            values[i] = _grid.Rows[i + 1].Cells[1].Value?.ToString();

        if (!HitIntervalRules.TryApply(values, _host, out int invalidIndex))
        {
            _host.ShowInvalidValue("输入的数据必须大于0", "错误");
            _grid.CurrentCell = _grid.Rows[invalidIndex + 1].Cells[1];
            if (_grid.CanFocus) _grid.Focus();
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}
