using GameOfGeeM2.CSharp.MircroServer;
using System.Windows.Forms;

internal sealed class FakeFileListHost : IFileListHost
{
    public IReadOnlyList<SharedResourceFile> Files { get; } = new[]
    {
        new SharedResourceFile("C:\\Assets\\hero.wzl", 1),
        new SharedResourceFile("C:\\Assets\\town.map", 3),
        new SharedResourceFile("C:\\Audio\\theme.wav", 2),
        new SharedResourceFile("C:\\Other\\notes.txt", 4),
        new SharedResourceFile("C:\\Ignore\\skip.bin", 0)
    };
    public IReadOnlyList<PakPasswordRow> PakRows { get; } = new[]
    {
        new PakPasswordRow("D:\\Pak\\B.pak", "cipher2", "plain2", true),
        new PakPasswordRow("D:\\Pak\\A.pak", "cipher1", "", false),
        new PakPasswordRow("D:\\Assets\\C.pak", "cipher3", "plain3", true)
    };
    public IReadOnlyList<SharedResourceFile> GetSharedFiles() => Files;
    public IReadOnlyList<PakPasswordRow> GetPakPasswordRows() => PakRows;
    public PakPasswordImportResult ImportPakPasswords(string fileName, IReadOnlyList<PakPasswordRow> currentRows) =>
        new(false, currentRows);
    public void SavePakPasswords(IReadOnlyList<PakPasswordRow> rows) => SavedRows = rows.ToArray();
    public IReadOnlyList<PakPasswordRow>? SavedRows { get; private set; }
}

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Check(FileListRules.KindForCode(0) is null, "kind zero omitted");
        Check(FileListRules.KindForCode(1) == SharedResourceKind.Wzl, "kind one Wzl");
        Check(FileListRules.KindForCode(2) == SharedResourceKind.Wav, "kind two Wav");
        Check(FileListRules.KindForCode(3) == SharedResourceKind.Map, "kind three Map");
        Check(FileListRules.KindForCode(4) == SharedResourceKind.Other, "other kind fallback");

        Check(FileListRules.GenericFilterTarget(0) == SharedResourceKind.Wzl, "filter tag zero");
        Check(FileListRules.GenericFilterTarget(1) == SharedResourceKind.Map, "filter tag one");
        Check(FileListRules.GenericFilterTarget(2) == SharedResourceKind.Wav, "filter tag two legacy target");
        Check(FileListRules.GenericFilterTarget(3) == SharedResourceKind.Other, "filter tag three legacy target");
        Check(FileListRules.GenericFilterTarget(4) is null, "filter tag four legacy no-op");

        var host = new FakeFileListHost();
        using var form = new TFrmFileList(host);
        Check(form.ClientSize.Width == 724 && form.ClientSize.Height == 466, "DFM dimensions");
        Check(form.GetFileGrid(SharedResourceKind.Wzl).Rows.Count == 1, "Wzl list grouping");
        Check(form.GetFileGrid(SharedResourceKind.Map).Rows.Count == 1, "Map list grouping");
        Check(form.GetFileGrid(SharedResourceKind.Wav).Rows.Count == 1, "Wav list grouping");
        Check(form.GetFileGrid(SharedResourceKind.Other).Rows.Count == 1, "Other list grouping");
        Check(form.SavePakButton.Visible == false && form.LoadPakPasswordsButton.Visible == false, "initial page is Wzl");
        Check(form.PakGrid.Rows.Count == 3, "Pak password rows");
        Check((string?)form.PakGrid.Rows[0].Cells[1].Value == "D:\\Assets\\C.pak",
            $"Pak filename initial sort: {(string?)form.PakGrid.Rows[0].Cells[1].Value}");
        DataGridViewRow invalidPasswordRow = form.PakGrid.Rows.Cast<DataGridViewRow>()
            .Single(row => (string?)row.Cells[1].Value == "D:\\Pak\\A.pak");
        Check(invalidPasswordRow.DefaultCellStyle.ForeColor == System.Drawing.Color.Red, "invalid password red row");

        form.GetFilterBox(SharedResourceKind.Wzl).Text = "hero";
        Check(form.GetFileGrid(SharedResourceKind.Wzl).Rows.Count == 1, "case-insensitive Wzl path filter");
        DataGridView wzlGrid = form.GetFileGrid(SharedResourceKind.Wzl);
        wzlGrid.CurrentCell = wzlGrid.Rows[0].Cells[1];
        wzlGrid.Rows[0].Selected = true;
        form.GetFilterBox(SharedResourceKind.Wzl).Text = "missing";
        Check(wzlGrid.Rows.Count == 0, "generic filter hides nonmatching row");
        form.GetFilterBox(SharedResourceKind.Wzl).Text = "hero";
        Check(wzlGrid.Rows.Count == 1 && wzlGrid.Rows[0].Selected && wzlGrid.CurrentCell?.ColumnIndex == 1,
            "generic filter restores selection and current column");
        form.GetFileNameOnlyCheckBox(SharedResourceKind.Wzl).Checked = false;
        form.GetFilterBox(SharedResourceKind.Wzl).Text = "assets";
        Check(wzlGrid.Rows.Count == 1 && wzlGrid.Rows[0].Selected, "full path filter retains selected source row");

        form.GetFilterBox(SharedResourceKind.Map).Text = "theme";
        Check(form.GetFileGrid(SharedResourceKind.Map).Rows.Count == 1, "legacy DFM Map tag routes to Wav tree");
        form.GetFilterBox(SharedResourceKind.Other).Text = "notes";
        Check(form.GetFileGrid(SharedResourceKind.Other).Rows.Count == 1, "legacy Other filter tag is a no-op");

        form.PakFilter.Text = "assets";
        Check(form.PakGrid.Rows.Count == 0, "Pak filename-only filter excludes directories");
        form.PakFileNameOnly.Checked = false;
        form.PakFilter.Clear();
        form.PakFilter.Text = "assets";
        Check(form.PakGrid.Rows.Count == 1 && (string?)form.PakGrid.Rows[0].Cells[1].Value == "D:\\Assets\\C.pak",
            $"Pak full path filter: count={form.PakGrid.Rows.Count}, files={string.Join(",", form.PakGrid.Rows.Cast<DataGridViewRow>().Select(r => r.Cells[1].Value))}");
        DataGridViewRow selectedPakRow = form.PakGrid.Rows[0];
        form.PakGrid.CurrentCell = selectedPakRow.Cells[3];
        selectedPakRow.Selected = true;
        form.PakFilter.Text = "B.pak";
        Check(form.PakGrid.Rows.Count == 1 && (string?)form.PakGrid.Rows[0].Cells[1].Value == "D:\\Pak\\B.pak",
            "Pak filter temporarily hides selected node");
        form.PakFilter.Text = "assets";
        Check(form.PakGrid.Rows.Count == 1 && form.PakGrid.Rows[0].Selected && form.PakGrid.CurrentCell?.ColumnIndex == 3,
            "Pak filter restores selection and current column");

        form.Pages.SelectedTab = form.Pages.TabPages.Cast<TabPage>().Single(page => page.Name == "tsPak");
        form.PakGrid.CurrentCell = form.PakGrid.Rows[0].Cells[3];
        form.PakGrid.Rows[0].Selected = true;
        form.PakGrid.Rows[0].Cells[3].Value = "updated plaintext";
        form.PakGrid.EndEdit();
        form.SavePakChanges();
        Check(host.SavedRows?.Single(row => row.FileName == "D:\\Assets\\C.pak").PlainPassword == "updated plaintext",
            $"save persists edited Pak password; rows={string.Join(";", host.SavedRows?.Select(row => $"{row.FileName}:{row.PlainPassword}") ?? Array.Empty<string>())}");
        Check(form.PakFilter.Text == "assets" && form.PakGrid.Rows.Count == 1 &&
              form.PakGrid.Rows[0].Selected && form.PakGrid.CurrentCell?.ColumnIndex == 3,
            "save preserves Pak filter, selection, and current column");
        Check(!form.SavePakButton.Enabled, "successful save disables save button");

        form.ApplyPakHeaderClick(2, MouseButtons.Left, Keys.Shift);
        Check(form.PakSortColumn == 2 && !form.PakSortDescending, "Shift click non-name column sets ascending sort state");
        form.ApplyPakHeaderClick(2, MouseButtons.Left, Keys.Shift);
        Check(form.PakSortColumn == 2 && form.PakSortDescending, "repeat Shift click non-name column toggles direction");
        form.ApplyPakHeaderClick(1, MouseButtons.Left, Keys.Shift);
        Check(form.PakSortColumn == 1 && !form.PakSortDescending, "changing Shift-sorted column resets ascending direction");
        form.ApplyPakHeaderClick(1, MouseButtons.Left, Keys.Shift);
        Check(form.PakSortDescending, "repeat Shift click name column toggles descending");
        form.ApplyPakHeaderClick(1, MouseButtons.Left, Keys.None);
        Check(form.PakSortColumn == -1 && form.PakSortDescending, "unmodified click clears sort column but retains direction");
        form.PakFilter.Clear();
        Check(form.PakGrid.Rows.Count == 3, "clearing filter restores hidden Pak rows");
        Check(FileListRules.MatchesPakIncrementalSearch("D:\\Assets\\Hero.PAK", "hero"), "Pak extensionless search");
        Check(!FileListRules.MatchesPakIncrementalSearch("D:\\Assets\\Hero.PAK", ".pak"), "Pak incremental search omits extension");

        Console.WriteLine("wave3_017 checks passed");
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
    }
}
