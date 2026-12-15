using GameOfGeeM2.CSharp.Launcher.RecoveredSlices;

namespace GameOfGeeM2.CSharp.Launcher.App;

internal static class Program
{
    [STAThread]
    private static int Main() => LauncherStartupComposition.CreateWindowsDefault().Run();
}
