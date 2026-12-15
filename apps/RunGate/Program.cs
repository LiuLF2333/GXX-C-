using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.RunGate.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 1 && string.Equals(args[0], "--self-test-m2-link", StringComparison.Ordinal))
        {
            try { return RunGateM2LinkSmoke.RunAsync().GetAwaiter().GetResult() ? 0 : 1; }
            catch (Exception ex)
            {
                try { Console.Error.WriteLine(ex); } catch { }
                return 1;
            }
        }

        return RunGateApplication.Run(args, Environment.GetEnvironmentVariable,
            new WinFormsRunGateApplicationLifetime(),
            configPath => new RunGateM2LinkForm(configPath), ShowError);
    }

    private static void ShowError(string message)
    {
        try { Console.Error.WriteLine(message); } catch { }
        if (!Environment.UserInteractive) return;
        try { MessageBox.Show(message, "RunGate", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        catch { }
    }
}
