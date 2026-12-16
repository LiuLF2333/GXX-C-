using System.Drawing;
using System.ComponentModel;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Values returned by the Delphi ShowFrmCombatPowerAddVar modal dialog.</summary>
public sealed record CombatPowerAddVarSelection(string VariableName, bool IsBatch, int StartIndex, int Count)
{
    public static bool IsSupportedVariableName(string? variableName)
    {
        string name = Wave8_037_CombatPowerVariableNamePolicy.TrimSysUtils(variableName);
        if (name.Length == 0) return false;

        char first = char.ToUpperInvariant(name[0]);
        // The legacy N$ special case is unreachable because N is already accepted above.
        return first is 'D' or 'M' or 'N' or 'U' or 'J';
    }

    public bool IsValid(out string error)
    {
        string variableName = Wave8_037_CombatPowerVariableNamePolicy.TrimSysUtils(VariableName);
        if (variableName.Length == 0)
        {
            error = "变量名不能为空";
            return false;
        }
        if (!IsSupportedVariableName(variableName))
        {
            error = "不支持的变量";
            return false;
        }
        if (Count is < 1 or > 600)
        {
            error = "变量下标或数量超出范围";
            return false;
        }
        error = string.Empty;
        return true;
    }
}

/// <summary>
/// Host boundary for the VirtualTree/configuration globals used by the original
/// btnAddVarClick handler. The adapter should compare names using the same
/// case-sensitivity policy as SearchVarNode.
/// </summary>
public interface ICombatPowerVariableHost
{
    bool ContainsVariable(string variableName);
    void AddVariable(string variableName);
    void FocusVariable(string variableName);
    void ConfigurationChanged(bool isDefinitionChange);
}

public static class CombatPowerAddVarRules
{
    /// <summary>
    /// Applies the exact add behavior from TFrmCombatPowerSetting.btnAddVarClick:
    /// single add reuses/focuses an existing variable; batch add fills only
    /// missing names in the inclusive StartIndex..StartIndex+Count-1 range;
    /// a successful dialog application marks configuration changed once.
    /// </summary>
    public static void Apply(CombatPowerAddVarSelection selection, ICombatPowerVariableHost host)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(host);
        if (!selection.IsValid(out string error)) throw new ArgumentException(error, nameof(selection));

        string baseName = Wave8_037_CombatPowerVariableNamePolicy.TrimSysUtils(selection.VariableName);
        if (!selection.IsBatch)
        {
            if (host.ContainsVariable(baseName)) host.FocusVariable(baseName);
            else host.AddVariable(baseName);
        }
        else
        {
            int endIndex = unchecked(selection.StartIndex + selection.Count - 1);
            for (long index = selection.StartIndex; index <= endIndex; index++)
            {
                string variableName = baseName + ((int)index).ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (!host.ContainsVariable(variableName)) host.AddVariable(variableName);
            }
        }

        host.ConfigurationChanged(false);
    }
}

/// <summary>WinForms port of TFrmCombatPowerAddVar.</summary>
public sealed class FrmCombatPowerAddVar : Form
{
    private readonly ComboBox _variableName = new();
    private readonly CheckBox _batch = new();
    private readonly NumericUpDown _startIndex = new();
    private readonly NumericUpDown _count = new();
    private readonly Button _ok = new();

    public FrmCombatPowerAddVar()
    {
        Text = "添加变量";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(293, 154);
        Font = new Font("Tahoma", 8.25f, FontStyle.Regular, GraphicsUnit.Point);

        var group = new GroupBox { Text = "变量设置", Location = new Point(9, 8), Size = new Size(276, 104) };
        Controls.Add(group);
        group.Controls.Add(new Label { Text = "变量名：", Location = new Point(24, 24), AutoSize = true });
        group.Controls.Add(new Label { Text = "下标开始：", Location = new Point(12, 49), AutoSize = true });
        group.Controls.Add(new Label { Text = "变量数量：", Location = new Point(12, 76), AutoSize = true });

        _variableName.Location = new Point(72, 19);
        _variableName.Size = new Size(108, 22);
        _variableName.DropDownStyle = ComboBoxStyle.DropDown;
        _variableName.Items.AddRange(new object[] { "D", "M", "N", "U", "J", "N$" });
        group.Controls.Add(_variableName);

        _startIndex.Location = new Point(72, 45);
        _startIndex.Size = new Size(108, 22);
        // SpinEditEx treats equal MinValue/MaxValue (both zero in the DFM) as unbounded.
        _startIndex.Minimum = int.MinValue;
        _startIndex.Maximum = int.MaxValue;
        _startIndex.Value = 0;
        group.Controls.Add(_startIndex);

        _count.Location = new Point(72, 72);
        _count.Size = new Size(108, 22);
        _count.Minimum = 1;
        _count.Maximum = 600;
        _count.Value = 1;
        group.Controls.Add(_count);

        _batch.Text = "批量添加";
        _batch.Location = new Point(196, 22);
        _batch.AutoSize = true;
        _batch.Checked = true;
        _batch.CheckedChanged += (_, _) => UpdateBatchControls();
        group.Controls.Add(_batch);

        _ok.Text = "确定";
        _ok.Location = new Point(210, 120);
        _ok.Size = new Size(75, 25);
        _ok.Click += ConfirmSelection;
        Controls.Add(_ok);
        AcceptButton = _ok;
        UpdateBatchControls();
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string VariableName { get => _variableName.Text; set => _variableName.Text = value; }
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsBatch { get => _batch.Checked; set { _batch.Checked = value; UpdateBatchControls(); } }
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int StartIndex { get => Decimal.ToInt32(_startIndex.Value); set => _startIndex.Value = value; }
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Count { get => Decimal.ToInt32(_count.Value); set => _count.Value = Math.Clamp(value, 1, 600); }

    public CombatPowerAddVarSelection GetSelection() =>
        new(Wave8_037_CombatPowerVariableNamePolicy.TrimSysUtils(VariableName), IsBatch, StartIndex, Count);

    /// <summary>Runs the modal dialog and returns values only after successful validation.</summary>
    public static bool ShowFrmCombatPowerAddVar(
        IWin32Window? owner,
        out CombatPowerAddVarSelection? selection,
        string variableName = "",
        bool isBatch = true,
        int startIndex = 0,
        int count = 1)
    {
        using var dialog = new FrmCombatPowerAddVar
        {
            VariableName = variableName,
            IsBatch = isBatch,
            StartIndex = startIndex,
            Count = count
        };
        if (dialog.ShowDialog(owner) == DialogResult.OK)
        {
            selection = dialog.GetSelection();
            return true;
        }
        selection = null;
        return false;
    }

    private void UpdateBatchControls()
    {
        _startIndex.Enabled = _batch.Checked;
        _count.Enabled = _batch.Checked;
    }

    private void ConfirmSelection(object? sender, EventArgs e)
    {
        var selection = GetSelection();
        if (!selection.IsValid(out string error))
        {
            MessageBox.Show(this, error, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _variableName.Focus();
            return;
        }
        DialogResult = DialogResult.OK;
        Close();
    }
}
