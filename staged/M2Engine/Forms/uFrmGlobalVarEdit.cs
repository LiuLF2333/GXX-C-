using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Host services used by the global G/A variable editor.</summary>
public interface IGlobalVarEditHost
{
    int[] GlobalVal { get; }
    string[] GlobalAVal { get; }
    bool Confirm(string message, string title);
    string ReadDescription(string section, string key, string defaultValue);
    void WriteDescription(string section, string key, string value);
}

public sealed class GlobalVarEditRow
{
    public required string Name { get; set; }
    public string Value { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

/// <summary>
/// Behavior of the Delphi form, kept separate from WinForms so the save and
/// refresh rules can be exercised without a UI host.
/// </summary>
public sealed class GlobalVarEditSession
{
    private readonly IGlobalVarEditHost _host;
    private readonly bool _isG;

    public GlobalVarEditSession(int variableType, IGlobalVarEditHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _isG = variableType == 0;
        var count = _isG ? host.GlobalVal.Length : host.GlobalAVal.Length;
        Rows = new List<GlobalVarEditRow>(count);
        for (var i = 0; i < count; i++)
        {
            Rows.Add(new GlobalVarEditRow
            {
                Name = (_isG ? "G" : "A") + i.ToString(CultureInfo.InvariantCulture),
                Value = _isG
                    ? host.GlobalVal[i].ToString(CultureInfo.InvariantCulture)
                    : host.GlobalAVal[i] ?? string.Empty,
                Description = host.ReadDescription(_isG ? "VarG" : "VarA", i.ToString(CultureInfo.InvariantCulture), string.Empty)
            });
        }
        Title = _isG ? "全局G变量编辑" : "全局A变量编辑";
    }

    public string Title { get; }
    public List<GlobalVarEditRow> Rows { get; }
    public bool SaveEnabled { get; private set; }
    public bool SaveDescriptionEnabled { get; private set; }

    public void SetCell(int column, int row, string value)
    {
        if (row < 0 || row >= Rows.Count || column < 0 || column > 2)
            throw new ArgumentOutOfRangeException(row < 0 || row >= Rows.Count ? nameof(row) : nameof(column));
        switch (column)
        {
            case 1:
                Rows[row].Value = value;
                SaveEnabled = true;
                break;
            case 2:
                Rows[row].Description = value;
                SaveDescriptionEnabled = true;
                break;
            default:
                Rows[row].Name = value;
                // Delphi enables the description-save button for every edited
                // column other than the value column, including the name cell.
                SaveDescriptionEnabled = true;
                break;
        }
    }

    public void ClearValues()
    {
        if (_host.Confirm(_isG ? "是否确定清除所有G变量？" : "是否确定清除所有A变量？", "提示"))
        {
            if (_isG)
            {
                Array.Clear(_host.GlobalVal);
                for (var i = 0; i < Rows.Count; i++) Rows[i].Value = "0";
            }
            else
            {
                Array.Fill(_host.GlobalAVal, string.Empty);
                for (var i = 0; i < Rows.Count; i++) Rows[i].Value = string.Empty;
            }
        }

        // The Delphi handler enables Save even when the confirmation is declined.
        SaveEnabled = true;
    }

    public void RefreshValues()
    {
        if (_isG)
        {
            for (var i = 0; i < Rows.Count; i++) Rows[i].Value = _host.GlobalVal[i].ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            for (var i = 0; i < Rows.Count; i++) Rows[i].Value = _host.GlobalAVal[i] ?? string.Empty;
        }
        SaveEnabled = false;
    }

    public void SaveValues()
    {
        if (_host.Confirm(_isG ? "是否保存G变量修改？" : "是否保存A变量修改？", "提示"))
        {
            if (_isG)
            {
                for (var i = 0; i < Rows.Count; i++)
                    _host.GlobalVal[i] = ParseDelphiIntDef(Rows[i].Value, 0);
            }
            else
            {
                for (var i = 0; i < Rows.Count; i++) _host.GlobalAVal[i] = Rows[i].Value;
            }
        }
        SaveEnabled = false;
    }

    public void SaveDescriptions()
    {
        var section = _isG ? "VarG" : "VarA";
        for (var i = 0; i < Rows.Count; i++)
            _host.WriteDescription(section, i.ToString(CultureInfo.InvariantCulture), Rows[i].Description);
        SaveDescriptionEnabled = false;
    }

    private static int ParseDelphiIntDef(string? text, int defaultValue)
    {
        if (text is null) return defaultValue;
        // StrToIntDef accepts an optional sign before hexadecimal values using
        // Delphi ($1234), C++ (0x1234), or x1234 syntax. Parse digits as a 32-bit
        // bit pattern, then preserve Delphi's unchecked negation.
        ReadOnlySpan<char> numeric = DelphiTrimStart(text.AsSpan());
        int sign = 1;
        if (numeric.Length > 0 && numeric[0] is '+' or '-')
        {
            if (numeric[0] == '-') sign = -1;
            numeric = numeric[1..];
        }
        ReadOnlySpan<char> hexDigits = default;
        if (numeric.Length > 1 && numeric[0] == '$')
            hexDigits = numeric[1..];
        else if (numeric.Length > 2 && numeric[0] == '0' && numeric[1] is 'x' or 'X')
            hexDigits = numeric[2..];
        else if (numeric.Length > 1 && numeric[0] is 'x' or 'X')
            hexDigits = numeric[1..];

        if (!hexDigits.IsEmpty &&
            int.TryParse(hexDigits, NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out int hex))
            return sign < 0 ? unchecked(-hex) : hex;

        ReadOnlySpan<char> decimalNumber = text.AsSpan();
        int leading = 0;
        while (leading < decimalNumber.Length && decimalNumber[leading] <= '\u0020') leading++;
        decimalNumber = decimalNumber[leading..];
        if (int.TryParse(decimalNumber, NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out int result))
            return result;
        return defaultValue;
    }

    private static ReadOnlySpan<char> DelphiTrimStart(ReadOnlySpan<char> value)
    {
        int start = 0;
        while (start < value.Length && value[start] <= '\u0020') start++;
        return value[start..];
    }
}

/// <summary>WinForms implementation of TFrmGlobalVarEdit.</summary>
public sealed class GlobalVarEditForm : Form
{
    private readonly GlobalVarEditSession _session;
    private readonly IGlobalVarEditHost _host;
    private readonly DataGridView _grid = new();
    private readonly Button _clear = new();
    private readonly Button _refresh = new();
    private readonly Button _save = new();
    private readonly Button _saveDescriptions = new();

    public GlobalVarEditForm(int variableType, IGlobalVarEditHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _session = new GlobalVarEditSession(variableType, host);
        Text = _session.Title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(733, 546);
        MaximizeBox = false;
        MinimizeBox = false;

        _grid.Location = new Point(8, 8);
        _grid.Size = new Size(717, 497);
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.RowHeadersVisible = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        _grid.Columns.Add("Name", "变量名");
        _grid.Columns.Add("Value", "变量值");
        _grid.Columns.Add("Description", "变量备注");
        _grid.Columns[0].Width = 64;
        _grid.Columns[1].Width = 333;
        _grid.Columns[2].Width = 291;
        _grid.Rows.Add(_session.Rows.Count);
        for (var i = 0; i < _session.Rows.Count; i++)
        {
            var row = _session.Rows[i];
            _grid.Rows[i].Cells[0].Value = row.Name;
            _grid.Rows[i].Cells[1].Value = row.Value;
            _grid.Rows[i].Cells[2].Value = row.Description;
        }
        _grid.CellEndEdit += GridCellEndEdit;
        Controls.Add(_grid);

        ConfigureButton(_clear, "全部清除", new Point(8, 512), new Size(75, 25), ClearClick);
        ConfigureButton(_refresh, "刷新变量值", new Point(88, 512), new Size(75, 25), RefreshClick);
        ConfigureButton(_save, "保存变量修改", new Point(532, 512), new Size(93, 25), SaveClick);
        ConfigureButton(_saveDescriptions, "保存备注修改", new Point(632, 512), new Size(93, 25), SaveDescriptionsClick);
        _save.Enabled = false;
        _saveDescriptions.Enabled = false;
    }

    public DataGridView VariableGrid => _grid;
    public Button SaveButton => _save;
    public Button SaveDescriptionButton => _saveDescriptions;
    public GlobalVarEditSession Session => _session;

    public static bool ShowFor(int variableType, IGlobalVarEditHost host, IWin32Window? owner = null)
    {
        using var form = new GlobalVarEditForm(variableType, host);
        return form.ShowDialog(owner) == DialogResult.OK;
    }

    private void ConfigureButton(Button button, string caption, Point location, Size size, EventHandler handler)
    {
        button.Text = caption;
        button.Location = location;
        button.Size = size;
        button.Click += handler;
        Controls.Add(button);
    }

    private void GridCellEndEdit(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        var value = Convert.ToString(_grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value, CultureInfo.CurrentCulture) ?? string.Empty;
        _session.SetCell(e.ColumnIndex, e.RowIndex, value);
        SyncButtons();
    }

    private void ClearClick(object? sender, EventArgs e)
    {
        _session.ClearValues();
        SyncGridValues();
        SyncButtons();
    }

    private void RefreshClick(object? sender, EventArgs e)
    {
        _session.RefreshValues();
        SyncGridValues();
        SyncButtons();
    }

    private void SaveClick(object? sender, EventArgs e)
    {
        _session.SaveValues();
        SyncButtons();
    }

    private void SaveDescriptionsClick(object? sender, EventArgs e)
    {
        _session.SaveDescriptions();
        SyncButtons();
    }

    private void SyncGridValues()
    {
        for (var i = 0; i < _session.Rows.Count; i++)
            _grid.Rows[i].Cells[1].Value = _session.Rows[i].Value;
    }

    private void SyncButtons()
    {
        _save.Enabled = _session.SaveEnabled;
        _saveDescriptions.Enabled = _session.SaveDescriptionEnabled;
    }
}
