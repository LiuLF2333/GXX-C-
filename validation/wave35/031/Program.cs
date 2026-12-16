using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

var host = new FakeHost();
var controller = new ViewKernelInfoController(host);
KernelInfoDisplaySnapshot initial = controller.Initialize();
Check(initial.ThreadRows.Count == 5 && initial.ThreadRows.Skip(1).All(row => row.Count == 0),
    "the Delphi grid begins with its five default rows, four of them blank");

KernelInfoDisplaySnapshot display = controller.Refresh();
Check(display.ThreadRows[1][2] == "4294967295" && display.ThreadRows[1][3] == "4294967295",
    "high-bit THandle and DWORD values use unsigned decimal formatting");

string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ViewKernelInfo.dfm"));
Check(dfm.Contains("GridThread: TStringGrid", StringComparison.Ordinal) &&
      dfm.Contains("GridMemory: TStringGrid", StringComparison.Ordinal) &&
      !dfm.Contains("RowCount =", StringComparison.Ordinal),
    "the DFM leaves both TStringGrid row counts at their VCL defaults");

using var form = new ViewKernelInfoForm(host);
DataGridView[] grids = FindControls(form).OfType<DataGridView>().ToArray();
Check(grids.Length == 2 && grids.All(grid => grid.Rows[0].Frozen),
    "both WinForms grids preserve the fixed header row from Delphi TStringGrid");
Check(grids[0].RowCount == 5, "the initial thread grid preserves four blank data rows");

Console.WriteLine("ViewKernelInfo Delphi grid and handle boundaries passed.");

static IEnumerable<Control> FindControls(Control root)
{
    yield return root;
    foreach (Control child in root.Controls)
        foreach (Control descendant in FindControls(child))
            yield return descendant;
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException($"Failed: {message}");
}

sealed class FakeHost : IViewKernelInfoHost
{
    public void ResetConfiguredThreadMetrics() { }
    public KernelConfigurationSnapshot ReadConfiguration() => new(0, 0, 0, 0, 0, 0, 0, 0,
        [0, 0, 0, 0, 0, 0], [0, 0, 0, 0, 0, 0, 0, 0, 0, 0]);
    public IReadOnlyList<KernelThreadSnapshot> ReadThreads() =>
        [new("edge", uint.MaxValue, uint.MaxValue, 0, 0, 0, 0, 0)];
    public void SetThreadMaxCpuUsage(int index, int value) { }
}
