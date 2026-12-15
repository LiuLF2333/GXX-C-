using System.Reflection;
using GameOfGeeM2.CSharp.SelGate;

namespace GameOfGeeM2.CSharp.SelGate.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        ISelGateRuntimeProvider? externalProvider = null;
        SelGateStandaloneHost? standalone = null;
        try
        {
            ISelGateRuntime runtime;
            if (args.Length > 0 && string.Equals(args[0], "--host", StringComparison.Ordinal))
            {
                if (args.Length != 3 || string.IsNullOrWhiteSpace(args[1]) || string.IsNullOrWhiteSpace(args[2]))
                    throw new ArgumentException("Usage: GameOfGeeM2.SelGate.exe --host <provider-assembly> <provider-type>.");
                string path = Path.GetFullPath(args[1]);
                if (!File.Exists(path)) throw new FileNotFoundException("SelGate provider assembly was not found.", path);
                Assembly assembly = Assembly.LoadFrom(path);
                Type type = assembly.GetType(args[2], throwOnError: true, ignoreCase: false)!;
                if (!typeof(ISelGateRuntimeProvider).IsAssignableFrom(type) || type.IsAbstract)
                    throw new InvalidOperationException($"{type.FullName} must implement {nameof(ISelGateRuntimeProvider)}.");
                externalProvider = Activator.CreateInstance(type) as ISelGateRuntimeProvider
                    ?? throw new InvalidOperationException("Could not create SelGate runtime provider.");
                runtime = externalProvider.CreateRuntime()
                    ?? throw new InvalidOperationException("SelGate runtime provider returned no runtime.");
            }
            else
            {
                // No provider assembly is required for local testing. The built-in
                // host reads Config.ini from the working directory and starts the
                // migrated managed listener/upstream connection stack.
                standalone = new SelGateStandaloneHost(args);
                runtime = standalone.Runtime;
            }

            Application.Run(new TFrmMain(runtime));
            return 0;
        }
        catch (Exception ex)
        {
            string message = $"SelGate startup failed: {ex.GetBaseException().Message}";
            try { MessageBox.Show(message, "SelGate", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            catch { Console.Error.WriteLine(message); }
            return 1;
        }
        finally
        {
            standalone?.Dispose();
            externalProvider?.Dispose();
        }
    }
}
