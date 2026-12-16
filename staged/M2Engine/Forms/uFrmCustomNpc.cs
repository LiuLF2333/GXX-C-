// C# port of M2Engine/Forms/uFrmCustomNpc.pas.
// The original form depends on VirtualTrees, SpinEditEx, uCustomNpcUtils, M2Share,
// UserEngine and Delphi's global Config object. Those application services are
// injected here so the UI logic can be used without fabricating replacements.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

public enum NpcActionKind { Stand, Action }
public enum NpcDrawMode { Blend = 0, Normal = 1 }
public enum NpcDrawOrder
{
    KeepCharacterEffect = 0, KeepEffectCharacter = 1,
    CharacterKeepEffect = 2, CharacterEffectKeep = 3,
    EffectKeepCharacter = 4, EffectCharacterKeep = 5
}

/// <summary>Editor-side shape of Grobal2.TNpcDirAction; values retain Delphi field meaning.</summary>
public sealed class NpcDirectionAction
{
    public bool Enabled { get; set; } = true;
    public int StandFile { get; set; }
    public int StandIndex { get; set; } = -1;
    public int StandCount { get; set; }
    public int StandTime { get; set; } = 200;
    public int StandEffectFile { get; set; }
    public int StandEffectIndex { get; set; } = -1;
    public int ActionFile { get; set; }
    public int ActionIndex { get; set; } = -1;
    public int ActionCount { get; set; }
    public int ActionTime { get; set; } = 200;
    public int ActionEffectFile { get; set; }
    public int ActionEffectIndex { get; set; } = -1;
}

/// <summary>Editor-side shape of Grobal2.TNpcBaseConfig.</summary>
public sealed class NpcBaseConfig
{
    public int HpBackgroundOffsetX { get; set; }
    public int HpBackgroundOffsetY { get; set; }
    public int HpOffsetX { get; set; }
    public int HpOffsetY { get; set; }
    public int HpFile { get; set; } = -1;
    public int HpStartIndex { get; set; } = -1;
    public int HpTextOffsetX { get; set; }
    public int HpTextOffsetY { get; set; }
    public NpcDrawMode StandDrawMode { get; set; } = NpcDrawMode.Normal;
    public NpcDrawMode StandEffectDrawMode { get; set; } = NpcDrawMode.Blend;
    public NpcDrawMode ActionDrawMode { get; set; } = NpcDrawMode.Normal;
    public NpcDrawMode ActionEffectDrawMode { get; set; } = NpcDrawMode.Blend;
    public int KeepPlayFile { get; set; }
    public int KeepPlayIndex { get; set; } = -1;
    public int KeepPlayCount { get; set; }
    public int KeepPlayTime { get; set; } = 100;
    public bool KeepPlayBlendDraw { get; set; } = true;
    public int KeepPlayOffsetX { get; set; }
    public int KeepPlayOffsetY { get; set; }
    public NpcDrawOrder DrawOrder { get; set; } = NpcDrawOrder.KeepCharacterEffect;
}

/// <summary>Reference model supplied by the port of uCustomNpcUtils.</summary>
public sealed class CustomNpcEditorConfig
{
    public CustomNpcEditorConfig(ushort npcAppearance)
    {
        NpcAppearance = npcAppearance;
        Actions = Enumerable.Range(0, 8).Select(_ => new NpcDirectionAction()).ToArray();
    }

    public ushort NpcAppearance { get; }
    public bool IsChanged { get; private set; }
    public NpcBaseConfig BaseConfig { get; } = new();
    public NpcDirectionAction[] Actions { get; }
    public void SetChanged(bool value = true) => IsChanged = value;
}

/// <summary>One reordered client record; binary layout/CRC belongs to the serializer service.</summary>
public sealed record NpcClientConfig(ushort Appearance, ushort EnabledDirectionCount,
    NpcBaseConfig BaseConfig, IReadOnlyList<NpcDirectionAction> Actions);

/// <summary>
/// Application boundary for globals and Delphi utilities used by the original form.
/// Implementations should use the existing NPC model, INI writer, locking, compression,
/// CRC and launcher-file serializer ports.
/// </summary>
public interface ICustomNpcEditorServices
{
    object NpcListSyncRoot { get; }
    IReadOnlyList<CustomNpcEditorConfig> CustomNpcs { get; }
    IReadOnlyList<string> EffectImageNames { get; }
    bool SendCustomNpcConfig { get; set; }
    int CustomNpcMoveTime { get; set; }
    string CustomNpcClientConfigFileName { get; set; }
    string ApplicationDirectory { get; }
    bool MultiThreadRun { get; }
    void WriteSetupBool(string key, bool value);
    void WriteSetupInteger(string key, int value);
    void WriteSetupString(string key, string value);
    void SaveNpcToIni(CustomNpcEditorConfig config);
    void RebuildCompressedNpcList(IReadOnlyList<NpcClientConfig> enabledDirectionsFirst);
    void SaveClientConfigs(IReadOnlyList<CustomNpcEditorConfig> configs, string fileName);
}

/// <summary>
/// WinForms replacement for the VCL custom-NPC editor. The VirtualStringTree property
/// editor and drawing callbacks are represented by a DataGridView; edit and batch rules
/// mirror the Delphi event handlers.
/// </summary>
public sealed class FrmCustomNpc : Form
{
    private static readonly string[] DirectionNames =
        { "方向1", "方向2", "方向3", "方向4", "方向5", "方向6", "方向7", "方向8" };
    private static readonly string[] DrawOrderNames = { "持久播放", "角色绘制", "特效播放" };
    private readonly ICustomNpcEditorServices _services;
    private readonly List<CustomNpcEditorConfig> _configs = new();
    private readonly ListBox _npcList = new() { Dock = DockStyle.Fill };
    private readonly DataGridView _actionsGrid = new() { Dock = DockStyle.Fill, AutoGenerateColumns = false };
    private readonly Panel _propertiesPanel = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly Button _saveButton = new() { Text = "保存", Enabled = false, AutoSize = true };
    private readonly Button _saveFileButton = new() { Text = "导出客户端配置", AutoSize = true };
    private readonly CheckBox _sendConfig = new() { Text = "发送自定义 NPC 配置", AutoSize = true };
    private readonly NumericUpDown _moveTime = Numeric(-1, int.MaxValue);
    private readonly ComboBox _hpFile = FileCombo();
    private readonly NumericUpDown _hpStart = Numeric(-1, 2_100_000_000);
    private readonly NumericUpDown _hpBgX = Numeric(int.MinValue, int.MaxValue);
    private readonly NumericUpDown _hpBgY = Numeric(int.MinValue, int.MaxValue);
    private readonly NumericUpDown _hpX = Numeric(int.MinValue, int.MaxValue);
    private readonly NumericUpDown _hpY = Numeric(int.MinValue, int.MaxValue);
    private readonly NumericUpDown _hpTextX = Numeric(int.MinValue, int.MaxValue);
    private readonly NumericUpDown _hpTextY = Numeric(int.MinValue, int.MaxValue);
    private readonly ComboBox _standMode = DrawModeCombo();
    private readonly ComboBox _standEffectMode = DrawModeCombo();
    private readonly ComboBox _actionMode = DrawModeCombo();
    private readonly ComboBox _actionEffectMode = DrawModeCombo();
    private readonly ComboBox _keepFile = FileCombo();
    private readonly NumericUpDown _keepIndex = Numeric(-1, int.MaxValue);
    private readonly NumericUpDown _keepCount = Numeric(0, int.MaxValue);
    private readonly NumericUpDown _keepTime = Numeric(0, int.MaxValue);
    private readonly CheckBox _keepBlend = new() { Text = "混合绘制", AutoSize = true };
    private readonly NumericUpDown _keepX = Numeric(int.MinValue, int.MaxValue);
    private readonly NumericUpDown _keepY = Numeric(int.MinValue, int.MaxValue);
    private readonly ComboBox _batchFile = FileCombo();
    private readonly NumericUpDown _batchTime = Numeric(0, 2_100_000_000);
    private readonly NumericUpDown _calcStart = Numeric(-1, 2_100_000_000);
    private readonly NumericUpDown _calcPlayCount = Numeric(0, 2_100_000_000);
    private readonly NumericUpDown _calcEmptyCount = Numeric(0, 2_100_000_000);
    private readonly NumericUpDown _calcDirectionCount = Numeric(1, 8);
    private readonly ListBox _drawOrder = new() { Height = 72, IntegralHeight = true };
    private CustomNpcEditorConfig? _current;
    private bool _isNpcChanged;
    private bool _loadingControls;

    public FrmCustomNpc(ICustomNpcEditorServices services)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        Text = "自定义 NPC";
        Width = 1180;
        Height = 760;
        StartPosition = FormStartPosition.CenterParent;
        BuildControls();
        PopulateChoices();
        WireEvents();
        SetEditorEnabled(false);
    }

    public static DialogResult Show(ICustomNpcEditorServices services, IWin32Window? owner = null)
    {
        using var form = new FrmCustomNpc(services);
        form.Open();
        return form.ShowDialog(owner);
    }

    /// <summary>Loads the live NPC list while honoring the source application's read lock.</summary>
    public void Open()
    {
        _isNpcChanged = false;
        _configs.Clear();
        _npcList.Items.Clear();
        if (_services.MultiThreadRun) MonitorEnter();
        try
        {
            _configs.AddRange(_services.CustomNpcs);
            foreach (var config in _configs)
                _npcList.Items.Add(config.NpcAppearance.ToString());
        }
        finally { if (_services.MultiThreadRun) MonitorExit(); }

        // The Delphi form assigns this state during Open, but the VCL handler is
        // OnClick and therefore does not persist programmatic checkbox changes.
        _loadingControls = true;
        try { _sendConfig.Checked = _services.SendCustomNpcConfig; }
        finally { _loadingControls = false; }
        SetNumeric(_moveTime, _services.CustomNpcMoveTime);
        _saveButton.Enabled = false;
    }

    private void MonitorEnter() => System.Threading.Monitor.Enter(_services.NpcListSyncRoot);
    private void MonitorExit() => System.Threading.Monitor.Exit(_services.NpcListSyncRoot);

    private void BuildControls()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(6) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var left = new GroupBox { Text = "自定义 NPC", Dock = DockStyle.Fill };
        left.Controls.Add(_npcList);
        var right = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 320 };
        var actionGroup = new GroupBox { Text = "方向动作", Dock = DockStyle.Fill };
        ConfigureActionGrid();
        actionGroup.Controls.Add(_actionsGrid);
        var propertiesGroup = new GroupBox { Text = "配置", Dock = DockStyle.Fill };
        BuildProperties();
        propertiesGroup.Controls.Add(_propertiesPanel);
        right.Panel1.Controls.Add(actionGroup);
        right.Panel2.Controls.Add(propertiesGroup);
        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
        footer.Controls.Add(new Label { Text = "NPC 移动间隔", AutoSize = true, Padding = new Padding(0, 8, 0, 0) });
        _moveTime.Width = 100;
        footer.Controls.Add(_moveTime);
        footer.Controls.Add(_sendConfig);
        footer.Controls.Add(_saveButton);
        footer.Controls.Add(_saveFileButton);
        root.Controls.Add(left, 0, 0);
        root.Controls.Add(right, 1, 0);
        root.Controls.Add(footer, 0, 1);
        root.SetColumnSpan(footer, 2);
        Controls.Add(root);
    }

    private void ConfigureActionGrid()
    {
        _actionsGrid.AllowUserToAddRows = false;
        _actionsGrid.AllowUserToDeleteRows = false;
        _actionsGrid.RowHeadersVisible = false;
        _actionsGrid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _actionsGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _actionsGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Enabled", HeaderText = "启用", FillWeight = 45 });
        _actionsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Direction", HeaderText = "方向", ReadOnly = true, FillWeight = 65 });
        _actionsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Kind", HeaderText = "动作", ReadOnly = true, FillWeight = 55 });
        _actionsGrid.Columns.Add(FileColumn("File", "图片文件"));
        _actionsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Index", HeaderText = "起始图片" });
        _actionsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Count", HeaderText = "播放数" });
        _actionsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Time", HeaderText = "间隔" });
        _actionsGrid.Columns.Add(FileColumn("EffectFile", "特效文件"));
        _actionsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "EffectIndex", HeaderText = "特效起始" });
    }

    private DataGridViewComboBoxColumn FileColumn(string name, string header) =>
        new() { Name = name, HeaderText = header, FlatStyle = FlatStyle.Flat, DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton };

    private void BuildProperties()
    {
        var table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 4, Padding = new Padding(6) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        AddPair(table, "血条背景 X", _hpBgX, "血条背景 Y", _hpBgY);
        AddPair(table, "血条偏移 X", _hpX, "血条偏移 Y", _hpY);
        AddPair(table, "血条文字 X", _hpTextX, "血条文字 Y", _hpTextY);
        AddPair(table, "血条文件", _hpFile, "血条起始图片", _hpStart);
        AddPair(table, "站立绘制", _standMode, "站立特效绘制", _standEffectMode);
        AddPair(table, "动作绘制", _actionMode, "动作特效绘制", _actionEffectMode);
        AddPair(table, "持久播放文件", _keepFile, "持久播放起始", _keepIndex);
        AddPair(table, "持久播放数量", _keepCount, "持久播放间隔", _keepTime);
        AddPair(table, "持久偏移 X", _keepX, "持久偏移 Y", _keepY);
        table.Controls.Add(_keepBlend); table.SetColumnSpan(_keepBlend, 4);
        table.Controls.Add(new Label { Text = "绘制顺序", AutoSize = true, Anchor = AnchorStyles.Left });
        table.Controls.Add(_drawOrder); table.SetColumnSpan(_drawOrder, 3);
        var orderButtons = new FlowLayoutPanel { AutoSize = true };
        var up = new Button { Text = "上移", AutoSize = true };
        var down = new Button { Text = "下移", AutoSize = true };
        up.Click += (_, _) => MoveDrawOrder(-1);
        down.Click += (_, _) => MoveDrawOrder(1);
        orderButtons.Controls.Add(up); orderButtons.Controls.Add(down);
        table.Controls.Add(orderButtons); table.SetColumnSpan(orderButtons, 4);
        AddBatchControls(table);
        _propertiesPanel.Controls.Add(table);
    }

    private void AddBatchControls(TableLayoutPanel table)
    {
        var batchGroup = new GroupBox { Text = "批量设置", AutoSize = true, Dock = DockStyle.Top };
        var layout = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
        layout.Controls.Add(_batchFile);
        AddBatchButton(layout, "站立文件", () => SetAllActionFiles(NpcActionKind.Stand, false, _batchFile.SelectedIndex));
        AddBatchButton(layout, "站立特效文件", () => SetAllActionFiles(NpcActionKind.Stand, true, _batchFile.SelectedIndex));
        AddBatchButton(layout, "动作文件", () => SetAllActionFiles(NpcActionKind.Action, false, _batchFile.SelectedIndex));
        AddBatchButton(layout, "动作特效文件", () => SetAllActionFiles(NpcActionKind.Action, true, _batchFile.SelectedIndex));
        layout.Controls.Add(new Label { Text = "间隔", AutoSize = true, Padding = new Padding(3, 8, 0, 0) });
        _batchTime.Width = 75;
        layout.Controls.Add(_batchTime);
        AddBatchButton(layout, "站立间隔", () => SetAllActionTimes(NpcActionKind.Stand, (int)_batchTime.Value));
        AddBatchButton(layout, "动作间隔", () => SetAllActionTimes(NpcActionKind.Action, (int)_batchTime.Value));
        layout.Controls.Add(new Label { Text = "起始图片", AutoSize = true, Padding = new Padding(3, 8, 0, 0) });
        _calcStart.Width = 75; layout.Controls.Add(_calcStart);
        layout.Controls.Add(new Label { Text = "播放数", AutoSize = true, Padding = new Padding(3, 8, 0, 0) });
        _calcPlayCount.Width = 75; layout.Controls.Add(_calcPlayCount);
        layout.Controls.Add(new Label { Text = "空帧", AutoSize = true, Padding = new Padding(3, 8, 0, 0) });
        _calcEmptyCount.Width = 75; layout.Controls.Add(_calcEmptyCount);
        layout.Controls.Add(new Label { Text = "方向数", AutoSize = true, Padding = new Padding(3, 8, 0, 0) });
        _calcDirectionCount.Width = 55; layout.Controls.Add(_calcDirectionCount);
        AddBatchButton(layout, "计算站立", () => CalculateIndexes(NpcActionKind.Stand, false, (int)_calcStart.Value, (int)_calcPlayCount.Value, (int)_calcEmptyCount.Value, (int)_calcDirectionCount.Value));
        AddBatchButton(layout, "计算站立特效", () => CalculateIndexes(NpcActionKind.Stand, true, (int)_calcStart.Value, (int)_calcPlayCount.Value, (int)_calcEmptyCount.Value, (int)_calcDirectionCount.Value));
        AddBatchButton(layout, "计算动作", () => CalculateIndexes(NpcActionKind.Action, false, (int)_calcStart.Value, (int)_calcPlayCount.Value, (int)_calcEmptyCount.Value, (int)_calcDirectionCount.Value));
        AddBatchButton(layout, "计算动作特效", () => CalculateIndexes(NpcActionKind.Action, true, (int)_calcStart.Value, (int)_calcPlayCount.Value, (int)_calcEmptyCount.Value, (int)_calcDirectionCount.Value));
        batchGroup.Controls.Add(layout);
        table.Controls.Add(batchGroup); table.SetColumnSpan(batchGroup, 4);
    }

    private static void AddBatchButton(Control parent, string text, Action operation)
    {
        var button = new Button { Text = text, AutoSize = true };
        button.Click += (_, _) => operation();
        parent.Controls.Add(button);
    }

    private static void AddPair(TableLayoutPanel table, string label1, Control c1, string label2, Control c2)
    {
        int row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(new Label { Text = label1, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 5, 8, 0) }, 0, row);
        c1.Dock = DockStyle.Fill;
        table.Controls.Add(c1, 1, row);
        table.Controls.Add(new Label { Text = label2, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(8, 5, 8, 0) }, 2, row);
        c2.Dock = DockStyle.Fill;
        table.Controls.Add(c2, 3, row);
    }

    private void PopulateChoices()
    {
        var names = _services.EffectImageNames.ToArray();
        foreach (var combo in new[] { _hpFile, _keepFile }) { combo.Items.Clear(); combo.Items.AddRange(names); }
        _batchFile.Items.Clear(); _batchFile.Items.AddRange(names);
        foreach (var columnName in new[] { "File", "EffectFile" })
        {
            var column = (DataGridViewComboBoxColumn)(_actionsGrid.Columns[columnName]
                ?? throw new InvalidOperationException($"Action grid column '{columnName}' is missing."));
            column.Items.Clear(); column.Items.AddRange(names);
        }
        foreach (var combo in new[] { _standMode, _standEffectMode, _actionMode, _actionEffectMode })
        {
            combo.Items.Clear(); combo.Items.AddRange(new object[] { "透明绘制", "普通绘制" });
        }
    }

    private void WireEvents()
    {
        _npcList.SelectedIndexChanged += (_, _) => SelectNpc(_npcList.SelectedIndex);
        _actionsGrid.CellValueChanged += ActionCellValueChanged;
        _actionsGrid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_actionsGrid.IsCurrentCellDirty) _actionsGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _actionsGrid.DataError += (_, e) => { e.ThrowException = false; };
        _saveButton.Click += (_, _) => SaveNpcChanges();
        _saveFileButton.Click += (_, _) => ExportClientConfig();
        _sendConfig.CheckedChanged += (_, _) =>
        {
            if (_loadingControls) return;
            _services.SendCustomNpcConfig = _sendConfig.Checked;
            _services.WriteSetupBool("SendCustomNpcConfig", _sendConfig.Checked);
        };
        _moveTime.ValueChanged += (_, _) => _saveButton.Enabled = true;
        Bind(_hpFile, (_, _) => ChangeBase(c => c.HpFile = _hpFile.SelectedIndex));
        Bind(_hpStart, (_, _) => ChangeBase(c => c.HpStartIndex = (int)_hpStart.Value));
        Bind(_hpBgX, (_, _) => ChangeBase(c => c.HpBackgroundOffsetX = (int)_hpBgX.Value));
        Bind(_hpBgY, (_, _) => ChangeBase(c => c.HpBackgroundOffsetY = (int)_hpBgY.Value));
        Bind(_hpX, (_, _) => ChangeBase(c => c.HpOffsetX = (int)_hpX.Value));
        Bind(_hpY, (_, _) => ChangeBase(c => c.HpOffsetY = (int)_hpY.Value));
        Bind(_hpTextX, (_, _) => ChangeBase(c => c.HpTextOffsetX = (int)_hpTextX.Value));
        Bind(_hpTextY, (_, _) => ChangeBase(c => c.HpTextOffsetY = (int)_hpTextY.Value));
        Bind(_standMode, (_, _) => ChangeBase(c => c.StandDrawMode = (NpcDrawMode)_standMode.SelectedIndex));
        Bind(_standEffectMode, (_, _) => ChangeBase(c => c.StandEffectDrawMode = (NpcDrawMode)_standEffectMode.SelectedIndex));
        Bind(_actionMode, (_, _) => ChangeBase(c => c.ActionDrawMode = (NpcDrawMode)_actionMode.SelectedIndex));
        Bind(_actionEffectMode, (_, _) => ChangeBase(c => c.ActionEffectDrawMode = (NpcDrawMode)_actionEffectMode.SelectedIndex));
        Bind(_keepFile, (_, _) => ChangeBase(c => c.KeepPlayFile = _keepFile.SelectedIndex));
        Bind(_keepIndex, (_, _) => ChangeBase(c => c.KeepPlayIndex = (int)_keepIndex.Value));
        Bind(_keepCount, (_, _) => ChangeBase(c => c.KeepPlayCount = (int)_keepCount.Value));
        Bind(_keepTime, (_, _) => ChangeBase(c => c.KeepPlayTime = (int)_keepTime.Value));
        Bind(_keepX, (_, _) => ChangeBase(c => c.KeepPlayOffsetX = (int)_keepX.Value));
        Bind(_keepY, (_, _) => ChangeBase(c => c.KeepPlayOffsetY = (int)_keepY.Value));
        Bind(_keepBlend, (_, _) => ChangeBase(c => c.KeepPlayBlendDraw = _keepBlend.Checked));
    }

    private void Bind(Control control, EventHandler handler)
    {
        switch (control)
        {
            case NumericUpDown numeric: numeric.ValueChanged += handler; break;
            case ComboBox combo: combo.SelectedIndexChanged += handler; break;
            case CheckBox check: check.CheckedChanged += handler; break;
        }
    }

    private void SelectNpc(int index)
    {
        if (_current is not null && _actionsGrid.IsCurrentCellInEditMode)
            _actionsGrid.EndEdit();
        _current = index >= 0 && index < _configs.Count ? _configs[index] : null;
        _actionsGrid.Rows.Clear();
        SetEditorEnabled(_current is not null);
        if (_current is null) return;

        bool wasChanged = _current.IsChanged;
        bool canSave = _isNpcChanged;
        _loadingControls = true;
        try
        {
            for (int i = 0; i < 8; i++)
            {
                var action = _current.Actions[i];
                AddActionRow(i, NpcActionKind.Stand, action);
                AddActionRow(i, NpcActionKind.Action, action);
            }
            LoadBaseControls(_current.BaseConfig);
            LoadDrawOrder(_current.BaseConfig.DrawOrder);
        }
        finally { _loadingControls = false; }
        SetNpcConfigChanged(wasChanged);
        _isNpcChanged = canSave;
        if (!canSave) _saveButton.Enabled = false;
    }

    private void AddActionRow(int direction, NpcActionKind kind, NpcDirectionAction action)
    {
        int row = _actionsGrid.Rows.Add();
        var view = _actionsGrid.Rows[row];
        view.Tag = (direction, kind);
        view.Cells[0].Value = kind == NpcActionKind.Stand && action.Enabled;
        view.Cells[0].ReadOnly = kind != NpcActionKind.Stand;
        view.Cells[1].Value = kind == NpcActionKind.Stand ? DirectionNames[direction] : "";
        view.Cells[2].Value = kind == NpcActionKind.Stand ? "站立" : "动作";
        view.Cells[3].Value = EffectName(kind == NpcActionKind.Stand ? action.StandFile : action.ActionFile);
        view.Cells[4].Value = kind == NpcActionKind.Stand ? action.StandIndex : action.ActionIndex;
        view.Cells[5].Value = kind == NpcActionKind.Stand ? action.StandCount : action.ActionCount;
        view.Cells[6].Value = kind == NpcActionKind.Stand ? action.StandTime : action.ActionTime;
        view.Cells[7].Value = EffectName(kind == NpcActionKind.Stand ? action.StandEffectFile : action.ActionEffectFile);
        view.Cells[8].Value = kind == NpcActionKind.Stand ? action.StandEffectIndex : action.ActionEffectIndex;
        if (kind == NpcActionKind.Stand)
            view.DefaultCellStyle.BackColor = Color.FromArgb(0xD8, 0xE4, 0xF2);
    }

    private string? EffectName(int index) => index >= 0 && index < _services.EffectImageNames.Count
        ? _services.EffectImageNames[index] : null;

    private int EffectIndex(object? value) => value is string name
        ? Array.IndexOf(_services.EffectImageNames.ToArray(), name) : -1;

    private void ActionCellValueChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (_loadingControls || _current is null || e.RowIndex < 0 || e.ColumnIndex < 0) return;
        var row = _actionsGrid.Rows[e.RowIndex];
        if (row.Tag is not ValueTuple<int, NpcActionKind> identity) return;
        var (direction, kind) = identity;
        var action = _current.Actions[direction];
        object? value = row.Cells[e.ColumnIndex].Value;
        bool changed = false;
        switch (e.ColumnIndex)
        {
            case 0 when kind == NpcActionKind.Stand:
                bool enabled = Convert.ToBoolean(value);
                changed = action.Enabled != enabled; action.Enabled = enabled; break;
            case 3:
                changed = kind == NpcActionKind.Stand
                    ? SetIfChanged(action.StandFile, ToWordUnchecked(EffectIndex(value)), x => action.StandFile = x)
                    : SetIfChanged(action.ActionFile, ToWordUnchecked(EffectIndex(value)), x => action.ActionFile = x); break;
            case 4:
                changed = kind == NpcActionKind.Stand
                    ? SetIfChanged(action.StandIndex, ReadInt(value, e.ColumnIndex), x => action.StandIndex = x)
                    : SetIfChanged(action.ActionIndex, ReadInt(value, e.ColumnIndex), x => action.ActionIndex = x); break;
            case 5:
                changed = kind == NpcActionKind.Stand
                    ? SetIfChanged(action.StandCount, ReadInt(value, e.ColumnIndex), x => action.StandCount = x)
                    : SetIfChanged(action.ActionCount, ReadInt(value, e.ColumnIndex), x => action.ActionCount = x); break;
            case 6:
                changed = kind == NpcActionKind.Stand
                    ? SetIfChanged(action.StandTime, ReadInt(value, e.ColumnIndex), x => action.StandTime = x)
                    : SetIfChanged(action.ActionTime, ReadInt(value, e.ColumnIndex), x => action.ActionTime = x); break;
            case 7:
                changed = kind == NpcActionKind.Stand
                    ? SetIfChanged(action.StandEffectFile, ToWordUnchecked(EffectIndex(value)), x => action.StandEffectFile = x)
                    : SetIfChanged(action.ActionEffectFile, ToWordUnchecked(EffectIndex(value)), x => action.ActionEffectFile = x); break;
            case 8:
                changed = kind == NpcActionKind.Stand
                    ? SetIfChanged(action.StandEffectIndex, ReadInt(value, e.ColumnIndex), x => action.StandEffectIndex = x)
                    : SetIfChanged(action.ActionEffectIndex, ReadInt(value, e.ColumnIndex), x => action.ActionEffectIndex = x); break;
        }
        if (changed) SetNpcConfigChanged();
    }

    private static int ReadInt(object? value, int column)
    {
        if (!int.TryParse(Convert.ToString(value), out int number)) return 0;
        int minimum = column is 4 or 8 ? -1 : column == 6 ? 50 : 0;
        int maximum = column == 5 ? ushort.MaxValue : short.MaxValue;
        return Math.Clamp(number, minimum, maximum);
    }
    private static bool SetIfChanged(int oldValue, int newValue, Action<int> assign)
    {
        if (oldValue == newValue) return false;
        assign(newValue);
        return true;
    }

    private void LoadBaseControls(NpcBaseConfig c)
    {
        _loadingControls = true;
        try
        {
            _hpFile.SelectedIndex = c.HpFile; SetNumeric(_hpStart, c.HpStartIndex);
            SetNumeric(_hpBgX, c.HpBackgroundOffsetX); SetNumeric(_hpBgY, c.HpBackgroundOffsetY);
            SetNumeric(_hpX, c.HpOffsetX); SetNumeric(_hpY, c.HpOffsetY);
            SetNumeric(_hpTextX, c.HpTextOffsetX); SetNumeric(_hpTextY, c.HpTextOffsetY);
            _standMode.SelectedIndex = (int)c.StandDrawMode;
            _standEffectMode.SelectedIndex = (int)c.StandEffectDrawMode;
            _actionMode.SelectedIndex = (int)c.ActionDrawMode;
            _actionEffectMode.SelectedIndex = (int)c.ActionEffectDrawMode;
            _keepFile.SelectedIndex = c.KeepPlayFile; SetNumeric(_keepIndex, c.KeepPlayIndex);
            SetNumeric(_keepCount, c.KeepPlayCount); SetNumeric(_keepTime, c.KeepPlayTime);
            _keepBlend.Checked = c.KeepPlayBlendDraw;
            SetNumeric(_keepX, c.KeepPlayOffsetX); SetNumeric(_keepY, c.KeepPlayOffsetY);
        }
        finally { _loadingControls = false; }
    }

    private void LoadDrawOrder(NpcDrawOrder order)
    {
        int[] orderItems = order switch
        {
            NpcDrawOrder.KeepCharacterEffect => new[] { 0, 1, 2 },
            NpcDrawOrder.KeepEffectCharacter => new[] { 0, 2, 1 },
            NpcDrawOrder.CharacterKeepEffect => new[] { 1, 0, 2 },
            NpcDrawOrder.CharacterEffectKeep => new[] { 1, 2, 0 },
            NpcDrawOrder.EffectKeepCharacter => new[] { 2, 0, 1 },
            _ => new[] { 2, 1, 0 }
        };
        _drawOrder.Items.Clear();
        foreach (int value in orderItems) _drawOrder.Items.Add(new DrawOrderItem(value));
        _drawOrder.SelectedIndex = 0;
    }

    private void MoveDrawOrder(int delta)
    {
        if (_current is null) return;
        int index = _drawOrder.SelectedIndex, next = index + delta;
        if (index < 0 || next < 0 || next >= _drawOrder.Items.Count) return;
        object item = _drawOrder.Items[index]!;
        _drawOrder.Items.RemoveAt(index); _drawOrder.Items.Insert(next, item); _drawOrder.SelectedIndex = next;
        int first = ((DrawOrderItem)_drawOrder.Items[0]!).Value;
        int second = ((DrawOrderItem)_drawOrder.Items[1]!).Value;
        _current.BaseConfig.DrawOrder = (first, second) switch
        {
            (0, 1) => NpcDrawOrder.KeepCharacterEffect, (0, 2) => NpcDrawOrder.KeepEffectCharacter,
            (1, 0) => NpcDrawOrder.CharacterKeepEffect, (1, 2) => NpcDrawOrder.CharacterEffectKeep,
            (2, 0) => NpcDrawOrder.EffectKeepCharacter, _ => NpcDrawOrder.EffectCharacterKeep
        };
        SetNpcConfigChanged();
    }

    private sealed record DrawOrderItem(int Value) { public override string ToString() => DrawOrderNames[Value]; }

    private void ChangeBase(Action<NpcBaseConfig> update)
    {
        if (_loadingControls || _current is null) return;
        update(_current.BaseConfig);
        SetNpcConfigChanged();
    }

    private void SetNpcConfigChanged(bool isChanged = true)
    {
        if (_current is null) return;
        _current.SetChanged(isChanged);
        _isNpcChanged = true;
        _saveButton.Enabled = true;
        if (_npcList.SelectedIndex >= 0)
            _npcList.Invalidate(_npcList.GetItemRectangle(_npcList.SelectedIndex));
    }

    /// <summary>Applies a batch file choice to the four corresponding fields of all eight directions.</summary>
    public void SetAllActionFiles(NpcActionKind kind, bool effects, int fileIndex)
    {
        if (_current is null) return;
        ushort packedFileIndex = ToWordUnchecked(fileIndex);
        foreach (var action in _current.Actions)
        {
            if (kind == NpcActionKind.Stand && effects) action.StandEffectFile = packedFileIndex;
            else if (kind == NpcActionKind.Stand) action.StandFile = packedFileIndex;
            else if (effects) action.ActionEffectFile = packedFileIndex;
            else action.ActionFile = packedFileIndex;
        }
        SetNpcConfigChanged(); _actionsGrid.Invalidate();
    }

    /// <summary>Matches the source's batch time buttons: effect times are not modified.</summary>
    public void SetAllActionTimes(NpcActionKind kind, int time)
    {
        if (_current is null) return;
        foreach (var action in _current.Actions)
        {
            if (kind == NpcActionKind.Stand) action.StandTime = ToWordUnchecked(time);
            else action.ActionTime = ToWordUnchecked(time);
        }
        SetNpcConfigChanged(); _actionsGrid.Invalidate();
    }

    /// <summary>Calculates indexes using start + (play count + empty count) * direction.</summary>
    public void CalculateIndexes(NpcActionKind kind, bool effects, int startIndex, int playCount, int emptyCount, int directionCount)
    {
        if (_current is null) return;
        int count = Math.Clamp(directionCount, 0, _current.Actions.Length);
        for (int i = 0; i < count; i++)
        {
            int index = unchecked(startIndex + (playCount + emptyCount) * i);
            var action = _current.Actions[i];
            if (kind == NpcActionKind.Stand && effects) action.StandEffectIndex = ToSmallIntUnchecked(index);
            else if (kind == NpcActionKind.Stand) { action.StandIndex = ToSmallIntUnchecked(index); action.StandCount = ToWordUnchecked(playCount); }
            else if (effects) action.ActionEffectIndex = ToSmallIntUnchecked(index);
            else { action.ActionIndex = ToSmallIntUnchecked(index); action.ActionCount = ToWordUnchecked(playCount); }
        }
        SetNpcConfigChanged(); _actionsGrid.Invalidate();
    }

    private void SaveNpcChanges()
    {
        if (_actionsGrid.IsCurrentCellInEditMode) _actionsGrid.EndEdit();
        foreach (var config in _configs)
            if (config.IsChanged)
            {
                _services.SaveNpcToIni(config);
                config.SetChanged(false);
            }

        var clientRecords = new List<NpcClientConfig>(_configs.Count);
        if (_services.MultiThreadRun) MonitorEnter();
        try
        {
            foreach (var config in _configs)
            {
                var enabled = config.Actions.Where(a => a.Enabled).ToArray();
                var disabled = config.Actions.Where(a => !a.Enabled).ToArray();
                var reordered = enabled.Concat(disabled).ToArray();
                clientRecords.Add(new NpcClientConfig(config.NpcAppearance, (ushort)enabled.Length, config.BaseConfig, reordered));
            }
            _services.RebuildCompressedNpcList(clientRecords);
        }
        finally { if (_services.MultiThreadRun) MonitorExit(); }
        _services.CustomNpcMoveTime = (int)_moveTime.Value;
        _services.WriteSetupInteger("CustomNpcMoveTime", _services.CustomNpcMoveTime);
        _isNpcChanged = false;
        _saveButton.Enabled = false;
        _npcList.Invalidate();
    }

    private void ExportClientConfig()
    {
        using var dialog = new SaveFileDialog { Filter = "NPC 配置文件 (*.dat)|*.dat|所有文件 (*.*)|*.*", DefaultExt = "dat", AddExtension = true };
        if (!string.IsNullOrWhiteSpace(_services.CustomNpcClientConfigFileName))
            dialog.FileName = _services.CustomNpcClientConfigFileName;
        // Delphi's file dialog changes the process working directory. Restore it to the
        // executable directory after either confirmation or cancellation.
        Environment.CurrentDirectory = _services.ApplicationDirectory;
        DialogResult result = dialog.ShowDialog(this);
        Environment.CurrentDirectory = _services.ApplicationDirectory;
        if (result != DialogResult.OK)
        {
            return;
        }
        string fileName = Path.ChangeExtension(dialog.FileName, ".dat");
        _services.CustomNpcClientConfigFileName = fileName;
        _services.WriteSetupString("CustomNpcClientConfigFileName", fileName);
        if (_services.MultiThreadRun) MonitorEnter();
        try { _services.SaveClientConfigs(_configs, fileName); }
        finally { if (_services.MultiThreadRun) MonitorExit(); }
        MessageBox.Show(this, "已经生成自定义NPC登录器配置文件", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void SetEditorEnabled(bool enabled)
    {
        _actionsGrid.Enabled = enabled;
        _propertiesPanel.Enabled = enabled;
        _drawOrder.Enabled = enabled;
    }

    private static NumericUpDown Numeric(decimal minimum, decimal maximum) => new()
    {
        Minimum = minimum, Maximum = maximum, ThousandsSeparator = false, Width = 110
    };
    private static ComboBox FileCombo() => new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private static ComboBox DrawModeCombo() => new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private static void SetNumeric(NumericUpDown control, int value)
    {
        control.Value = Math.Clamp((decimal)value, control.Minimum, control.Maximum);
    }

    private static ushort ToWordUnchecked(int value) => unchecked((ushort)value);
    private static short ToSmallIntUnchecked(int value) => unchecked((short)value);
}
