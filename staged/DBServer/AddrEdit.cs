// Port of GameOfGeeM2/DBServer/AddrEdit.pas and AddrEdit.dfm.
// The Delphi form has nine TStringGrid columns: one select-gate address followed by
// four game-gate address/port pairs. Its file path and legacy text encoding are supplied
// through IAddrEditHost instead of reaching into the Delphi DBShare globals.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

public interface IAddrEditHost
{
    string GateConfigFileName { get; }
    Encoding LegacyEncoding { get; }
    void ShowError(string message);
}

/// <summary>One parsed row from !ServerInfo.txt, retaining the source text as entered.</summary>
public sealed record AddrRouteRow(string SelectGateAddress, IReadOnlyList<(string Address, string Port)> GameGates);

/// <summary>
/// WinForms replacement for the recovered VCL TFrmEditAddr. The file format is a
/// whitespace-delimited select-gate address followed by address/port pairs. Blank and
/// semicolon-comment lines are ignored. This form does not validate IP syntax or ports;
/// the Delphi editor only trimmed and serialized these cells.
/// </summary>
public sealed class TFrmEditAddr : Form
{
    private const int RouteColumns = 9; // select-gate + four (game-gate, port) pairs from AddrEdit.dfm
    private const int GameGatePairCount = (RouteColumns - 1) / 2;
    private readonly IAddrEditHost _host;
    private readonly DataGridView _addrGrid;
    private readonly NumericUpDown _rowCount;

    public DataGridView AddrGrid => _addrGrid;
    public NumericUpDown ERowCount => _rowCount;

    public TFrmEditAddr(IAddrEditHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "网关地址编辑";
        StartPosition = FormStartPosition.CenterParent;
        Width = 930;
        Height = 410;
        MinimumSize = new System.Drawing.Size(720, 300);

        _addrGrid = CreateGrid();
        _rowCount = new NumericUpDown
        {
            Minimum = int.MinValue,
            Maximum = int.MaxValue,
            Value = 8,
            Width = 64,
            DecimalPlaces = 0,
            ThousandsSeparator = false
        };

        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 46,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(8, 7, 8, 5),
            WrapContents = false
        };
        bottom.Controls.Add(new Label { Text = "行数:", AutoSize = true, Padding = new Padding(0, 5, 0, 0) });
        bottom.Controls.Add(_rowCount);
        var applyRows = new Button { Text = "应用行数(&S)", AutoSize = true };
        applyRows.Click += (_, _) => BtnApplyRowClick();
        bottom.Controls.Add(applyRows);
        bottom.Controls.Add(new Label { AutoSize = true, Width = 12 });
        var applyClose = new Button { Text = "确定(&O)", AutoSize = true };
        applyClose.Click += (_, _) => BtnApplyAndCloseClick();
        bottom.Controls.Add(applyClose);

        Controls.Add(_addrGrid);
        Controls.Add(bottom);
        FormCreate();
    }

    private static DataGridView CreateGrid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = true,
            RowHeadersVisible = false,
            ColumnCount = RouteColumns,
            RowCount = 9,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            MultiSelect = false
        };
        return grid;
    }

    /// <summary>Equivalent to FormCreate; the DFM starts with nine rows and nine columns.</summary>
    public void FormCreate()
    {
        _rowCount.Value = 8;
        _addrGrid.ColumnCount = RouteColumns;
        _addrGrid.RowCount = 9;
        _addrGrid.Rows[0].Cells[0].Value = "角色选择网关地址";
        _addrGrid.Rows[0].Cells[1].Value = "游戏网关";
        _addrGrid.Rows[0].Cells[2].Value = "端口";
        _addrGrid.Rows[0].Cells[3].Value = "游戏网关";
        _addrGrid.Rows[0].Cells[4].Value = "端口";
        _addrGrid.Rows[0].Cells[5].Value = "游戏网关";
        _addrGrid.Rows[0].Cells[6].Value = "端口";
        _addrGrid.Rows[0].Cells[7].Value = "游戏网关";
        _addrGrid.Rows[0].Cells[8].Value = "端口";
        _addrGrid.Rows[0].ReadOnly = true;
    }

    /// <summary>Matches BtnApplyRowClick: a count below one is clamped to one.</summary>
    public void BtnApplyRowClick()
    {
        if (_rowCount.Value < 1)
            _rowCount.Value = 1;
        SetDataRowCount(decimal.ToInt32(_rowCount.Value));
    }

    private void SetDataRowCount(int count)
    {
        int wantedRows = Math.Max(2, checked(count + 1)); // retain the fixed header row
        if (_addrGrid.RowCount < wantedRows)
            _addrGrid.RowCount = wantedRows;
        else if (_addrGrid.RowCount > wantedRows)
            _addrGrid.RowCount = wantedRows;
    }

    /// <summary>Loads !ServerInfo.txt, then displays the modal editor like TFrmEditAddr.Open.</summary>
    public DialogResult Open(IWin32Window? owner = null)
    {
        ClearRows();
        List<string> lines;
        try
        {
            lines = File.ReadAllLines(_host.GateConfigFileName, _host.LegacyEncoding).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _host.ShowError(_host.GateConfigFileName + " 读取异常！！！");
            lines = new List<string>();
        }

        int targetRow = 1;
        foreach (var raw in lines)
        {
            string line = TrimDelphi(raw);
            if (line.Length == 0 || line[0] == ';')
                continue;

            var fields = SplitDelphiTokens(line);
            if (fields.Count == 0)
                continue;

            EnsureDataRow(targetRow);
            _addrGrid.Rows[targetRow].Cells[0].Value = fields[0];

            int fieldIndex = 1;
            for (int gateIndex = 0; gateIndex < GameGatePairCount && fieldIndex < fields.Count; gateIndex++)
            {
                _addrGrid.Rows[targetRow].Cells[gateIndex * 2 + 1].Value = fields[fieldIndex++];
                if (fieldIndex < fields.Count)
                    _addrGrid.Rows[targetRow].Cells[gateIndex * 2 + 2].Value = fields[fieldIndex++];
            }

            // The source increments to the next row after each valid record, leaving
            // an empty row at the bottom when the configured count is exhausted.
            targetRow++;
            EnsureDataRow(targetRow);
        }

        return ShowDialog(owner);
    }

    /// <summary>Open without showing, useful to host integration and headless file-rule checks.</summary>
    public void LoadRows(IEnumerable<string> sourceLines)
    {
        ClearRows();
        int targetRow = 1;
        foreach (var raw in sourceLines)
        {
            string line = TrimDelphi(raw);
            if (line.Length == 0 || line[0] == ';') continue;
            var fields = SplitDelphiTokens(line);
            if (fields.Count == 0) continue;
            EnsureDataRow(targetRow);
            _addrGrid.Rows[targetRow].Cells[0].Value = fields[0];
            int fieldIndex = 1;
            for (int gateIndex = 0; gateIndex < GameGatePairCount && fieldIndex < fields.Count; gateIndex++)
            {
                _addrGrid.Rows[targetRow].Cells[gateIndex * 2 + 1].Value = fields[fieldIndex++];
                if (fieldIndex < fields.Count) _addrGrid.Rows[targetRow].Cells[gateIndex * 2 + 2].Value = fields[fieldIndex++];
            }
            targetRow++;
            EnsureDataRow(targetRow);
        }
    }

    private void ClearRows()
    {
        for (int row = 1; row < _addrGrid.RowCount; row++)
            for (int column = 0; column < _addrGrid.ColumnCount; column++)
                _addrGrid.Rows[row].Cells[column].Value = string.Empty;
    }

    private void EnsureDataRow(int row)
    {
        if (row >= _addrGrid.RowCount)
            _addrGrid.RowCount = row + 1;
    }

    /// <summary>
    /// Recreates HUtil32.GetValidStr3's whitespace tokenizer: spaces/tabs separate fields,
    /// leading delimiter runs are skipped, and embedded empty fields are not returned.
    /// </summary>
    public static IReadOnlyList<string> SplitDelphiTokens(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var tokens = new List<string>();
        int position = 0;
        while (position < line.Length)
        {
            while (position < line.Length && IsDelimiter(line[position])) position++;
            if (position >= line.Length) break;
            int start = position;
            while (position < line.Length && !IsDelimiter(line[position])) position++;
            tokens.Add(line[start..position]);
        }
        return tokens;
    }

    private static bool IsDelimiter(char value) => value is ' ' or '\t';

    /// <summary>Matches SysUtils.Trim by removing only leading/trailing code units through U+0020.</summary>
    private static string TrimDelphi(string value)
    {
        int start = 0, end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value[start..end];
    }

    /// <summary>Returns the editor's exact serialization: trimmed cells plus trailing spaces.</summary>
    public IReadOnlyList<string> BuildSaveLines()
    {
        var result = new List<string>(_addrGrid.RowCount - 1);
        for (int row = 1; row < _addrGrid.RowCount; row++)
        {
            string line = TrimDelphi(Cell(row, 0));
            if (line.Length > 0)
            {
                line += " ";
                for (int column = 1; column < _addrGrid.ColumnCount; column++)
                    line += TrimDelphi(Cell(row, column)) + " ";
            }
            result.Add(line);
        }
        return result;
    }

    public void BtnApplyAndCloseClick()
    {
        try
        {
            File.WriteAllLines(_host.GateConfigFileName, BuildSaveLines(), _host.LegacyEncoding);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _host.ShowError(_host.GateConfigFileName + " 保存异常！！！");
        }
        Close();
    }

    private string Cell(int row, int column) => Convert.ToString(_addrGrid.Rows[row].Cells[column].Value, CultureInfo.CurrentCulture) ?? string.Empty;

    /// <summary>Converts parsed tokens to the four visible game-gate pairs; extra pairs are ignored.</summary>
    public static AddrRouteRow ParseRouteLine(string line)
    {
        string trimmed = TrimDelphi(line ?? string.Empty);
        if (trimmed.Length == 0 || trimmed[0] == ';')
            return new AddrRouteRow(string.Empty, Array.Empty<(string Address, string Port)>());
        var tokens = SplitDelphiTokens(trimmed);
        if (tokens.Count == 0) return new AddrRouteRow(string.Empty, Array.Empty<(string Address, string Port)>());
        var gates = new List<(string Address, string Port)>();
        for (int i = 1; i < tokens.Count && gates.Count < GameGatePairCount; i += 2)
            gates.Add((tokens[i], i + 1 < tokens.Count ? tokens[i + 1] : string.Empty));
        return new AddrRouteRow(tokens[0], gates);
    }
}
