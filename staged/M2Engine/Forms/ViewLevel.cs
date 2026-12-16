using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Mutable counterpart of Delphi TBaseAbilInfo.</summary>
public sealed class BaseAbility
{
    public long AC1 { get; set; }
    public long AC2 { get; set; }
    public long MAC1 { get; set; }
    public long MAC2 { get; set; }
    public long DC1 { get; set; }
    public long DC2 { get; set; }
    public long MC1 { get; set; }
    public long MC2 { get; set; }
    public long SC1 { get; set; }
    public long SC2 { get; set; }
    public long MaxHP { get; set; }
    public long MaxMP { get; set; }
    public long MaxWeight { get; set; }
    public long MaxWearWeight { get; set; }
    public long MaxHandWeight { get; set; }

    public long Get(string name) => (long)(GetType().GetProperty(name)?.GetValue(this) ?? 0L);
    public void Set(string name, long value) => GetType().GetProperty(name)?.SetValue(this, value);
    public BaseAbility Copy() => (BaseAbility)MemberwiseClone();
}

/// <summary>Per-job settings: 1000 explicit levels followed by the per-level increment.</summary>
public sealed class ActorBaseAbility
{
    public bool AutoCalcLevel1000 { get; set; } = true;
    public BaseAbility[] Base { get; } = Enumerable.Range(0, 1000).Select(_ => new BaseAbility()).ToArray();
    public BaseAbility Add { get; } = new();
}

/// <summary>Shared settings model that the server host binds to M2Share.g_BaseAbilConfig.</summary>
public sealed class BaseAbilityConfig
{
    public bool UseDefault { get; set; } = true;
    public ActorBaseAbility[] HumAbil { get; } = Enumerable.Range(0, 3).Select(_ => new ActorBaseAbility()).ToArray();
    public ActorBaseAbility[] HeroAbil { get; } = Enumerable.Range(0, 3).Select(_ => new ActorBaseAbility()).ToArray();
}

/// <summary>
/// Adapter around TPlayObject/THeroObject and g_MapManager. The original recalculation
/// formulas and engine configuration remain authoritative in the Delphi engine until ported.
/// </summary>
public interface ILevelPreviewActor : IDisposable
{
    int Job { get; set; }
    int Level { get; set; }
    bool IsDummy { get; set; }
    long MaxExp { get; }
    long HP { get; }
    long MP { get; }
    long Weight { get; }
    long WearWeight { get; }
    long HandWeight { get; }
    BaseAbility Current { get; }
    void InitializeAtMap(string mapName, int x, int y);
    void RecalculateLevelAbilities(bool force);
    void RecalculateAbilities();
    void HasLevelUp(int previousLevel, bool sendMessages);
}

public interface IViewLevelHost
{
    BaseAbilityConfig Configuration { get; }
    string SelfFilePath { get; }
    string ConfigFileName { get; }
    ILevelPreviewActor CreatePlayer();
    ILevelPreviewActor CreateHero();
    bool ConfirmInitializeCustomLevels(IWin32Window owner);
}

/// <summary>
/// C# WinForms port of ViewLevel.pas. Statistics editing, 1000-level preview,
/// initialization, mode switching, and BaseAbil.ini serialization are preserved.
/// Bind IViewLevelHost to M2Share, Envir, TPlayObject and THeroObject when integrating.
/// </summary>
public sealed class ViewLevel : Form
{
    private static readonly string[] StatNames =
    {
        "AC1", "AC2", "MAC1", "MAC2", "DC1", "DC2", "MC1", "MC2", "SC1", "SC2",
        "MaxHP", "MaxMP", "MaxWeight", "MaxWearWeight", "MaxHandWeight"
    };
    private readonly IViewLevelHost _host;
    private readonly NumericUpDown[] _baseValues = new NumericUpDown[15];
    private readonly NumericUpDown[] _addValues = new NumericUpDown[15];
    private readonly ComboBox _previewJob = new();
    private readonly ComboBox _previewKind = new();
    private readonly ComboBox _editJob = new();
    private readonly ComboBox _editKind = new();
    private readonly NumericUpDown _previewLevel = new();
    private readonly NumericUpDown _editLevel = new();
    private readonly ListBox _previewLevels = new();
    private readonly ListBox _editLevels = new();
    private readonly DataGridView _summary = new();
    private readonly RadioButton _defaultMode = new();
    private readonly RadioButton _customMode = new();
    private readonly RadioButton _autoCalc = new();
    private readonly RadioButton _customAdd = new();
    private readonly GroupBox _addGroup = new();
    private readonly Button _save = new();
    private Font? _modeFont;
    private bool _loading;
    private bool _levelsPopulated;
    private ILevelPreviewActor? _player;
    private ILevelPreviewActor? _hero;

    public ViewLevel(IViewLevelHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "人物等级属性";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(768, 654);
        MinimizeBox = true;
        MaximizeBox = false;
        Font = new Font("宋体", 9f, FontStyle.Regular, GraphicsUnit.Point);
        _modeFont = new Font(Font, FontStyle.Bold);
        BuildControls();
        Load += (_, _) => PopulateLevels();
        FormClosed += (_, _) => DisposePreviewActors();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            DisposePreviewActors();
            _modeFont?.Dispose();
            _modeFont = null;
        }
        base.Dispose(disposing);
    }

    private void BuildControls()
    {
        var left = new GroupBox { Bounds = new Rectangle(13, 9, 368, 608) };
        var right = new GroupBox { Bounds = new Rectangle(390, 9, 368, 608) };
        Controls.Add(left);
        Controls.Add(right);
        _defaultMode.Text = "使用引擎默认等级属性";
        _defaultMode.Font = _modeFont!;
        _defaultMode.SetBounds(23, 7, 154, 17);
        _defaultMode.Click += ModeClicked;
        _customMode.Text = "使用自定义等级属性";
        _customMode.Font = _modeFont!;
        _customMode.SetBounds(399, 7, 146, 17);
        _customMode.Click += ModeClicked;
        Controls.Add(_defaultMode);
        Controls.Add(_customMode);
        _previewKind.Items.AddRange(new object[] { "人物", "英雄" });
        _previewKind.SelectedIndex = 0;
        _previewKind.SetBounds(187, 20, 68, 22);
        _previewKind.SelectedIndexChanged += (_, _) => RefreshPreview();
        left.Controls.Add(_previewKind);
        _previewJob.Items.AddRange(new object[] { "战士", "法师", "道士" });
        _previewJob.SelectedIndex = 0;
        _previewJob.SetBounds(303, 20, 55, 22);
        _previewJob.SelectedIndexChanged += (_, _) => RefreshPreview();
        left.Controls.Add(_previewJob);
        _previewLevel.Minimum = 1;
        _previewLevel.Maximum = 1000;
        _previewLevel.Value = 1;
        _previewLevel.SetBounds(18, 40, 108, 22);
        _previewLevel.ValueChanged += (_, _) => RefreshPreview();
        left.Controls.Add(_previewLevel);
        _previewLevels.ItemHeight = 12;
        _previewLevels.IntegralHeight = false;
        _previewLevels.SetBounds(18, 67, 108, 526);
        _previewLevels.SelectedIndexChanged += (_, _) =>
        {
            if (_previewLevels.SelectedIndex >= 0) _previewLevel.Value = _previewLevels.SelectedIndex + 1;
        };
        left.Controls.Add(_previewLevels);
        _summary.SetBounds(145, 48, 213, 551);
        _summary.AllowUserToAddRows = false;
        _summary.AllowUserToDeleteRows = false;
        _summary.RowHeadersVisible = false;
        _summary.ColumnCount = 2;
        _summary.Columns[0].Name = "属性";
        _summary.Columns[0].HeaderText = "属性";
        _summary.Columns[1].Name = "数值";
        _summary.Columns[1].HeaderText = "数值";
        _summary.Columns[0].Width = 50;
        _summary.Columns[1].Width = 157;
        _summary.ColumnHeadersHeight = 18;
        _summary.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        _summary.RowTemplate.Height = 18;
        _summary.AllowUserToResizeRows = false;
        foreach (var title in new[] { "经验值", "防御", "魔防", "攻击力", "魔法", "道术", "生命值", "魔法值", "背包", "负重", "腕力", "" })
        {
            int rowIndex = _summary.Rows.Add(title, "");
            _summary.Rows[rowIndex].Height = 18;
        }
        left.Controls.Add(_summary);

        _editKind.Items.AddRange(new object[] { "人物", "英雄" });
        _editKind.SelectedIndex = 0;
        _editKind.SetBounds(187, 20, 68, 22);
        _editKind.SelectedIndexChanged += (_, _) => RefreshEditor();
        right.Controls.Add(_editKind);
        _editJob.Items.AddRange(new object[] { "战士", "法师", "道士" });
        _editJob.SelectedIndex = 0;
        _editJob.SetBounds(303, 20, 55, 22);
        _editJob.SelectedIndexChanged += (_, _) => RefreshEditor();
        right.Controls.Add(_editJob);
        _editLevel.Minimum = 1;
        _editLevel.Maximum = 1000;
        _editLevel.Value = 1;
        _editLevel.SetBounds(18, 40, 108, 22);
        _editLevel.ValueChanged += (_, _) => RefreshEditor();
        right.Controls.Add(_editLevel);
        _editLevels.ItemHeight = 12;
        _editLevels.IntegralHeight = false;
        _editLevels.SetBounds(18, 67, 108, 526);
        _editLevels.SelectedIndexChanged += (_, _) =>
        {
            if (_editLevels.SelectedIndex >= 0) _editLevel.Value = _editLevels.SelectedIndex + 1;
        };
        right.Controls.Add(_editLevels);

        var baseGroup = new GroupBox { Text = "1000级以内属性", Bounds = new Rectangle(145, 48, 213, 253) };
        var addGroup = new GroupBox { Text = "1000级以后每级增加属性", Bounds = new Rectangle(145, 344, 213, 255) };
        _addGroup.Text = addGroup.Text;
        _addGroup.Bounds = addGroup.Bounds;
        _addGroup.Enabled = false;
        right.Controls.Add(baseGroup);
        right.Controls.Add(_addGroup);
        _autoCalc.Text = "1000级以后引擎自动计算属性";
        _autoCalc.SetBounds(143, 306, 220, 18);
        _autoCalc.CheckedChanged += AutoCalcChanged;
        right.Controls.Add(_autoCalc);
        _customAdd.Text = "1000级以后每级自定义增加属性";
        _customAdd.SetBounds(143, 324, 220, 18);
        _customAdd.CheckedChanged += AutoCalcChanged;
        right.Controls.Add(_customAdd);
        for (var i = 0; i < StatNames.Length; i++)
        {
            var label = new Label { Text = StatNames[i], AutoSize = false, Bounds = new Rectangle(4, 19 + i * 15, 72, 20) };
            _baseValues[i] = CreateEditor(baseGroup, label, 77, 18 + i * 15, false, i);
            _addValues[i] = CreateEditor(_addGroup, new Label { Text = StatNames[i], Bounds = new Rectangle(4, 19 + i * 15, 72, 20) }, 77, 18 + i * 15, true, i);
        }
        _save.Text = "保存(&S)";
        _save.Enabled = false;
        _save.SetBounds(693, 622, 65, 25);
        _save.Click += (_, _) => SaveConfiguration();
        Controls.Add(_save);
        var initialize = new Button { Text = "初始化自定义等级属性", Bounds = new Rectangle(389, 622, 163, 25) };
        initialize.Click += (_, _) => InitializeCustomLevels();
        Controls.Add(initialize);
    }

    private NumericUpDown CreateEditor(Control parent, Label label, int x, int y, bool isAdd, int index)
    {
        parent.Controls.Add(label);
        var editor = new NumericUpDown
        {
            Minimum = 0,
            Maximum = label.Text.StartsWith("MaxWeight", StringComparison.Ordinal) ||
                      label.Text.StartsWith("MaxWearWeight", StringComparison.Ordinal) ||
                      label.Text.StartsWith("MaxHandWeight", StringComparison.Ordinal)
                ? 65_535
                : label.Text.StartsWith("MaxHP", StringComparison.Ordinal) || label.Text.StartsWith("MaxMP", StringComparison.Ordinal)
                    ? uint.MaxValue
                    : 2_147_483_647,
            ThousandsSeparator = false,
            Bounds = new Rectangle(x, y, 123, 21)
        };
        editor.ValueChanged += (_, _) => AbilityChanged(isAdd, index);
        parent.Controls.Add(editor);
        return editor;
    }

    private void PopulateLevels()
    {
        if (_levelsPopulated) return;
        _loading = true;
        try
        {
            for (var level = 1; level <= 1000; level++)
            {
                var text = $"{level}级";
                _previewLevels.Items.Add(text);
                _editLevels.Items.Add(text);
            }
            _levelsPopulated = true;
            _defaultMode.Checked = _host.Configuration.UseDefault;
            _customMode.Checked = !_host.Configuration.UseDefault;
            _previewLevel.Value = 1;
            _editLevel.Value = 1;
        }
        finally { _loading = false; }
        _save.Enabled = false;
        EnsurePreviewActors();
        RefreshPreview();
        RefreshEditor();
    }

    /// <summary>Open equivalent: initializes preview objects and displays this modal editor.</summary>
    public DialogResult OpenDialog(IWin32Window? owner = null)
    {
        EnsurePreviewActors();
        _defaultMode.Checked = _host.Configuration.UseDefault;
        _customMode.Checked = !_host.Configuration.UseDefault;
        _save.Enabled = false;
        return ShowDialog(owner);
    }

    private void EnsurePreviewActors()
    {
        _player ??= _host.CreatePlayer();
        _hero ??= _host.CreateHero();
        foreach (var actor in new[] { _player, _hero })
        {
            actor!.Level = 1;
            actor.Job = 0;
            actor.InitializeAtMap("0", 330, 266);
        }
    }

    private void DisposePreviewActors()
    {
        _player?.Dispose(); _player = null;
        _hero?.Dispose(); _hero = null;
    }

    private void RefreshPreview()
    {
        if (_loading || _player is null || _hero is null) return;
        var level = (int)_previewLevel.Value;
        _player.Level = _hero.Level = level;
        _player.Job = _hero.Job = Math.Max(0, _previewJob.SelectedIndex);
        Recalculate(_player);
        Recalculate(_hero);
        var actor = _previewKind.SelectedIndex == 1 ? _hero : _player;
        var fields = new[]
        {
            $"{actor.MaxExp}", Pair(actor.Current.AC1, actor.Current.AC2), Pair(actor.Current.MAC1, actor.Current.MAC2),
            Pair(actor.Current.DC1, actor.Current.DC2), Pair(actor.Current.MC1, actor.Current.MC2), Pair(actor.Current.SC1, actor.Current.SC2),
            Pair(actor.HP, actor.Current.MaxHP), Pair(actor.MP, actor.Current.MaxMP), Pair(actor.Weight, actor.Current.MaxWeight),
            Pair(actor.WearWeight, actor.Current.MaxWearWeight), Pair(actor.HandWeight, actor.Current.MaxHandWeight)
        };
        for (var i = 0; i < fields.Length; i++) _summary.Rows[i].Cells[1].Value = fields[i];
    }

    private static string Pair(long current, long maximum) => $"{current}/{maximum}";

    private static void Recalculate(ILevelPreviewActor actor)
    {
        actor.RecalculateLevelAbilities(true);
        actor.RecalculateAbilities();
        actor.HasLevelUp(0, false);
    }

    private ActorBaseAbility CurrentActorConfig =>
        (_editKind.SelectedIndex == 1 ? _host.Configuration.HeroAbil : _host.Configuration.HumAbil)[Math.Clamp(_editJob.SelectedIndex, 0, 2)];

    private int CurrentLevelIndex => Math.Clamp((int)_editLevel.Value - 1, 0, 999);

    private void RefreshEditor()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            var actor = CurrentActorConfig;
            var level = actor.Base[CurrentLevelIndex];
            for (var i = 0; i < StatNames.Length; i++)
            {
                _baseValues[i].Value = ClampValue(level.Get(StatNames[i]), _baseValues[i].Maximum);
                _addValues[i].Value = ClampValue(actor.Add.Get(StatNames[i]), _addValues[i].Maximum);
            }
            _autoCalc.Checked = actor.AutoCalcLevel1000;
            _customAdd.Checked = !actor.AutoCalcLevel1000;
            _addGroup.Enabled = !actor.AutoCalcLevel1000;
        }
        finally { _loading = false; }
    }

    private static decimal ClampValue(long value, decimal max) => Math.Clamp((decimal)Math.Max(0, value), 0, max);

    private void AbilityChanged(bool isAdd, int index)
    {
        if (_loading || index < 0 || index >= StatNames.Length) return;
        var actor = CurrentActorConfig;
        (isAdd ? actor.Add : actor.Base[CurrentLevelIndex]).Set(StatNames[index], (long)(isAdd ? _addValues[index].Value : _baseValues[index].Value));
        _save.Enabled = true;
    }

    private void AutoCalcChanged(object? sender, EventArgs e)
    {
        if (_loading || !ReferenceEquals(sender, _autoCalc) && !ReferenceEquals(sender, _customAdd)) return;
        var auto = _autoCalc.Checked;
        CurrentActorConfig.AutoCalcLevel1000 = auto;
        _addGroup.Enabled = !auto;
        foreach (var value in _addValues) value.Enabled = !auto;
        _save.Enabled = true;
    }

    private void ModeClicked(object? sender, EventArgs e)
    {
        var useDefault = ReferenceEquals(sender, _defaultMode);
        if (_host.Configuration.UseDefault == useDefault) return;
        _host.Configuration.UseDefault = useDefault;
        _save.Enabled = true;
    }

    private void InitializeCustomLevels()
    {
        if (!_host.ConfirmInitializeCustomLevels(this)) return;
        using (var actor = _host.CreatePlayer())
        {
            actor.IsDummy = true;
            actor.Level = 1;
            actor.Job = 0;
            actor.InitializeAtMap("0", 330, 266);
            for (var job = 0; job <= 2; job++)
            {
                var config = _host.Configuration.HumAbil[job];
                config.AutoCalcLevel1000 = true;
                actor.Job = job;
                for (var level = 0; level < config.Base.Length; level++)
                {
                    actor.Level = level + 1;
                    actor.RecalculateLevelAbilities(true);
                    actor.RecalculateAbilities();
                    CopyAbilities(actor.Current, config.Base[level]);
                }
            }
        }
        using (var actor = _host.CreateHero())
        {
            actor.IsDummy = true;
            actor.Level = 1;
            actor.Job = 0;
            actor.InitializeAtMap("0", 330, 266);
            for (var job = 0; job <= 2; job++)
            {
                var config = _host.Configuration.HeroAbil[job];
                config.AutoCalcLevel1000 = true;
                actor.Job = job;
                for (var level = 0; level < config.Base.Length; level++)
                {
                    actor.Level = level + 1;
                    actor.RecalculateLevelAbilities(true);
                    actor.RecalculateAbilities();
                    CopyAbilities(actor.Current, config.Base[level]);
                }
            }
        }
        RefreshEditor();
        _save.Enabled = true;
    }

    private static void CopyAbilities(BaseAbility source, BaseAbility target)
    {
        foreach (var stat in StatNames) target.Set(stat, source.Get(stat));
    }

    private void SaveConfiguration()
    {
        var lines = new List<string> { "[Setup]", "UseDefault=" + (_host.Configuration.UseDefault ? "1" : "0") };
        AppendSections(lines, "Hum", _host.Configuration.HumAbil);
        AppendSections(lines, "Hero", _host.Configuration.HeroAbil);
        var path = Path.Combine(_host.SelfFilePath, _host.ConfigFileName);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllLines(path, lines, Encoding.Default);
        _save.Enabled = false;
    }

    private static void AppendSections(List<string> lines, string prefix, ActorBaseAbility[] jobs)
    {
        for (var job = 0; job < jobs.Length; job++)
        {
            var actor = jobs[job];
            lines.Add("");
            lines.Add($"[{prefix}_{job}]");
            lines.Add("AutoCalcLevel1000=" + (actor.AutoCalcLevel1000 ? "1" : "0"));
            for (var level = 0; level < actor.Base.Length; level++)
            {
                lines.Add("");
                foreach (var stat in StatNames) lines.Add($"{stat}_{level + 1}={actor.Base[level].Get(stat).ToString(CultureInfo.InvariantCulture)}");
            }
            lines.Add("");
            foreach (var stat in StatNames) lines.Add($"Add{stat}={actor.Add.Get(stat).ToString(CultureInfo.InvariantCulture)}");
        }
    }
}
