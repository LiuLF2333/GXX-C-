using System.Drawing;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

ApplicationConfiguration.Initialize();

using var form = new TFrmHeroFDBViewer();
Check(form.ClientSize == new Size(918, 317), "form preserves the DFM client dimensions");
Check(form.Font.Name == "Microsoft Sans Serif" && Math.Abs(form.Font.SizeInPoints - 8.25f) < 0.01f,
    "form preserves the DFM font family and size");

CheckGrid("human", form.HumanGrid, 15, [64, 69, 64, 64, 64, 64, 64, 64, 64, 64, 71, 98], 0, 5);

int[][] expectedUserItemWidths = [[80, 80, 80, 80, 80], [80, 80, 80, 80, 80], [80, 80, 80, 80, 80]];
int[][] expectedBagWidths = [[48, 88, 63, 125, 124], [48, 88, 63, 125, 124], [48, 88, 63, 125, 124]];
int[][] expectedMagicWidths = [[117, 75, 123, 119, 108], [117, 75, 123, 119], [117, 75, 123, 119]];
for (int job = 0; job < 3; job++)
{
    CheckGrid($"job {job} equipment", form.GetUserItemGrid(job), job == 0 ? 16 : 14,
        expectedUserItemWidths[job], 1, 20);
    CheckGrid($"job {job} bag", form.GetBagItemGrid(job), 63, expectedBagWidths[job], 0, 20);
    CheckGrid($"job {job} skills", form.GetUseMagicGrid(job), 27, expectedMagicWidths[job], 0, 20);
}
CheckGrid("successive skills", form.UseSuccessiveMagicGrid, 27, [117, 75, 123, 119], 0, 20);

Check(form.HumanGrid.Rows[1].Cells[0].Value?.ToString() == "索引号" &&
      form.GetUserItemGrid(0).Rows[0].Cells[4].Value?.ToString() == "物品名称" &&
      form.GetBagItemGrid(2).Rows[0].Cells[0].Value?.ToString() == "物品号" &&
      form.GetUseMagicGrid(1).Rows[0].Cells[3].Value?.ToString() == "技能名称" &&
      form.UseSuccessiveMagicGrid.Rows[0].Cells[3].Value?.ToString() == "技能名称",
    "grid headers fit within the DFM-declared dimensions");

Console.WriteLine("ViewHeroRcd DFM layout checks passed.");

static void CheckGrid(string name, DataGridView grid, int expectedRows, int[] expectedWidths, int fixedColumns, int firstRowHeight)
{
    Check(grid.RowCount == expectedRows, $"{name} row count is {expectedRows}");
    Check(grid.ColumnCount == expectedWidths.Length, $"{name} column count is {expectedWidths.Length}");
    Check(grid.Rows[0].Frozen, $"{name} has one frozen header row");
    Check(grid.Rows[0].Height == firstRowHeight, $"{name} first row height is {firstRowHeight}");
    Check(grid.Rows[0].DefaultCellStyle.BackColor == SystemColors.Control,
        $"{name} fixed row uses the DFM fixed-cell color");

    for (int row = 1; row < grid.RowCount; row++)
        Check(grid.Rows[row].Height == 20, $"{name} row {row} height is 20");

    for (int column = 0; column < expectedWidths.Length; column++)
    {
        Check(grid.Columns[column].Width == expectedWidths[column], $"{name} column {column} width is {expectedWidths[column]}");
        Check(grid.Columns[column].Frozen == (column < fixedColumns),
            $"{name} column {column} fixed-column state matches the DFM");
        if (column < fixedColumns)
            Check(grid.Columns[column].DefaultCellStyle.BackColor == SystemColors.Control,
                $"{name} fixed column {column} uses the DFM fixed-cell color");
    }
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}
