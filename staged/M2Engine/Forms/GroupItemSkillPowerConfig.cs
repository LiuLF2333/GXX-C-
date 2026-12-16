using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>A single skill name exposed by the migrated magic catalog.</summary>
public sealed record SkillPowerMagic(ushort MagicId, string Name);

/// <summary>
/// Host-owned state corresponding to ViewList2's SelGroupItem and its two
/// one-based arrays [1..114]. The catalog lookup must implement Delphi's
/// FindMagic(id, mtHum), then FindMagic(id, mtContinuous) fallback.
/// </summary>
public sealed class GroupItemSkillPowerContext
{
    public int? SelectedGroupIndex { get; init; }
    public byte[] AttackPercent { get; init; } = new byte[115];
    public byte[] DefensePercent { get; init; } = new byte[115];
    public Func<ushort, SkillPowerMagic?> FindHumanMagic { get; init; } = _ => null;
    public Func<ushort, SkillPowerMagic?> FindContinuousMagic { get; init; } = _ => null;

    internal void Validate()
    {
        ArgumentNullException.ThrowIfNull(AttackPercent);
        ArgumentNullException.ThrowIfNull(DefensePercent);
        ArgumentNullException.ThrowIfNull(FindHumanMagic);
        ArgumentNullException.ThrowIfNull(FindContinuousMagic);
        if (AttackPercent.Length < 115)
            throw new ArgumentException("AttackPercent must preserve Delphi indexes 1..114 (length >= 115).", nameof(AttackPercent));
        if (DefensePercent.Length < 115)
            throw new ArgumentException("DefensePercent must preserve Delphi indexes 1..114 (length >= 115).", nameof(DefensePercent));
    }

    public SkillPowerMagic? FindMagic(ushort id) => FindHumanMagic(id) ?? FindContinuousMagic(id);
}

/// <summary>
/// WinForms port of TFrmGroupItemSkillPower. The Delphi form has 3 columns,
/// an editable skill grid, 114 skill values (IDs 1..114), and one OK button.
/// Its Pascal loop uses RowCount=115 and iterates 0..114 while addressing row
/// I+1 and Sel*Percent[I+1], which attempts index 115 outside both the grid's
/// 0..114 rows and Delphi arrays [1..114]. The port keeps the declared array
/// bounds and presents exactly the 114 valid skill rows, avoiding that source
/// off-by-one access while retaining all valid entries.
/// </summary>
public sealed class GroupItemSkillPowerConfigForm : Form
{
    public const int FirstSkillId = 1;
    public const int LastSkillId = 114;
    public const int GridRowCount = LastSkillId + 1;

    private static readonly ushort[] InvalidMagicIds =
    {
        2, 3, 4, 8, 14, 15, 16, 17, 18, 19, 20, 21,
        28, 29, 30, 31, 32, 34, 38, 41, 48, 49, 50, 55,
        67, 68, 70, 71, 72, 73, 74, 75, 76, 77, 78, 79, 80
    };

    private readonly GroupItemSkillPowerContext _context;
    private readonly DataGridView _grid;

    public GroupItemSkillPowerConfigForm(GroupItemSkillPowerContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _context.Validate();
        Text = context.SelectedGroupIndex is int index
            ? $"套装编号{index}的技能威力百分比设置"
            : "套装技能威力百分比设置";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(506, 599);

        _grid = new DataGridView
        {
            Name = "StringGridSkillPower",
            Location = new Point(8, 8),
            Size = new Size(489, 553),
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeColumns = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            ColumnHeadersVisible = false,
            RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing
        };
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "SkillName", Width = 180, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "AttackPercent", Width = 155 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "DefensePercent", Width = 145 });
        _grid.Rows.Add(GridRowCount);
        _grid.Rows[0].SetValues("技能名称", "增加技能伤害百分比", "增加技能防御百分比");
        _grid.Rows[0].Frozen = true;
        _grid.Rows[0].Height = 24;
        PopulateRows();

        var okButton = new Button
        {
            Name = "Button1",
            Text = "确定",
            Location = new Point(424, 568),
            Size = new Size(75, 25),
            DialogResult = DialogResult.None
        };
        okButton.Click += (_, _) => CommitAndClose();
        AcceptButton = okButton;
        Controls.Add(_grid);
        Controls.Add(okButton);
    }

    public DataGridView SkillGrid => _grid;

    /// <summary>Commits the grid exactly as the OK button does; Cancel has no side effects.</summary>
    public void CommitEdits() => CommitAndClose();

    private void PopulateRows()
    {
        for (int magicId = FirstSkillId; magicId <= LastSkillId; magicId++)
        {
            var rowIndex = magicId;
            SkillPowerMagic? magic = _context.FindMagic((ushort)magicId);
            string name = magic?.Name ?? string.Empty;
            if (magic is not null && Array.IndexOf(InvalidMagicIds, magic.MagicId) >= 0)
                name += "[无效]";
            _grid.Rows[rowIndex].SetValues(
                name,
                _context.AttackPercent[magicId].ToString(CultureInfo.InvariantCulture),
                _context.DefensePercent[magicId].ToString(CultureInfo.InvariantCulture));
            _grid.Rows[rowIndex].Height = 24;
        }
    }

    private void CommitAndClose()
    {
        if (_grid.IsCurrentCellInEditMode) _grid.EndEdit();
        for (int magicId = FirstSkillId; magicId <= LastSkillId; magicId++)
        {
            var row = _grid.Rows[magicId];
            int attack = ParseDelphiIntegerOrZero(row.Cells[1].Value?.ToString());
            int defense = ParseDelphiIntegerOrZero(row.Cells[2].Value?.ToString());
            // Delphi project has range/overflow checks disabled (-$R-, -$Q-).
            // Assigning an Integer to Byte therefore retains the low 8 bits.
            _context.AttackPercent[magicId] = unchecked((byte)attack);
            _context.DefensePercent[magicId] = unchecked((byte)defense);
        }
        DialogResult = DialogResult.OK;
        Close();
    }

    /// <summary>StrToIntDef(Trim(text), 0), including Delphi's hexadecimal prefixes.</summary>
    public static int ParseDelphiIntegerOrZero(string? text)
    {
        string value = TrimDelphi(text ?? string.Empty);
        if (int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int parsed))
            return parsed;

        bool negative = value.StartsWith("-", StringComparison.Ordinal);
        string unsigned = value.Length > 0 && value[0] is '+' or '-' ? value[1..] : value;
        string? digits = unsigned.StartsWith('$') ? unsigned[1..] :
            unsigned.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? unsigned[2..] :
            unsigned.StartsWith('x') || unsigned.StartsWith('X') ? unsigned[1..] : null;
        if (digits is null ||
            !uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint bits))
            return 0;

        int signedBits = unchecked((int)bits);
        return negative ? unchecked(-signedBits) : signedBits;
    }

    // Delphi SysUtils.Trim removes ASCII control characters and spaces (U+0000 through
    // U+0020). String.Trim also removes Unicode whitespace such as NBSP, changing input
    // that the source StrToIntDef would reject.
    private static string TrimDelphi(string value)
    {
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= ' ') start++;
        while (end > start && value[end - 1] <= ' ') end--;
        return value[start..end];
    }
}

/// <summary>Equivalent of ShowFrmGroupItemSkillPower using the active WinForms owner.</summary>
public static class GroupItemSkillPowerConfig
{
    public static bool Show(GroupItemSkillPowerContext context, IWin32Window? owner = null)
    {
        using var form = new GroupItemSkillPowerConfigForm(context);
        return form.ShowDialog(owner) == DialogResult.OK;
    }
}
