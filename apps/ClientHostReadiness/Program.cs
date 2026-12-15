using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.ClientHge.Engine;
using GameOfGeeM2.CSharp.ClientHge.Readiness;

namespace GameOfGeeM2.CSharp.ClientHge.App;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        ApplicationConfiguration.Initialize();
        var assemblies = new[] { Assembly.GetExecutingAssembly(), typeof(TActor).Assembly };
        var missing = ClientHostReadiness.FindMissingComponents(assemblies);
        string report = ClientHostReadiness.FormatReport(missing);
        MessageBox.Show(
            report,
            missing.Count == 0 ? "Client host readiness" : "Client host not ready",
            MessageBoxButtons.OK,
            missing.Count == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        return missing.Count == 0 ? 0 : 2;
    }
}
