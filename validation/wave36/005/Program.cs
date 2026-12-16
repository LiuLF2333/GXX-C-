using System.Drawing;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static IEnumerable<Control> Descendants(Control parent)
{
    foreach (Control child in parent.Controls)
    {
        yield return child;
        foreach (Control nested in Descendants(child)) yield return nested;
    }
}

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ViewLevel.pas"));
string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ViewLevel.dfm"));
Check(dfm.Contains("Font.Name = #23435#20307", StringComparison.Ordinal) &&
      dfm.Contains("Font.Height = -12", StringComparison.Ordinal),
    "the source form declares a 9-point Songti font");
Check(dfm.Contains("ColWidths = (", StringComparison.Ordinal) &&
      dfm.Contains("        50", StringComparison.Ordinal) &&
      dfm.Contains("        157", StringComparison.Ordinal) &&
      dfm.Contains("RowCount = 13", StringComparison.Ordinal) &&
      dfm.Contains("DefaultRowHeight = 18", StringComparison.Ordinal) &&
      dfm.Contains("goEditing", StringComparison.Ordinal),
    "the Delphi grid declares its two columns, thirteen rows, 18-pixel rows, and editable cells");
Check(pas.Contains("GridHumanInfo.Cells[0, 11] := '腕力'", StringComparison.Ordinal),
    "the Delphi grid's last populated data row is hand weight");

using var form = new ViewLevel(new FakeHost());
Check(form.Font.Name == "宋体" && Math.Abs(form.Font.SizeInPoints - 9f) < 0.1f,
    "the managed form inherits the Delphi Songti 9-point font");
Control[] controls = Descendants(form).ToArray();
RadioButton[] modeButtons = controls.OfType<RadioButton>()
    .Where(button => button.Text.Contains("等级属性", StringComparison.Ordinal)).ToArray();
Check(modeButtons.Length == 2 && modeButtons.All(button => button.Font.Bold && button.Font.Name == "宋体"),
    "the two DFM mode radios retain their explicit bold Songti font");
Check(modeButtons[0].Bounds == new Rectangle(23, 7, 154, 17) &&
      modeButtons[1].Bounds == new Rectangle(399, 7, 146, 17),
    "the two mode radios retain the DFM bounds");
ListBox[] levelLists = controls.OfType<ListBox>().ToArray();
Check(levelLists.Length == 2 && levelLists.All(list => list.ItemHeight == 12),
    "both 1000-level lists use the DFM's 12-pixel item height");

DataGridView grid = controls.OfType<DataGridView>().Single();
Check(grid.ColumnHeadersVisible && grid.RowHeadersVisible == false && grid.Columns.Count == 2,
    "the first fixed VCL row is represented by two visible DataGridView column headers");
Check(grid.Columns[0].HeaderText == "属性" && grid.Columns[1].HeaderText == "数值",
    "fixed grid titles match the Delphi cells");
Check(grid.Columns[0].Width == 50 && grid.Columns[1].Width == 157,
    "the grid column widths match the DFM");
Check(grid.RowCount == 12 && grid.Rows.Cast<DataGridViewRow>().All(row => row.Height == 18) && grid.ColumnHeadersHeight == 18,
    "the managed grid has the twelve DFM data rows and 18-pixel row heights");
Check(grid.Columns.Cast<DataGridViewColumn>().All(column => !column.ReadOnly) && !grid.ReadOnly,
    "goEditing allows editing the projected summary cells like the TStringGrid");

Console.WriteLine("ViewLevel grid, font, and list geometry checks passed.");

sealed class FakeHost : IViewLevelHost
{
    public BaseAbilityConfig Configuration { get; } = new();
    public string SelfFilePath => Path.GetTempPath();
    public string ConfigFileName => "unused.ini";
    public ILevelPreviewActor CreatePlayer() => throw new InvalidOperationException("This UI geometry test does not open the form.");
    public ILevelPreviewActor CreateHero() => throw new InvalidOperationException("This UI geometry test does not open the form.");
    public bool ConfirmInitializeCustomLevels(IWin32Window owner) => false;
}
