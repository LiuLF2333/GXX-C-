using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        var backend = new TestBackend();
        using var form = new FrmCombatPowerSetting(backend);
        form.Show();
        Application.DoEvents();
        DataGridView defaults = Field<DataGridView>(form, "_defaultGrid");
        DataGridView variables = Field<DataGridView>(form, "_variableGrid");
        CheckBox calculateDefaults = Field<CheckBox>(form, "_calcEnabled");
        CheckBox calculateVariables = Field<CheckBox>(form, "_varCalcEnabled");
        Button save = Field<Button>(form, "_save");
        Button recalculate = Field<Button>(form, "_recalc");

        Check(defaults.Rows.Count == Enum.GetValues<CombatPowerAttrib>().Length,
            "form loads one default row for every combat-power attribute");
        Check((string?)defaults.Rows[(int)CombatPowerAttrib.MaxHP].Cells[1].Value == "1000‰" &&
              (string?)defaults.Rows[(int)CombatPowerAttrib.MaxHP].Cells[2].Value == "1100‰",
            "form loads and formats per-job MaxHP defaults");
        Check((string?)defaults.Rows[(int)CombatPowerAttrib.AC1].Cells[1].Value == "1002",
            "form loads ordinary defaults without the permille suffix");
        Check(variables.Rows.Count == 1 && Convert.ToString(variables.Rows[0].Cells[1].Value) == "D0" &&
              Convert.ToString(variables.Rows[0].Cells[2].Value) == "1",
            "form loads the host variable list into its editable grid");
        Check(calculateDefaults.Checked && !calculateVariables.Checked && !save.Enabled,
            "form loads host switches and starts with no pending save");

        EditCell(defaults, (int)CombatPowerAttrib.AC1, 1, "777");
        EditCell(variables, 0, 1, "  M17  ");
        EditCell(variables, 0, 2, "9");
        Check(save.Enabled, "editing loaded values enables Save");
        Check(backend.SavedDefaults is null && backend.SavedVariables is null,
            "grid edits remain local until Save is clicked");

        save.PerformClick();
        Check(backend.SavedDefaults is { Count: > 0 } &&
              backend.SavedDefaults.Single(value => value.Attribute == CombatPowerAttrib.AC1).Warrior == 777,
            "Save writes edited defaults to the host while retaining the full setting set");
        Check(backend.SavedVariables is { Count: 1 } &&
              backend.SavedVariables[0] == new CombatPowerVariable("M17", 9, 2, 3, "seed"),
            "Save validates variables and writes their trimmed names and edited values to the host");
        Check(!save.Enabled, "successful save clears pending changes");

        Click(calculateDefaults);
        Click(calculateVariables);
        Click(recalculate);
        Check(backend.DefaultSwitchWrites.SequenceEqual([false]) &&
              backend.VariableSwitchWrites.SequenceEqual([true]),
            "switch clicks write their updated values immediately to the host");
        Check(backend.RecalculationLockTags.SequenceEqual([2911]),
            "recalculate click reaches the host with the production lock tag");

        form.Close();
        Console.WriteLine("CombatPowerSetting form and host-write checks passed.");
    }

    private static T Field<T>(object target, string name) where T : class =>
        (T)(typeof(FrmCombatPowerSetting).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target)
            ?? throw new InvalidOperationException($"Form field {name} was not found."));

    private static void EditCell(DataGridView grid, int row, int column, string value)
    {
        grid.CurrentCell = grid.Rows[row].Cells[column];
        Check(grid.BeginEdit(true), "grid cell enters edit mode");
        Check(grid.EditingControl is TextBox, "text cell exposes its production editing control");
        ((TextBox)grid.EditingControl!).Text = value;
        Check(grid.EndEdit(), "grid commits the edited cell");
        grid.CurrentCell = grid.Rows[row].Cells[column == grid.Columns.Count - 1 ? column - 1 : column + 1];
        Application.DoEvents();
    }

    private static void Click(Control control) =>
        typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(control, [EventArgs.Empty]);

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

internal sealed class TestBackend : ICombatPowerSettingsBackend
{
    public IReadOnlyList<CombatPowerDefaultSetting>? SavedDefaults { get; private set; }
    public IReadOnlyList<CombatPowerVariable>? SavedVariables { get; private set; }
    public List<bool> DefaultSwitchWrites { get; } = [];
    public List<bool> VariableSwitchWrites { get; } = [];
    public List<int> RecalculationLockTags { get; } = [];

    public int GetDefaultValue(int jobIndex, CombatPowerAttrib attribute) =>
        1000 + jobIndex * 100 + (int)attribute;

    public void SaveDefaultValues(IReadOnlyList<CombatPowerDefaultSetting> settings) => SavedDefaults = settings.ToArray();
    public IReadOnlyList<CombatPowerVariable> LoadVariables() => [new("D0", 1, 2, 3, "seed")];
    public void SaveVariables(IReadOnlyList<CombatPowerVariable> variables) => SavedVariables = variables.ToArray();
    public bool OpenCombatPowerCalc => true;
    public bool OpenCombatPowerVarCalc => false;
    public void WriteOpenCombatPowerCalc(bool value) => DefaultSwitchWrites.Add(value);
    public void WriteOpenCombatPowerVarCalc(bool value) => VariableSwitchWrites.Add(value);
    public void RecalculateAllHumanCombatPower(int lockTag) => RecalculationLockTags.Add(lockTag);
}
