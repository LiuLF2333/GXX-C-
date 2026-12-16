using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>
/// Runtime boundary for the game globals used by the original Delphi form.
/// The host application supplies its existing combat-power config, variable manager,
/// and player list here; this keeps the port independent of VCL and pointer-based trees.
/// </summary>
public interface ICombatPowerSettingsBackend
{
    int GetDefaultValue(int jobIndex, CombatPowerAttrib attribute);
    void SaveDefaultValues(IReadOnlyList<CombatPowerDefaultSetting> settings);
    IReadOnlyList<CombatPowerVariable> LoadVariables();
    void SaveVariables(IReadOnlyList<CombatPowerVariable> variables);
    bool OpenCombatPowerCalc { get; }
    bool OpenCombatPowerVarCalc { get; }
    void WriteOpenCombatPowerCalc(bool value);
    void WriteOpenCombatPowerVarCalc(bool value);
    void RecalculateAllHumanCombatPower(int lockTag);
}

public enum CombatPowerAttrib
{
    MaxHP, MaxMP, AC1, AC2, MAC1, MAC2, DC1, DC2, MC1, MC2, SC1, SC2,
    AntiMagic, AntiPoison, PoisonRecover, HPRecover, MPRecover, HitSpeed, SpellSpeed,
    HitPoint, SpeedPoint, LuckOrUnLuck, ParalysisRate, MDParalysisRate, FrozenRate,
    CobwebWindingRate, Revival, MagicShield, BlastHit, DamageAdd, DamageDec,
    SpellDamageDec, CloseDefense, DamageRebound, AddMonDropRate, MaxHPAdd, MaxMPAdd,
    AngryValueTimAdd, GroupDamageAdd, AddHuamDropRate, AddUndropRate, UnParalysis,
    UnMagicShield, UnRevival, UnPosion, UnTamming, UnFireCross, UnFrozen,
    UnCobwebWinding, FatalBlowRate, FatalBlowPower, FatalBlowDefense, UnBlastHit
}

public sealed record CombatPowerDefaultSetting(CombatPowerAttrib Attribute, int Warrior, int Wizard, int Taoist);
public sealed record CombatPowerVariable(string VarName, int Value0, int Value1, int Value2, string Desc);

/// <summary>
/// C# migration of Delphi's TFrmCombatPowerSetting. Its VCL TVirtualStringTree controls
/// are represented by editable WinForms grids, while validation, copy, search, and save
/// behavior follow the original handlers.
/// </summary>
public sealed class FrmCombatPowerSetting : Form
{
    private const int RecalcLockTag = 2911;
    private static readonly string[] AttributeNames =
    {
        "MaxHP", "MaxMP", "防御下限", "防御上限", "魔防下限", "魔防上限", "攻击下限", "攻击上限",
        "魔法下限", "魔法上限", "道术下限", "道术上限", "魔法躲避", "毒物躲避", "中毒恢复", "体力恢复",
        "魔法恢复", "攻击速度", "魔法速度", "精确度", "敏捷度", "幸运 / 诅咒", "麻痹机率", "魔道麻痹机率",
        "冰冻机率", "蛛网机率", "复活", "护身", "暴击几率", "攻击伤害", "伤害吸收", "魔法防御",
        "忽视防御", "伤害反弹", "怪物暴率", "体力增加", "魔力增加", "怒气恢复", "合击伤害", "人物爆率",
        "防爆出率", "防止麻痹", "防止护身", "防止复活", "防止全毒", "防止诱惑", "防止火墙", "防止冰冻",
        "防止蛛网", "致命一击几率", "致命一击伤害", "致命一击防御", "暴击抗性"
    };

    private readonly ICombatPowerSettingsBackend _backend;
    private readonly List<CombatPowerDefaultSetting> _defaults = new();
    private readonly BindingList<CombatPowerVariable> _variables = new();
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly DataGridView _defaultGrid = CreateGrid();
    private readonly DataGridView _variableGrid = CreateGrid();
    private readonly CheckBox _calcEnabled = new() { Text = "计算常规属性", AutoSize = true };
    private readonly CheckBox _varCalcEnabled = new() { Text = "计算变量", AutoSize = true };
    private readonly TextBox _search = new() { Width = 150 };
    private readonly Button _save = new() { Text = "确定", AutoSize = true, Enabled = false };
    private readonly Button _add = new() { Text = "添加变量", AutoSize = true };
    private readonly Button _delete = new() { Text = "删除变量", AutoSize = true };
    private readonly Button _recalc = new() { Text = "重新计算人物战斗力", AutoSize = true };
    private readonly ContextMenuStrip _copyMenu = new();
    private bool _defaultsChanged;
    private bool _variablesChanged;
    private int _copySourceColumn = -1;

    public FrmCombatPowerSetting(ICombatPowerSettingsBackend backend)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        Text = "战斗力计算设置";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ClientSize = new Size(650, 570);
        BuildUi();
        LoadSettings();
    }

    public static DialogResult ShowFrmCombatPowerSetting(IWin32Window? owner, ICombatPowerSettingsBackend backend)
    {
        using var form = new FrmCombatPowerSetting(backend);
        return form.ShowDialog(owner);
    }

    private static DataGridView CreateGrid() => new()
    {
        Dock = DockStyle.Fill,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = true,
        EditMode = DataGridViewEditMode.EditOnEnter
    };

    private void BuildUi()
    {
        var pageDefaults = new TabPage("常规属性") { Padding = new Padding(5) };
        var pageVariables = new TabPage("自定义变量") { Padding = new Padding(5) };
        _tabs.TabPages.Add(pageDefaults);
        _tabs.TabPages.Add(pageVariables);
        Controls.Add(_tabs);

        ConfigureDefaultGrid();
        pageDefaults.Controls.Add(_defaultGrid);
        var defaultBottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 42,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(4)
        };
        defaultBottom.Controls.Add(_calcEnabled);
        defaultBottom.Controls.Add(_recalc);
        pageDefaults.Controls.Add(defaultBottom);

        ConfigureVariableGrid();
        pageVariables.Controls.Add(_variableGrid);
        var variableTop = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 34,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(2)
        };
        variableTop.Controls.Add(_varCalcEnabled);
        variableTop.Controls.Add(new Label { Text = "搜索变量：", AutoSize = true, Padding = new Padding(8, 5, 0, 0) });
        variableTop.Controls.Add(_search);
        pageVariables.Controls.Add(variableTop);
        var variableBottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 34,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(2)
        };
        variableBottom.Controls.Add(_add);
        variableBottom.Controls.Add(_delete);
        variableBottom.Controls.Add(new Label
        {
            Text = "Ctrl+Insert 添加，Ctrl+Delete 删除；支持 D、M、N、U、J、N$ 变量。",
            AutoSize = true,
            ForeColor = Color.Blue,
            Padding = new Padding(8, 6, 0, 0)
        });
        pageVariables.Controls.Add(variableBottom);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 42,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(5)
        };
        footer.Controls.Add(_save);
        Controls.Add(footer);

        _save.Click += (_, _) => SaveSettings();
        _calcEnabled.Click += (_, _) => _backend.WriteOpenCombatPowerCalc(_calcEnabled.Checked);
        _varCalcEnabled.Click += (_, _) => _backend.WriteOpenCombatPowerVarCalc(_varCalcEnabled.Checked);
        _recalc.Click += (_, _) => _backend.RecalculateAllHumanCombatPower(RecalcLockTag);
        _add.Click += (_, _) => AddVariable();
        _delete.Click += (_, _) => DeleteSelectedVariables();
        _search.TextChanged += (_, _) => FilterVariables();
        _defaultGrid.CellEndEdit += (_, e) => UpdateDefaultCell(e.RowIndex, e.ColumnIndex);
        _variableGrid.CellEndEdit += (_, e) => UpdateVariableCell(e.RowIndex, e.ColumnIndex);
        _defaultGrid.CellMouseDown += GridCellMouseDown;
        _variableGrid.CellMouseDown += GridCellMouseDown;
        _copyMenu.Items.Add("复制到另一个职业的空值", null, (_, _) => CopyMissing(false));
        _copyMenu.Items.Add("复制到最后一个职业的空值", null, (_, _) => CopyMissing(true));
        _defaultGrid.CellToolTipTextNeeded += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.RowIndex < _defaults.Count &&
                _defaults[e.RowIndex].Attribute is CombatPowerAttrib.MaxHP or CombatPowerAttrib.MaxMP)
                e.ToolTipText = "1000点MaxHP/MaxMP增加多少点战斗力";
        };
        KeyPreview = true;
        _variableGrid.KeyUp += VariableGridKeyUp;
    }

    private void ConfigureDefaultGrid()
    {
        _defaultGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "1点或1%的属性值", ReadOnly = true });
        _defaultGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "战士战斗力+" });
        _defaultGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "法师战斗力+" });
        _defaultGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "道士战斗力+" });
        _defaultGrid.Columns[0].FillWeight = 180;
        for (var column = 1; column <= 3; column++)
            _defaultGrid.Columns[column].HeaderCell.ContextMenuStrip = _copyMenu;
        _defaultGrid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(251, 251, 251);
    }

    private void ConfigureVariableGrid()
    {
        _variableGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "序号", ReadOnly = true });
        _variableGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "变量名" });
        _variableGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "战士战斗力+" });
        _variableGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "法师战斗力+" });
        _variableGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "道士战斗力+" });
        _variableGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "说明" });
        _variableGrid.Columns[0].FillWeight = 45;
        _variableGrid.Columns[1].FillWeight = 90;
        _variableGrid.Columns[5].FillWeight = 140;
        for (var column = 2; column <= 4; column++)
            _variableGrid.Columns[column].HeaderCell.ContextMenuStrip = _copyMenu;
        _variableGrid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(251, 251, 251);
    }

    private void LoadSettings()
    {
        foreach (CombatPowerAttrib attribute in Enum.GetValues(typeof(CombatPowerAttrib)))
        {
            _defaults.Add(new CombatPowerDefaultSetting(attribute,
                _backend.GetDefaultValue(0, attribute),
                _backend.GetDefaultValue(1, attribute),
                _backend.GetDefaultValue(2, attribute)));
        }
        for (var i = 0; i < _defaults.Count; i++)
        {
            var item = _defaults[i];
            _defaultGrid.Rows.Add(AttributeNames[(int)item.Attribute], FormatValue(item.Attribute, item.Warrior),
                FormatValue(item.Attribute, item.Wizard), FormatValue(item.Attribute, item.Taoist));
        }
        foreach (var variable in _backend.LoadVariables()) _variables.Add(variable with { });
        RefreshVariableGrid();
        _calcEnabled.Checked = _backend.OpenCombatPowerCalc;
        _varCalcEnabled.Checked = _backend.OpenCombatPowerVarCalc;
        _tabs.SelectedIndex = 0;
        _save.Enabled = false;
    }

    private static string FormatValue(CombatPowerAttrib attribute, int value) =>
        attribute is CombatPowerAttrib.MaxHP or CombatPowerAttrib.MaxMP ? $"{value}‰" : value.ToString();

    private void UpdateDefaultCell(int row, int column)
    {
        if (row < 0 || row >= _defaults.Count || column < 1 || column > 3) return;
        if (!int.TryParse(Convert.ToString(_defaultGrid.Rows[row].Cells[column].Value)?.TrimEnd('‰'), out var value)) return;
        var current = _defaults[row];
        _defaults[row] = column switch
        {
            1 => current with { Warrior = value },
            2 => current with { Wizard = value },
            _ => current with { Taoist = value }
        };
        MarkChanged(true);
    }

    private void UpdateVariableCell(int row, int column)
    {
        if (row < 0 || row >= _variables.Count || column < 1 || column > 5) return;
        var current = _variables[row];
        var text = Convert.ToString(_variableGrid.Rows[row].Cells[column].Value) ?? string.Empty;
        _variables[row] = column switch
        {
            1 => current with { VarName = text },
            2 => current with { Value0 = ParseInt(text, current.Value0) },
            3 => current with { Value1 = ParseInt(text, current.Value1) },
            4 => current with { Value2 = ParseInt(text, current.Value2) },
            _ => current with { Desc = text }
        };
        MarkChanged(false);
    }

    private static int ParseInt(string text, int fallback) => int.TryParse(text, out var value) ? value : fallback;

    private void RefreshVariableGrid()
    {
        _variableGrid.Rows.Clear();
        for (var i = 0; i < _variables.Count; i++)
        {
            var item = _variables[i];
            _variableGrid.Rows.Add(i, item.VarName, item.Value0, item.Value1, item.Value2, item.Desc);
        }
        FilterVariables();
    }

    private void FilterVariables()
    {
        var search = _search.Text.Trim();
        foreach (DataGridViewRow row in _variableGrid.Rows)
        {
            var name = Convert.ToString(row.Cells[1].Value) ?? string.Empty;
            row.Visible = search.Length == 0 || name.Contains(search, StringComparison.OrdinalIgnoreCase);
        }
    }

    private void MarkChanged(bool defaults)
    {
        if (defaults) _defaultsChanged = true;
        else _variablesChanged = true;
        _save.Enabled = true;
    }

    private void AddVariable()
    {
        using var dialog = new AddCombatPowerVariableForm();
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (!dialog.Batch)
        {
            var existing = Enumerable.Range(0, _variables.Count)
                .FirstOrDefault(i => string.Equals(_variables[i].VarName, dialog.VariableName, StringComparison.OrdinalIgnoreCase), -1);
            if (existing < 0) _variables.Add(new CombatPowerVariable(dialog.VariableName, 0, 0, 0, string.Empty));
            else _variableGrid.Rows[existing].Selected = true;
        }
        else
        {
            for (var i = dialog.StartIndex; i < dialog.StartIndex + dialog.Count; i++)
            {
                var name = dialog.VariableName + i;
                if (!_variables.Any(v => string.Equals(v.VarName, name, StringComparison.OrdinalIgnoreCase)))
                    _variables.Add(new CombatPowerVariable(name, 0, 0, 0, string.Empty));
            }
        }
        RefreshVariableGrid();
        MarkChanged(false);
    }

    private void DeleteSelectedVariables()
    {
        var selected = _variableGrid.SelectedRows.Cast<DataGridViewRow>()
            .Where(r => r.Index >= 0 && r.Index < _variables.Count).Select(r => r.Index).Distinct().OrderByDescending(i => i);
        foreach (var index in selected) _variables.RemoveAt(index);
        RefreshVariableGrid();
        MarkChanged(false);
    }

    private void VariableGridKeyUp(object? sender, KeyEventArgs e)
    {
        if (!e.Control) return;
        if (e.KeyCode == Keys.Insert)
        {
            _variables.Add(new CombatPowerVariable(string.Empty, 0, 0, 0, string.Empty));
            RefreshVariableGrid();
            MarkChanged(false);
        }
        else if (e.KeyCode == Keys.Delete) DeleteSelectedVariables();
    }

    private void GridCellMouseDown(object? sender, DataGridViewCellMouseEventArgs e)
    {
        // Delphi assigns pmCopy to each VST header, not to the tree's data cells.
        if (e.Button != MouseButtons.Right || e.RowIndex != -1) return;
        _copySourceColumn = e.ColumnIndex;
        var isDefaults = ReferenceEquals(sender, _defaultGrid);
        var valid = isDefaults ? e.ColumnIndex is >= 1 and <= 3 : e.ColumnIndex is >= 2 and <= 4;
        _copyMenu.Items[0].Visible = valid;
        _copyMenu.Items[1].Visible = valid;
        if (valid)
        {
            var source = isDefaults ? e.ColumnIndex - 1 : e.ColumnIndex - 2;
            var jobs = new[] { "战士", "法师", "道士" };
            var firstTarget = source == 0 ? 1 : 0;
            var secondTarget = source == 2 ? 1 : 2;
            if (source == 1) secondTarget = 2;
            _copyMenu.Items[0].Text = $"从{jobs[source]}复制到{jobs[firstTarget]}为0的值";
            _copyMenu.Items[1].Text = $"从{jobs[source]}复制到{jobs[secondTarget]}为0的值";
        }
    }

    private void CopyMissing(bool secondTarget)
    {
        var isDefaults = _tabs.SelectedIndex == 0;
        var src = isDefaults ? _copySourceColumn - 1 : _copySourceColumn - 2;
        if (src is < 0 or > 2) return;
        int dst;
        if (!secondTarget) dst = src == 0 ? 1 : 0;
        else dst = src == 2 ? 1 : 2;
        if (dst == src) return;
        var changed = false;
        if (isDefaults)
        {
            for (var i = 0; i < _defaults.Count; i++)
            {
                var item = _defaults[i];
                var values = new[] { item.Warrior, item.Wizard, item.Taoist };
                if (values[src] == 0 || values[dst] != 0) continue;
                values[dst] = values[src];
                _defaults[i] = item with { Warrior = values[0], Wizard = values[1], Taoist = values[2] };
                _defaultGrid.Rows[i].Cells[dst + 1].Value = FormatValue(item.Attribute, values[dst]);
                changed = true;
            }
        }
        else
        {
            for (var i = 0; i < _variables.Count; i++)
            {
                var item = _variables[i];
                var values = new[] { item.Value0, item.Value1, item.Value2 };
                if (values[src] == 0 || values[dst] != 0) continue;
                values[dst] = values[src];
                _variables[i] = item with { Value0 = values[0], Value1 = values[1], Value2 = values[2] };
                _variableGrid.Rows[i].Cells[dst + 2].Value = values[dst];
                changed = true;
            }
        }
        if (changed) MarkChanged(isDefaults);
    }

    private void SaveSettings()
    {
        _defaultGrid.EndEdit();
        _variableGrid.EndEdit();
        if (_defaultsChanged) _backend.SaveDefaultValues(_defaults.ToArray());
        for (var i = 0; i < _variables.Count; i++)
        {
            var item = _variables[i];
            var name = item.VarName.Trim();
            string? error = name.Length == 0 ? "变量名不能为空" :
                !CheckCombatPowerVarSupport(name) ? "不支持的变量名" :
                item.Value0 == 0 && item.Value1 == 0 && item.Value2 == 0 ? "战斗力+不能全为0" : null;
            if (error is null) continue;
            MessageBox.Show(this, error, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _variableGrid.Rows[i].Selected = true;
            _variableGrid.FirstDisplayedScrollingRowIndex = i;
            return;
        }
        if (_variablesChanged)
            _backend.SaveVariables(_variables.Select(v => v with { VarName = v.VarName.Trim() }).ToArray());
        _save.Enabled = false;
        _defaultsChanged = false;
        _variablesChanged = false;
    }

    public static bool CheckCombatPowerVarSupport(string varName)
    {
        if (string.IsNullOrEmpty(varName)) return false;
        var upper = varName.ToUpperInvariant();
        return upper[0] is 'D' or 'M' or 'N' or 'U' or 'J' ||
               (upper.Length > 2 && upper.StartsWith("N$", StringComparison.Ordinal));
    }

    private sealed class AddCombatPowerVariableForm : Form
    {
        private readonly ComboBox _name = new() { Left = 104, Top = 16, Width = 145, DropDownStyle = ComboBoxStyle.DropDown };
        private readonly NumericUpDown _start = new() { Left = 104, Top = 48, Width = 145, Minimum = 0, Maximum = 100000 };
        private readonly NumericUpDown _count = new() { Left = 104, Top = 80, Width = 145, Minimum = 1, Maximum = 600, Value = 1 };
        private readonly CheckBox _batch = new() { Left = 264, Top = 20, Text = "批量添加", AutoSize = true, Checked = true };
        private readonly Button _ok = new() { Left = 264, Top = 118, Text = "确定", DialogResult = DialogResult.None, AutoSize = true };

        public string VariableName => _name.Text.Trim();
        public bool Batch => _batch.Checked;
        public int StartIndex => (int)_start.Value;
        public int Count => (int)_count.Value;

        public AddCombatPowerVariableForm()
        {
            Text = "添加变量";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ClientSize = new Size(350, 155);
            Controls.AddRange(new Control[]
            {
                new Label { Left = 18, Top = 20, AutoSize = true, Text = "变量名：" }, _name,
                new Label { Left = 18, Top = 52, AutoSize = true, Text = "下标开始：" }, _start,
                new Label { Left = 18, Top = 84, AutoSize = true, Text = "变量数量：" }, _count,
                _batch, _ok
            });
            _name.Items.AddRange(new object[] { "D", "M", "N", "U", "J", "N$" });
            _batch.CheckedChanged += (_, _) => { _start.Enabled = _batch.Checked; _count.Enabled = _batch.Checked; };
            _ok.Click += (_, _) =>
            {
                if (VariableName.Length == 0)
                {
                    MessageBox.Show(this, "变量名不能为空", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    _name.Focus();
                }
                else if (!CheckCombatPowerVarSupport(VariableName))
                {
                    MessageBox.Show(this, "不支持的变量", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    _name.Focus();
                }
                else DialogResult = DialogResult.OK;
            };
            AcceptButton = _ok;
            CancelButton = new Button { DialogResult = DialogResult.Cancel };
        }
    }
}
