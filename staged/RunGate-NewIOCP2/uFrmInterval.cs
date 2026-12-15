using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>The ordinal order from GateShare.TAntiPlugActionMode.</summary>
public enum IntervalActionMode
{
    Hit, Spell, Walk, Run, Turn, CutMeat,
    WalkToHit, HitToWalk, RunToHit, HitToRun,
    WalkToSpell, SpellToWalk, RunToSpell, SpellToRun,
    TurnToHit, HitToTurn, TurnToSpell, SpellToTurn,
    CutMeatToHit, CutMeatToSpell, MoveToTurn, TurnToMove,
    MoveToCutMeat, CutMeatToMove, HitConcurrent, SpellConcurrent, MoveConcurrent
}

public sealed record SpeedIntervalModeInfo(
    string Caption, string SpeedColumnCaption, string IntervalColumnCaption,
    string IniSection, string IntervalFileName, bool ShowClientSync);

/// <summary>
/// Adapter for GateShare globals, INI persistence, error messages, and the
/// packed client interval blob. Interval values are Delphi Word values.
/// </summary>
public interface IIntervalSettingsHost
{
    ushort[] ReadIntervals(IntervalActionMode mode);
    void SetInterval(IntervalActionMode mode, int index, ushort value);
    bool ReadSendToClient(IntervalActionMode mode);
    void SetSendToClient(IntervalActionMode mode, bool enabled);
    void SaveIntervalFile(string fileName, IReadOnlyList<(int Speed, ushort Interval)> values);
    void SaveSendToClientSetting(string section, bool enabled);
    void RebuildSendToClientSpeedIntervalsText();
    void ShowError(string message);
}

public readonly record struct SpeedIntervalRow(int Speed, ushort Interval)
{
    // The Delphi grid prints +0 for the center row and an explicit '+' for
    // every nonnegative speed, while negative speeds use ordinary integers.
    public string SpeedLabel => Speed >= 0 ? "+" + Speed.ToString(CultureInfo.InvariantCulture)
                                           : Speed.ToString(CultureInfo.InvariantCulture);
}

/// <summary>Behavioral port of the non-visual rules in uFrmInterval.pas.</summary>
public sealed class SpeedIntervalEditor
{
    public const int HalfIntervalCount = 200;
    public const int IntervalCount = HalfIntervalCount * 2 + 1;
    public const string InvalidIntervalMessage = "输入的数据必须大于0";

    private static readonly IReadOnlyDictionary<IntervalActionMode, SpeedIntervalModeInfo> Modes =
        new Dictionary<IntervalActionMode, SpeedIntervalModeInfo>
        {
            [IntervalActionMode.Hit] = new("攻击间隔设置", "攻击加速", "间隔检测", "Hit", "HitIntervals.ini", false),
            [IntervalActionMode.Spell] = new("魔法间隔设置", "魔法加速", "间隔检测", "Spell", "SpellIntervals.ini", false),
            [IntervalActionMode.Walk] = new("走路间隔设置", "走路加速", "间隔检测", "Walk", "WalkIntervals.ini", false),
            [IntervalActionMode.Run] = new("跑步间隔设置", "跑步加速", "间隔检测", "Run", "RunIntervals.ini", false),
            [IntervalActionMode.WalkToHit] = new("走路到攻击间隔设置", "攻击加速", "间隔检测", "WalkToHit", "WalkToHitIntervals.ini", true),
            [IntervalActionMode.HitToWalk] = new("攻击到走路间隔设置", "走路加速", "间隔检测", "HitToWalk", "HitToWalkIntervals.ini", true),
            [IntervalActionMode.RunToHit] = new("跑步到攻击间隔设置", "攻击加速", "间隔检测", "RunToHit", "RunToHitIntervals.ini", true),
            [IntervalActionMode.HitToRun] = new("攻击到跑步间隔设置", "跑步加速", "间隔检测", "HitToRun", "HitToRunIntervals.ini", true),
            [IntervalActionMode.WalkToSpell] = new("走路到魔法间隔设置", "魔法加速", "间隔检测", "WalkToSpell", "WalkToSpellIntervals.ini", true),
            [IntervalActionMode.SpellToWalk] = new("魔法到走路间隔设置", "走路加速", "间隔检测", "SpellToWalk", "SpellToWalkIntervals.ini", true),
            [IntervalActionMode.RunToSpell] = new("跑步到魔法间隔设置", "魔法加速", "间隔检测", "RunToSpell", "RunToSpellIntervals.ini", true),
            [IntervalActionMode.SpellToRun] = new("魔法到跑步间隔设置", "跑步加速", "间隔检测", "SpellToRun", "SpellToRunIntervals.ini", true),
            [IntervalActionMode.TurnToHit] = new("转向到攻击间隔设置", "攻击加速", "间隔检测", "TurnToHit", "TurnToHitIntervals.ini", true),
            [IntervalActionMode.TurnToSpell] = new("转向到魔法间隔设置", "魔法加速", "间隔检测", "TurnToSpell", "TurnToSpellIntervals.ini", true),
            [IntervalActionMode.CutMeatToHit] = new("挖肉到攻击间隔设置", "攻击加速", "间隔检测", "CutMeatToHit", "CutMeatToHitIntervals.ini", true),
            [IntervalActionMode.CutMeatToSpell] = new("挖肉到魔法间隔设置", "魔法加速", "间隔检测", "CutMeatToSpell", "CutMeatToSpellIntervals.ini", true),
            [IntervalActionMode.TurnToMove] = new("转向到移动间隔设置", "移动加速", "间隔检测", "TurnToMove", "TurnToMoveIntervals.ini", true),
            [IntervalActionMode.CutMeatToMove] = new("挖肉到移动间隔设置", "移动加速", "间隔检测", "CutMeatToMove", "CutMeatToMoveIntervals.ini", true)
        };

    private readonly IIntervalSettingsHost _host;
    private readonly ushort[] _initialIntervals;

    public IntervalActionMode Mode { get; }
    public SpeedIntervalModeInfo Info { get; }
    public bool SendToClient { get; set; }

    public SpeedIntervalEditor(IntervalActionMode mode, IIntervalSettingsHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        if (!Modes.TryGetValue(mode, out var info))
            throw new ArgumentOutOfRangeException(nameof(mode), "This action mode does not use speed intervals.");
        Mode = mode;
        Info = info;
        _initialIntervals = host.ReadIntervals(mode);
        if (_initialIntervals.Length != IntervalCount)
            throw new ArgumentException($"Expected {IntervalCount} interval values.", nameof(host));
        SendToClient = info.ShowClientSync && host.ReadSendToClient(mode);
    }

    public static bool TryGetModeInfo(IntervalActionMode mode, out SpeedIntervalModeInfo info) =>
        Modes.TryGetValue(mode, out info!);

    public IReadOnlyList<SpeedIntervalRow> CreateRows()
    {
        var rows = new SpeedIntervalRow[IntervalCount];
        for (int i = 0; i < rows.Length; i++)
            rows[i] = new SpeedIntervalRow(i - HalfIntervalCount, _initialIntervals[i]);
        return rows;
    }

    public static bool TryCreateBatch(int speedAtZero, int decrementPerSpeedStep,
        out int[] intervals)
    {
        intervals = Array.Empty<int>();
        if (speedAtZero <= 0) return false;
        intervals = new int[IntervalCount];
        for (int i = 0; i < intervals.Length; i++)
        {
            int speedOffset = i - HalfIntervalCount;
            // Delphi Integer arithmetic is unchecked by default in this unit.
            int value = unchecked(speedAtZero - decrementPerSpeedStep * speedOffset);
            intervals[i] = Math.Max(5, value);
        }
        return true;
    }

    /// <summary>
    /// Applies rows in source order. As in Delphi, values before the first
    /// invalid row have already reached shared state when validation fails.
    /// </summary>
    public bool TryApply(IReadOnlyList<string?> values, out int invalidIndex)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count != IntervalCount)
            throw new ArgumentException($"Expected {IntervalCount} rows.", nameof(values));

        var persisted = new (int Speed, ushort Interval)[IntervalCount];
        for (int i = 0; i < IntervalCount; i++)
        {
            int parsed = Wave9_043_IntervalCellParsingPolicy.ParseStrToIntDefZero(values[i]);
            if (parsed <= 0)
            {
                invalidIndex = i;
                _host.ShowError(InvalidIntervalMessage);
                return false;
            }

            // Delphi assigns Integer to Word with range checking disabled in
            // this unit's normal build, so preserve the low 16 bits.
            ushort interval = unchecked((ushort)parsed);
            _host.SetInterval(Mode, i, interval);
            persisted[i] = (i - HalfIntervalCount, interval);
        }

        if (Info.IntervalFileName.Length > 0)
            _host.SaveIntervalFile(Info.IntervalFileName, persisted);

        if (Info.ShowClientSync)
        {
            _host.SetSendToClient(Mode, SendToClient);
            _host.SaveSendToClientSetting(Info.IniSection, SendToClient);
        }

        _host.RebuildSendToClientSpeedIntervalsText();
        invalidIndex = -1;
        return true;
    }
}

/// <summary>WinForms port of the DFM-backed interval editor.</summary>
public sealed class TFrmInterval : Form
{
    private readonly SpeedIntervalEditor _editor;
    private readonly IIntervalSettingsHost _host;
    private readonly DataGridView _grid;
    private readonly NumericUpDown _speedAtZero;
    private readonly NumericUpDown _decrement;
    private readonly CheckBox _sendToClient;

    public TFrmInterval(IntervalActionMode mode, IIntervalSettingsHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _editor = new SpeedIntervalEditor(mode, host);
        Text = _editor.Info.Caption;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(238, 576);
        Font = new Font("Tahoma", 8.25f, FontStyle.Regular, GraphicsUnit.Point);

        var setting = new GroupBox { Text = "间隔设置", Location = new Point(0, 0), Size = new Size(238, 484) };
        _grid = new DataGridView
        {
            Location = new Point(7, 20),
            Size = new Size(210, 458),
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            ColumnHeadersVisible = false,
            ScrollBars = ScrollBars.Vertical,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            BorderStyle = BorderStyle.FixedSingle
        };
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Width = 100, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Width = 100, SortMode = DataGridViewColumnSortMode.NotSortable });
        _grid.Rows.Add(_editor.Info.SpeedColumnCaption, _editor.Info.IntervalColumnCaption);
        _grid.Rows[0].ReadOnly = true;
        foreach (var row in _editor.CreateRows())
            _grid.Rows.Add(row.SpeedLabel, row.Interval.ToString(CultureInfo.InvariantCulture));
        for (int i = 0; i < _grid.Rows.Count; i++) _grid.Rows[i].Height = 18;
        setting.Controls.Add(_grid);

        var zero = new Button { Text = "0", Location = new Point(220, 241), Size = new Size(14, 21), TabStop = false };
        zero.Click += (_, _) => SelectZeroRow();
        setting.Controls.Add(zero);

        var bottom = new Panel { Location = new Point(0, 484), Size = new Size(238, 92) };
        var batch = new GroupBox { Text = "批量设置间隔", Location = new Point(0, 0), Size = new Size(238, 65) };
        batch.Controls.Add(new Label { Text = "当速度=0时的时间间隔：", Location = new Point(8, 16), Size = new Size(122, 16) });
        batch.Controls.Add(new Label { Text = "速度每+1时减少：", Location = new Point(8, 40), Size = new Size(122, 16) });
        _speedAtZero = new NumericUpDown { Location = new Point(128, 12), Size = new Size(104, 22), Minimum = 0, Maximum = int.MaxValue, DecimalPlaces = 0 };
        _decrement = new NumericUpDown { Location = new Point(128, 36), Size = new Size(60, 22), Minimum = int.MinValue, Maximum = int.MaxValue, DecimalPlaces = 0 };
        batch.Controls.Add(_speedAtZero);
        batch.Controls.Add(_decrement);
        var all = new Button { Text = "设置", Location = new Point(190, 36), Size = new Size(41, 22) };
        all.Click += (_, _) => ApplyBatch();
        batch.Controls.Add(all);
        bottom.Controls.Add(batch);

        _sendToClient = new CheckBox
        {
            Text = "同步间隔设置到客户端",
            Location = new Point(0, 71),
            Size = new Size(153, 17),
            Visible = _editor.Info.ShowClientSync,
            Checked = _editor.SendToClient
        };
        _sendToClient.CheckedChanged += (_, _) => _editor.SendToClient = _sendToClient.Checked;
        bottom.Controls.Add(_sendToClient);
        var ok = new Button { Text = "确定", Location = new Point(162, 67), Size = new Size(75, 25) };
        ok.Click += (_, _) => AcceptChanges();
        bottom.Controls.Add(ok);

        Controls.Add(setting);
        Controls.Add(bottom);
        Shown += (_, _) => SelectZeroRow();
    }

    public static bool ShowFrmInterval(IntervalActionMode mode, IIntervalSettingsHost host, IWin32Window? owner = null)
    {
        if (!SpeedIntervalEditor.TryGetModeInfo(mode, out _)) return false;
        using var form = new TFrmInterval(mode, host);
        return form.ShowDialog(owner) == DialogResult.OK;
    }

    private void ApplyBatch()
    {
        if (!SpeedIntervalEditor.TryCreateBatch(decimal.ToInt32(_speedAtZero.Value),
                decimal.ToInt32(_decrement.Value), out int[] generated))
        {
            _host.ShowError(SpeedIntervalEditor.InvalidIntervalMessage);
            _speedAtZero.Focus();
            return;
        }
        for (int i = 0; i < generated.Length; i++)
            _grid.Rows[i + 1].Cells[1].Value = generated[i].ToString(CultureInfo.InvariantCulture);
    }

    private void AcceptChanges()
    {
        _grid.EndEdit();
        string?[] values = new string?[SpeedIntervalEditor.IntervalCount];
        for (int i = 0; i < values.Length; i++)
            values[i] = Convert.ToString(_grid.Rows[i + 1].Cells[1].Value, CultureInfo.InvariantCulture);
        if (!_editor.TryApply(values, out int invalidIndex))
        {
            _grid.CurrentCell = _grid.Rows[invalidIndex + 1].Cells[1];
            _grid.Focus();
            return;
        }
        DialogResult = DialogResult.OK;
    }

    private void SelectZeroRow()
    {
        _grid.CurrentCell = _grid.Rows[SpeedIntervalEditor.HalfIntervalCount + 1].Cells[1];
        _grid.Focus();
    }
}
