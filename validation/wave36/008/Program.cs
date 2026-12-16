using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

ApplicationConfiguration.Initialize();
string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCombatPowerSetting.dfm"));
string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCombatPowerSetting.pas"));
Check(Count(dfm, "Header.PopupMenu = pmCopy") == 2,
    "Delphi attaches the copy popup to the two VirtualStringTree headers");
Check(pas.Contains("vstDefPower.Header.Columns.ClickIndex", StringComparison.Ordinal) &&
      pas.Contains("vstVarPower.Header.Columns.ClickIndex", StringComparison.Ordinal),
    "copy source selection is based on header column click state");

using var form = new FrmCombatPowerSetting(new FakeBackend());
DataGridView defaults = Field<DataGridView>(form, "_defaultGrid");
DataGridView variables = Field<DataGridView>(form, "_variableGrid");
ContextMenuStrip copyMenu = Field<ContextMenuStrip>(form, "_copyMenu");

Check(defaults.ContextMenuStrip is null && variables.ContextMenuStrip is null,
    "the copy menu is not inherited by the table data area");
for (int column = 0; column < defaults.Columns.Count; column++)
    Check(ReferenceEquals(defaults.Columns[column].HeaderCell.ContextMenuStrip, copyMenu) == (column is >= 1 and <= 3),
        $"default-grid copy menu is attached only to job-value header {column}");
for (int column = 0; column < variables.Columns.Count; column++)
    Check(ReferenceEquals(variables.Columns[column].HeaderCell.ContextMenuStrip, copyMenu) == (column is >= 2 and <= 4),
        $"variable-grid copy menu is attached only to job-value header {column}");
Check(defaults.Rows[0].Cells[1].ContextMenuStrip is null && variables.Rows[0].Cells[2].ContextMenuStrip is null,
    "ordinary value cells do not expose the Delphi header popup");

SetField(form, "_copySourceColumn", 1);
InvokeCellMouseDown(form, defaults, row: 0, column: 3);
Check(Field<int>(form, "_copySourceColumn") == 1,
    "right-clicking a data cell does not replace the header-selected copy source");
InvokeCellMouseDown(form, defaults, row: -1, column: 2);
Check(Field<int>(form, "_copySourceColumn") == 2,
    "right-clicking a job-value header selects its column as the copy source");

Console.WriteLine("CombatPowerSetting header-only copy menu checks passed.");

static int Count(string text, string value) =>
    text.Split(value, StringSplitOptions.None).Length - 1;

static T Field<T>(object target, string name)
{
    FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException($"Missing field {name}.");
    return (T)field.GetValue(target)!;
}

static void SetField<T>(object target, string name, T value)
{
    FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException($"Missing field {name}.");
    field.SetValue(target, value);
}

static void InvokeCellMouseDown(FrmCombatPowerSetting form, DataGridView grid, int row, int column)
{
    MethodInfo handler = typeof(FrmCombatPowerSetting).GetMethod("GridCellMouseDown", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("GridCellMouseDown was not found.");
    var mouse = new MouseEventArgs(MouseButtons.Right, 1, 4, 4, 0);
    var args = new DataGridViewCellMouseEventArgs(column, row, 4, 4, mouse);
    handler.Invoke(form, [grid, args]);
}

sealed class FakeBackend : ICombatPowerSettingsBackend
{
    public int GetDefaultValue(int jobIndex, CombatPowerAttrib attribute) => 0;
    public void SaveDefaultValues(IReadOnlyList<CombatPowerDefaultSetting> settings) { }
    public IReadOnlyList<CombatPowerVariable> LoadVariables() => [new("D0", 1, 0, 0, "")];
    public void SaveVariables(IReadOnlyList<CombatPowerVariable> variables) { }
    public bool OpenCombatPowerCalc => false;
    public bool OpenCombatPowerVarCalc => false;
    public void WriteOpenCombatPowerCalc(bool value) { }
    public void WriteOpenCombatPowerVarCalc(bool value) { }
    public void RecalculateAllHumanCombatPower(int lockTag) { }
}
