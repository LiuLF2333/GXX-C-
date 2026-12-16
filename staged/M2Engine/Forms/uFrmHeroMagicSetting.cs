using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>One magic visible in the legacy hero-skill database.</summary>
public sealed record HeroMagicCatalogEntry(
    int MagicId,
    string Name,
    bool IsCustomMagic,
    bool IsHeroMagic,
    bool IsWarriorMagic);

/// <summary>
/// Host-owned services from UserEngine and uFrmHeroMagicCondition. The catalog must use the
/// same MagicID and Hero/Warrior classification rules as the Delphi database.
/// </summary>
public interface IHeroMagicSettingHost
{
    CustomHeroMagicManager MagicManager { get; }
    IReadOnlyList<HeroMagicCatalogEntry> GetMagicCatalog();
    bool ShowConditionEditor(UCustomHeroMagicUseCondition conditionCopy);
}

/// <summary>
/// WinForms port of uFrmHeroMagicSetting. The VCL VirtualTrees are represented by three
/// equivalent editable grids; each row retains the manager-owned magic object by reference.
/// </summary>
public sealed class uFrmHeroMagicSetting : Form
{
    private const int WarriorTab = 0;
    private const int WizardTab = 1;
    private const int TaoistTab = 2;

    private readonly IHeroMagicSettingHost _host;
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly DataGridView[] _grids = new DataGridView[3];
    private readonly Button _saveButton = new() { Text = "保存", Width = 81, Height = 27, Enabled = false };
    private readonly Label _help = new()
    {
        AutoSize = false,
        ForeColor = Color.Red,
        TextAlign = ContentAlignment.MiddleLeft,
        Text = "Ctrl+Insert:添加自定义技能；Ctrl+Delete:删除自定义技能；自定义技能分“战士技能”和“非战士技能”，详情参照自定义技能页面\r\n英雄自定义技能，需要在数据库中复制一条MagicID与人物自定义技能的MagicID相同且Descr='英雄'的记录"
    };
    private bool _loading;

    public uFrmHeroMagicSetting(IHeroMagicSettingHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "英雄技能设置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Tahoma", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
        ClientSize = new Size(912, 620);
        MinimizeBox = false;
        MaximizeBox = false;
        BuildLayout();
        LoadRows();
        _saveButton.Enabled = false;
    }

    /// <summary>Delphi ShowFrmHeroMagicSetting wrapper; close-box cancellation returns false.</summary>
    public static bool Show(IWin32Window? owner, IHeroMagicSettingHost host)
    {
        using var form = new uFrmHeroMagicSetting(host);
        return form.ShowDialog(owner) == DialogResult.OK;
    }

    /// <summary>Returns the three grids in Warrior, Wizard, Taoist order for host integration.</summary>
    public IReadOnlyList<DataGridView> MagicGrids => _grids;

    private void BuildLayout()
    {
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 36 };
        bottom.BackColor = SystemColors.Control;
        _help.Font = new Font("宋体", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
        _help.Location = new Point(4, 7);
        _help.Size = new Size(792, 26);
        bottom.Controls.Add(_help);
        _saveButton.Anchor = AnchorStyles.Left | AnchorStyles.Top;
        _saveButton.Location = new Point(ClientSize.Width - _saveButton.Width - 1, 5);
        bottom.Controls.Add(_saveButton);
        _saveButton.Click += SaveClicked;

        AddTab("战士技能", WarriorTab);
        AddTab("法师技能", WizardTab);
        AddTab("道士技能", TaoistTab);

        Controls.Add(_tabs);
        Controls.Add(bottom);
    }

    private void AddTab(string caption, int index)
    {
        var page = new TabPage(caption) { Padding = new Padding(4) };
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AutoGenerateColumns = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            EditMode = DataGridViewEditMode.EditOnEnter,
            ShowCellToolTips = true,
            BackgroundColor = SystemColors.Window,
            BorderStyle = BorderStyle.None,
            ColumnHeadersHeight = 26,
            ColumnHeadersDefaultCellStyle = { Font = new Font("Tahoma", 9f, FontStyle.Regular, GraphicsUnit.Point) },
            RowTemplate = { Height = 22 }
        };

        grid.Columns.Add(new DataGridViewCheckBoxColumn { Width = 30, HeaderText = "", SortMode = DataGridViewColumnSortMode.NotSortable });
        var magicColumn = new DataGridViewComboBoxColumn
        {
            Width = 100,
            HeaderText = "技能名称",
            DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
            FlatStyle = FlatStyle.Flat,
            SortMode = DataGridViewColumnSortMode.NotSortable
        };
        grid.Columns.Add(magicColumn);
        grid.Columns.Add(new DataGridViewTextBoxColumn { Width = 80, HeaderText = "技能类型", ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Width = 60,
            HeaderText = "使用几率",
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter },
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Width = 60, HeaderText = "攻击范围", SortMode = DataGridViewColumnSortMode.NotSortable });

        var targetColumn = new DataGridViewComboBoxColumn
        {
            Width = index == TaoistTab ? 70 : 60,
            HeaderText = "使用目标",
            DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
            FlatStyle = FlatStyle.Flat,
            DataSource = Enum.GetValues<HeroMagicAttackTarget>()
                .Select(v => new TargetOption((int)v, TargetName(v))).ToList(),
            DisplayMember = nameof(TargetOption.Name),
            ValueMember = nameof(TargetOption.Value),
            SortMode = DataGridViewColumnSortMode.NotSortable
        };
        grid.Columns.Add(targetColumn);
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "使用条件", ReadOnly = true, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 120, SortMode = DataGridViewColumnSortMode.NotSortable });
        grid.Columns.Add(new DataGridViewButtonColumn { Width = 60, HeaderText = "设置条件", Text = "设置...", UseColumnTextForButtonValue = true, SortMode = DataGridViewColumnSortMode.NotSortable });

        grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        grid.CellValueChanged += (_, e) =>
        {
            if (_loading || e.RowIndex < 0 || e.ColumnIndex != 0) return;
            if (grid.Rows[e.RowIndex].Tag is HeroMagicDefinition magic && grid.Rows[e.RowIndex].Cells[0].Value is bool value)
            {
                magic.Checked = value;
                magic.IsChanged = true;
                SetCanSave();
                grid.InvalidateRow(e.RowIndex);
            }
        };
        grid.CellBeginEdit += (_, e) =>
        {
            if (e.RowIndex < 0 || grid.Rows[e.RowIndex].Tag is not HeroMagicDefinition magic) return;
            // Preserve the source's column rules: normal skills only edit rate; custom warrior
            // skills edit name/rate/range; custom non-warrior skills additionally edit target.
            bool allowed = e.ColumnIndex == 0 || (e.ColumnIndex == 3) ||
                           (magic.IsCustomMagic && (e.ColumnIndex == 1 || e.ColumnIndex == 4 ||
                               (index != WarriorTab && e.ColumnIndex == 5)));
            if (!allowed) e.Cancel = true;
            else if (index == WizardTab && e.ColumnIndex == 5)
                SetWizardTargetEditChoices(grid, e.RowIndex);
        };
        grid.CellEndEdit += (_, e) =>
        {
            if (index == WizardTab && e.RowIndex >= 0 && e.ColumnIndex == 5)
                RestoreTargetChoices(grid, e.RowIndex);
        };
        grid.CellParsing += (_, e) =>
        {
            if (e.RowIndex < 0 || _loading || grid.Rows[e.RowIndex].Tag is not HeroMagicDefinition magic) return;
            if (e.ColumnIndex == 1 && e.Value is not null && int.TryParse(Convert.ToString(e.Value), out int magicId))
            {
                e.Value = magicId;
                if (magic.MagicId != magicId)
                {
                    magic.MagicId = magicId;
                    magic.IsChanged = true;
                    SetCanSave();
                }
                return;
            }
            if (e.ColumnIndex == 3 || e.ColumnIndex == 4)
            {
                int spinValue = ParseSpinValue(e.Value);
                if (e.ColumnIndex == 4)
                    spinValue = Math.Clamp(spinValue, 0, 20);
                e.Value = spinValue;
                e.ParsingApplied = true;
                if (e.ColumnIndex == 3 && magic.UseRate != spinValue)
                {
                    magic.UseRate = spinValue;
                    magic.IsChanged = true;
                    SetCanSave();
                }
                else if (e.ColumnIndex == 4 && magic.AttackRange != spinValue)
                {
                    magic.AttackRange = spinValue;
                    magic.IsChanged = true;
                    SetCanSave();
                }
                return;
            }
            if (e.ColumnIndex == 5 && int.TryParse(Convert.ToString(e.Value), out int target))
            {
                e.Value = target;
                if ((int)magic.AttackTarget != target)
                {
                    magic.AttackTarget = (HeroMagicAttackTarget)target;
                    magic.IsChanged = true;
                    SetCanSave();
                }
                return;
            }
        };
        grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].Tag is HeroMagicDefinition magic && magic.IsChanged)
                e.CellStyle.ForeColor = Color.Red;
        };
        grid.CellContentClick += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 7 || grid.Rows[e.RowIndex].Tag is not HeroMagicDefinition magic || !magic.IsCustomMagic) return;
            EditCondition(grid, e.RowIndex, magic);
        };
        grid.KeyUp += (_, e) => HandleGridKeyUp(grid, index, e);
        grid.DataError += (_, e) => { e.ThrowException = false; };

        _grids[index] = grid;
        page.Controls.Add(grid);
        _tabs.TabPages.Add(page);
    }

    private void LoadRows()
    {
        _loading = true;
        try
        {
            for (int i = 0; i < _host.MagicManager.Count; i++)
            {
                HeroMagicDefinition? magic = _host.MagicManager[i];
                if (magic is null) continue;
                int tab = (int)magic.MagicType;
                if ((uint)tab >= _grids.Length) tab = TaoistTab;
                AddRow(_grids[tab], magic);
            }
            _tabs.SelectedIndex = WarriorTab;
        }
        finally { _loading = false; }
    }

    private void AddRow(DataGridView grid, HeroMagicDefinition magic)
    {
        var row = new DataGridViewRow();
        row.CreateCells(grid);
        row.Tag = magic;
        row.Cells[0].Value = magic.Checked;
        row.Cells[1] = CreateMagicCell(magic, grid == _grids[WarriorTab]);
        row.Cells[2].Value = magic.IsCustomMagic ? "自定义技能" : "普通技能";
        row.Cells[3].Value = magic.UseRate;
        row.Cells[4].Value = magic.AttackRange;
        row.Cells[5].Value = (int)magic.AttackTarget;
        row.Cells[6].Value = DescribeCondition(magic.Condition);
        row.Cells[7].Value = magic.IsCustomMagic ? "设置..." : string.Empty;
        row.Cells[7].ToolTipText = magic.IsCustomMagic ? "编辑技能使用条件" : string.Empty;
        grid.Rows.Add(row);
    }

    private DataGridViewComboBoxCell CreateMagicCell(HeroMagicDefinition magic, bool warriorTab)
    {
        List<HeroMagicCatalogEntry> choices = _host.GetMagicCatalog()
            .Where(m => m.IsCustomMagic && m.IsHeroMagic && (warriorTab ? m.IsWarriorMagic : !m.IsWarriorMagic))
            .ToList();
        string currentName = _host.GetMagicCatalog().FirstOrDefault(m => m.MagicId == magic.MagicId)?.Name ?? "-";
        if (!choices.Any(m => m.MagicId == magic.MagicId))
            choices.Insert(0, new HeroMagicCatalogEntry(magic.MagicId, currentName, magic.IsCustomMagic, true, warriorTab));
        return new DataGridViewComboBoxCell
        {
            DataSource = choices,
            DisplayMember = nameof(HeroMagicCatalogEntry.Name),
            ValueMember = nameof(HeroMagicCatalogEntry.MagicId),
            DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
            FlatStyle = FlatStyle.Flat,
            Value = magic.MagicId
        };
    }

    private void EditCondition(DataGridView grid, int rowIndex, HeroMagicDefinition magic)
    {
        UCustomHeroMagicUseCondition copy = CopyCondition(magic.Condition);
        ConditionSnapshot before = ConditionSnapshot.From(magic.Condition);
        if (!_host.ShowConditionEditor(copy)) return;
        if (before == ConditionSnapshot.From(copy)) return;
        CopyConditionInto(copy, magic.Condition);
        magic.IsChanged = true;
        grid.Rows[rowIndex].Cells[6].Value = DescribeCondition(magic.Condition);
        grid.InvalidateRow(rowIndex);
        SetCanSave();
    }

    private void HandleGridKeyUp(DataGridView grid, int tab, KeyEventArgs e)
    {
        if (!e.Control) return;
        if (e.KeyCode == Keys.Insert)
        {
            HeroMagicDefinition magic = _host.MagicManager.Add();
            magic.Checked = true;
            magic.MagicType = (UCustomHeroMagicType)tab;
            magic.MagicId = 0;
            magic.IsCustomMagic = true;
            magic.UseRate = 0;
            magic.AttackTarget = HeroMagicAttackTarget.Enemy;
            AddRow(grid, magic);
            int rowIndex = grid.Rows.Count - 1;
            grid.ClearSelection();
            grid.Rows[rowIndex].Selected = true;
            grid.CurrentCell = grid.Rows[rowIndex].Cells[1];
            grid.BeginEdit(true);
            SetCanSave();
            e.Handled = true;
            return;
        }
        if (e.KeyCode == Keys.Delete && grid.CurrentRow?.Tag is HeroMagicDefinition selected && selected.IsCustomMagic)
        {
            int rowIndex = grid.CurrentRow.Index;
            int nextIndex = rowIndex + 1 < grid.Rows.Count ? rowIndex + 1 : rowIndex - 1;
            if (!_host.MagicManager.Remove(selected)) return;
            grid.Rows.RemoveAt(rowIndex);
            if (nextIndex >= 0 && nextIndex < grid.Rows.Count)
            {
                grid.Rows[nextIndex].Selected = true;
                grid.CurrentCell = grid.Rows[nextIndex].Cells[1];
            }
            SetCanSave();
            e.Handled = true;
        }
    }

    private void SaveClicked(object? sender, EventArgs e)
    {
        EndAllEdits();
        _host.MagicManager.SaveToFile();
        _saveButton.Enabled = false;
        foreach (DataGridView grid in _grids) grid?.Invalidate();
    }

    private void EndAllEdits()
    {
        foreach (DataGridView grid in _grids)
        {
            if (grid is null) continue;
            grid.EndEdit();
            grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        }
    }

    private void SetCanSave() => _saveButton.Enabled = true;

    private static int ParseSpinValue(object? value) =>
        int.TryParse(Convert.ToString(value), out int parsed) ? parsed : 0;

    private static void SetWizardTargetEditChoices(DataGridView grid, int rowIndex)
    {
        // The Delphi wizard editor offers Enemy, Self, and Master only. Taoist and warrior
        // editors use all four target values. Keep the column's full list for display, then
        // narrow just the active wizard cell while it is being edited.
        if (grid.Columns[5] is not DataGridViewComboBoxColumn column ||
            grid.Rows[rowIndex].Cells[5] is not DataGridViewComboBoxCell cell)
            return;

        cell.DataSource = column.DataSource is IEnumerable<TargetOption> options
            ? options.Where(option => option.Value <= (int)HeroMagicAttackTarget.Master).ToList()
            : null;
    }

    private static void RestoreTargetChoices(DataGridView grid, int rowIndex)
    {
        if (grid.Columns[5] is DataGridViewComboBoxColumn column &&
            grid.Rows[rowIndex].Cells[5] is DataGridViewComboBoxCell cell)
            cell.DataSource = column.DataSource;
    }

    private static string DescribeCondition(UCustomHeroMagicUseCondition c)
    {
        var pieces = new List<string>();
        if (c.HeroLevelCheck.Checked)
        {
            if (c.HeroLevelCheck.CompareType == UCustomHeroLevelCompareType.TargetLevel)
                pieces.Add($"(英雄等级 {CompareName(c.HeroLevelCheck.CompareSymbol)} 目标等级)");
            else if (c.HeroLevelCheck.CompareType == UCustomHeroLevelCompareType.FixedLevel)
                pieces.Add($"(英雄等级 {CompareName(c.HeroLevelCheck.CompareSymbol)} {c.HeroLevelCheck.CompareValue})");
        }
        AddHpCondition(pieces, "英雄HP", c.HeroHpCheck);
        AddHpCondition(pieces, "英雄MP", c.HeroMpCheck);
        AddHpCondition(pieces, "目标HP", c.TargetHpCheck);
        AddHpCondition(pieces, "目标MP", c.TargetMpCheck);

        var s = c.TargetStatusCheck;
        AddFlag(pieces, s.PoisonDamageArmor, "红毒");
        AddFlag(pieces, s.PoisonDecreaseHealth, "绿毒");
        AddFlag(pieces, s.Poisoning, "中毒");
        AddFlag(pieces, s.PoisonStone, "麻痹");
        AddFlag(pieces, s.Frozen, "冰冻");
        AddFlag(pieces, s.ForeverFrozen, "冰封");
        // Delphi source mistakenly checks ForeverFrozen for the cobweb label; retain that UI quirk.
        AddFlag(pieces, s.ForeverFrozen, "蛛网");
        AddFlag(pieces, s.UnPoisonDamageArmor, "无红毒");
        AddFlag(pieces, s.UnPoisonDecreaseHealth, "无绿毒");
        AddFlag(pieces, s.UnPoisoning, "无毒");
        AddFlag(pieces, s.UnPoisonStone, "无麻痹");
        AddFlag(pieces, s.UnFrozen, "无冰冻");
        AddFlag(pieces, s.UnForeverFrozen, "无冰封");
        AddFlag(pieces, s.UnForeverFrozen, "无蛛网");
        if (c.FriendCountCheck.Checked) pieces.Add($"(目标周围{c.FriendCountCheck.CheckRange}格朋友数量 > {c.FriendCountCheck.CheckValue})");
        if (c.EnemyCountCheck.Checked) pieces.Add($"(目标周围{c.EnemyCountCheck.CheckRange}格敌人数量 > {c.EnemyCountCheck.CheckValue})");
        if (c.StraightLineCheck) pieces.Add("[直线]");
        return string.Join(" + ", pieces);
    }

    private static void AddHpCondition(List<string> pieces, string label, UCustomHeroHpCheck check)
    {
        if (!check.Checked) return;
        string value = check.CompareType == UCustomHeroHpCompareType.FixedValue
            ? check.CompareValue.ToString()
            : check.CompareValue + "%";
        pieces.Add($"({label} {CompareName(check.CompareSymbol)} {value})");
    }

    private static void AddFlag(List<string> pieces, bool flag, string text) { if (flag) pieces.Add(text); }
    private static string CompareName(CompareSymbol symbol) => symbol switch
    {
        CompareSymbol.Less => "<", CompareSymbol.LessOrEqual => "<=", CompareSymbol.Equal => "=",
        CompareSymbol.Greater => ">", CompareSymbol.GreaterOrEqual => ">=", _ => "?"
    };

    private static string TargetName(HeroMagicAttackTarget target) => target switch
    {
        HeroMagicAttackTarget.Enemy => "敌人", HeroMagicAttackTarget.Self => "自己",
        HeroMagicAttackTarget.Master => "主人", HeroMagicAttackTarget.Partner => "伙伴", _ => target.ToString()
    };

    private static UCustomHeroMagicUseCondition CopyCondition(UCustomHeroMagicUseCondition source)
    {
        var c = new UCustomHeroMagicUseCondition();
        CopyConditionInto(source, c);
        return c;
    }

    private static void CopyConditionInto(UCustomHeroMagicUseCondition source, UCustomHeroMagicUseCondition target)
    {
        CopyLevel(source.HeroLevelCheck, target.HeroLevelCheck);
        CopyHp(source.HeroHpCheck, target.HeroHpCheck);
        CopyHp(source.HeroMpCheck, target.HeroMpCheck);
        CopyHp(source.TargetHpCheck, target.TargetHpCheck);
        CopyHp(source.TargetMpCheck, target.TargetMpCheck);
        foreach (var property in typeof(TargetStatusCheck).GetProperties())
            property.SetValue(target.TargetStatusCheck, property.GetValue(source.TargetStatusCheck));
        CopyCount(source.FriendCountCheck, target.FriendCountCheck);
        CopyCount(source.EnemyCountCheck, target.EnemyCountCheck);
        target.StraightLineCheck = source.StraightLineCheck;
    }

    private static void CopyLevel(UCustomHeroLevelCheck a, UCustomHeroLevelCheck b)
    { b.Checked = a.Checked; b.CompareSymbol = a.CompareSymbol; b.CompareType = a.CompareType; b.CompareValue = a.CompareValue; }
    private static void CopyHp(UCustomHeroHpCheck a, UCustomHeroHpCheck b)
    { b.Checked = a.Checked; b.CompareSymbol = a.CompareSymbol; b.CompareType = a.CompareType; b.CompareValue = a.CompareValue; }
    private static void CopyCount(ActorCountCheck a, ActorCountCheck b)
    { b.Checked = a.Checked; b.CheckRange = a.CheckRange; b.CheckValue = a.CheckValue; }

    private readonly record struct ConditionSnapshot(
        bool LevelChecked, CompareSymbol LevelSymbol, UCustomHeroLevelCompareType LevelType, uint LevelValue,
        bool HeroHpChecked, CompareSymbol HeroHpSymbol, UCustomHeroHpCompareType HeroHpType, uint HeroHpValue,
        bool HeroMpChecked, CompareSymbol HeroMpSymbol, UCustomHeroHpCompareType HeroMpType, uint HeroMpValue,
        bool TargetHpChecked, CompareSymbol TargetHpSymbol, UCustomHeroHpCompareType TargetHpType, uint TargetHpValue,
        bool TargetMpChecked, CompareSymbol TargetMpSymbol, UCustomHeroHpCompareType TargetMpType, uint TargetMpValue,
        string Status, bool FriendChecked, int FriendRange, int FriendValue,
        bool EnemyChecked, int EnemyRange, int EnemyValue, bool Straight)
    {
        public static ConditionSnapshot From(UCustomHeroMagicUseCondition c)
        {
            var s = c.TargetStatusCheck;
            string status = string.Join("", typeof(TargetStatusCheck).GetProperties().Select(p => (bool)p.GetValue(s)! ? "1" : "0"));
            return new(c.HeroLevelCheck.Checked, c.HeroLevelCheck.CompareSymbol, c.HeroLevelCheck.CompareType, c.HeroLevelCheck.CompareValue,
                c.HeroHpCheck.Checked, c.HeroHpCheck.CompareSymbol, c.HeroHpCheck.CompareType, c.HeroHpCheck.CompareValue,
                c.HeroMpCheck.Checked, c.HeroMpCheck.CompareSymbol, c.HeroMpCheck.CompareType, c.HeroMpCheck.CompareValue,
                c.TargetHpCheck.Checked, c.TargetHpCheck.CompareSymbol, c.TargetHpCheck.CompareType, c.TargetHpCheck.CompareValue,
                c.TargetMpCheck.Checked, c.TargetMpCheck.CompareSymbol, c.TargetMpCheck.CompareType, c.TargetMpCheck.CompareValue,
                status, c.FriendCountCheck.Checked, c.FriendCountCheck.CheckRange, c.FriendCountCheck.CheckValue,
                c.EnemyCountCheck.Checked, c.EnemyCountCheck.CheckRange, c.EnemyCountCheck.CheckValue, c.StraightLineCheck);
        }
    }

    private sealed record TargetOption(int Value, string Name);
}
