// C# port of M2Engine/Forms/uFrmItemDropLog.pas.
// The source loads a text log into a VirtualStringTree, inserts qualifying rows in reverse
// file order, and always reports True from ShowFrmItemDropLog (even when the dialog is canceled).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

public sealed record DropItemLogData(DateTime DropDate, string ItemOwner, string DropMonName,
    string MapName, int X, int Y)
{
    public string[] ToCells() =>
    [
        DropDate.ToString("yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture),
        ItemOwner,
        DropMonName,
        MapName,
        string.Format(CultureInfo.InvariantCulture, "{0}, {1}", X, Y)
    ];
}

/// <summary>File encoding and modal VCL behavior are owned by the server host.</summary>
public interface IItemDropLogHost
{
    string ItemDropLogDirectory { get; }
    Encoding LegacyEncoding { get; }
    bool FileExists(string fileName);
    IReadOnlyList<string> ReadAllLines(string fileName, Encoding encoding);
    DialogResult ShowModal(Form form);
}

/// <summary>Pure parsing rules corresponding to LoadLog and the VirtualStringTree columns.</summary>
public static class ItemDropLogParser
{
    /// <summary>
    /// The Delphi code passes the requested MapName but compares it against token 4
    /// (DropMonName); this observable source quirk is kept for compatibility.
    /// </summary>
    public static bool IncludesMonster(string requestedMapName, string dropMonsterName) =>
        requestedMapName == "*" || string.Equals(requestedMapName, dropMonsterName, StringComparison.OrdinalIgnoreCase);

    /// <summary>Loads newest file line first, matching the descending source loop.</summary>
    public static IReadOnlyList<DropItemLogData> ParseLines(IEnumerable<string> lines, string requestedMapName,
        CultureInfo? currentCulture = null)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(requestedMapName);

        var settings = (CultureInfo)(currentCulture ?? CultureInfo.CurrentCulture).Clone();
        settings.DateTimeFormat.DateSeparator = "-";
        settings.DateTimeFormat.TimeSeparator = ":";
        var source = new List<string>(lines);
        var result = new List<DropItemLogData>();
        for (int i = source.Count - 1; i >= 0; i--)
        {
            string remainder = source[i] ?? string.Empty;
            string[] fields = new string[7];
            for (int field = 0; field < fields.Length; field++)
                remainder = TakeToken(remainder, out fields[field]);

            // StrToDateTime in the Delphi unit is not protected by a per-row catch. Keep
            // malformed date records as a load error instead of silently dropping them.
            DateTime date = DateTime.Parse(fields[0] + " " + fields[1], settings, DateTimeStyles.None);
            if (date.ToOADate() <= 0 || !IncludesMonster(requestedMapName, fields[3])) continue;

            result.Add(new DropItemLogData(date, fields[2], fields[3], fields[4],
                ParseDelphiIntegerDefault(fields[5]), ParseDelphiIntegerDefault(fields[6])));
        }
        return result;
    }

    /// <summary>SysUtils.StrToIntDef-compatible Int32 parser with decimal and Delphi/C-style hex prefixes.</summary>
    public static int ParseDelphiIntegerDefault(string value)
    {
        ReadOnlySpan<char> numeric = (value ?? string.Empty).AsSpan();
        int leadingSpaces = 0;
        while (leadingSpaces < numeric.Length && numeric[leadingSpaces] == ' ') leadingSpaces++;
        numeric = numeric[leadingSpaces..];
        if (numeric.IsEmpty) return 0;

        int sign = 1;
        if (numeric[0] is '+' or '-')
        {
            if (numeric[0] == '-') sign = -1;
            numeric = numeric[1..];
        }
        if (numeric.IsEmpty) return 0;

        bool hexadecimal;
        if (numeric[0] == '$')
        {
            numeric = numeric[1..];
            hexadecimal = true;
        }
        else if (numeric.Length >= 2 && numeric[0] == '0' && (numeric[1] is 'x' or 'X'))
        {
            numeric = numeric[2..];
            hexadecimal = true;
        }
        else if (numeric[0] is 'x' or 'X')
        {
            numeric = numeric[1..];
            hexadecimal = true;
        }
        else
        {
            hexadecimal = false;
        }

        if (hexadecimal)
        {
            if (numeric.IsEmpty || !uint.TryParse(numeric, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint hex)) return 0;
            int signedBits = unchecked((int)hex);
            return sign < 0 ? unchecked(-signedBits) : signedBits;
        }

        string decimalValue = sign < 0 ? "-" + numeric.ToString() : numeric.ToString();
        return int.TryParse(decimalValue, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number) ? number : 0;
    }

    // Same repeated-space/tab skipping as HUtil32.GetValidStr3(str, ..., [' ', #9]).
    private static string TakeToken(string input, out string token)
    {
        int start = 0;
        while (start < input.Length && (input[start] == ' ' || input[start] == '\t')) start++;
        if (start == input.Length) { token = string.Empty; return string.Empty; }
        int end = input.IndexOfAny([' ', '\t'], start);
        if (end < 0) { token = input[start..]; return string.Empty; }
        token = input[start..end];
        return end + 1 < input.Length ? input[(end + 1)..] : string.Empty;
    }
}

/// <summary>WinForms equivalent of the DFM dialog and its five-column virtual tree.</summary>
public sealed class ItemDropLogForm : Form
{
    private static readonly (string Header, int Width)[] Columns =
    [
        ("掉落时间", 130), ("物品拥有者", 100), ("掉落怪物", 80), ("地图", 80), ("坐标", 80)
    ];

    private readonly IItemDropLogHost _host;
    private readonly DataGridView _logs = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        RowHeadersVisible = false,
        MultiSelect = true,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoGenerateColumns = false,
        ScrollBars = ScrollBars.Vertical
    };

    public ItemDropLogForm(IItemDropLogHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(525, 501);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        KeyPreview = true;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Tahoma", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
        foreach (var column in Columns)
            _logs.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = column.Header,
                Width = column.Width,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter }
            });
        Controls.Add(_logs);
        KeyPress += HandleFormKeyPress;
    }

    public IReadOnlyList<DropItemLogData> Rows { get; private set; } = Array.Empty<DropItemLogData>();
    public DataGridView LogGrid => _logs;

    public void LoadLog(string fileName, string mapName)
    {
        if (!_host.FileExists(fileName))
        {
            SetRows(Array.Empty<DropItemLogData>());
            return;
        }
        var lines = _host.ReadAllLines(fileName, _host.LegacyEncoding);
        SetRows(ItemDropLogParser.ParseLines(lines, mapName));
    }

    public void LoadItem(string itemName, string mapName)
    {
        Text = itemName + " 掉落日志";
        // The Pascal source concatenates the configured directory verbatim (including its
        // expected trailing separator), rather than applying Path.Combine normalization.
        LoadLog(_host.ItemDropLogDirectory + itemName + ".txt", mapName);
    }

    /// <summary>The Delphi wrapper ignores ModalResult and returns True after ShowModal.</summary>
    public static bool ShowFrmItemDropLog(IItemDropLogHost host, string itemName, string mapName)
    {
        using var form = new ItemDropLogForm(host);
        form.LoadItem(itemName, mapName);
        host.ShowModal(form);
        return true;
    }

    private void SetRows(IReadOnlyList<DropItemLogData> rows)
    {
        Rows = rows;
        _logs.Rows.Clear();
        foreach (DropItemLogData row in rows) _logs.Rows.Add(row.ToCells());
    }

    private void HandleFormKeyPress(object? sender, KeyPressEventArgs e)
    {
        if (e.KeyChar != (char)Keys.Escape) return;
        DialogResult = DialogResult.Cancel;
        e.Handled = true;
    }
}
