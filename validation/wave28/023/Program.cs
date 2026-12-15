using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;

Application.SetHighDpiMode(HighDpiMode.SystemAware);
using var form = new TFrmHumanExport(new EmptyDatabase(), new NoOpHost());

Check(form.ClientSize.Width == 299 && form.ClientSize.Height == 161, "dialog client size follows DFM");
Check(form.LimitCountEditor.Value == 100 && form.MinimumLevelEditor.Value == 20, "spin edit defaults follow DFM");
Check(form.LimitCountEditor.Minimum == int.MinValue && form.LimitCountEditor.Maximum == int.MaxValue, "Delphi TSpinEdit uses its default integer range");
Check(form.AllMobileOption.Location == new System.Drawing.Point(8, 21), "all-mobile option position follows DFM");
Check(form.AllMobileOption.Size == new System.Drawing.Size(113, 17), "all-mobile option size follows DFM");
Check(form.BoundMobileOption.Location == new System.Drawing.Point(8, 42), "bound-mobile option position follows DFM");
Check(form.BoundMobileOption.Size == new System.Drawing.Size(137, 17), "bound-mobile option size follows DFM");
Check(form.BoundMobileOption.Checked && !form.AllMobileOption.Checked, "bound-mobile option is selected by default");
Console.WriteLine("HumanExport DFM layout checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class EmptyDatabase : IHumanExportDataSource
{
    public IReadOnlyList<HumanExportRole> SearchByLevel(int limitCount, int minimumLevel) => Array.Empty<HumanExportRole>();
    public IReadOnlyList<string> GetMobileNumbers(bool onlyBoundMobile) => Array.Empty<string>();
}

sealed class NoOpHost : IHumanExportHost
{
    public string? SelectSaveFile(HumanExportSaveDialogOptions options) => null;
    public void SaveLines(string path, IReadOnlyList<string> lines) { }
    public void ShowMessage(string message, string caption, HumanExportMessageKind kind) { }
    public DialogResult ShowModal(Form form) => DialogResult.Cancel;
}
