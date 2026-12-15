using System.Reflection;
using GameOfGeeM2.CSharp.LoginGate;

namespace GameOfGeeM2.CSharp.LoginGate.App;

public static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (TryParseLocalArguments(args, out string localConfig, out string localError))
        {
            LocalLoginGateHost? localHost = null;
            try
            {
                localHost = new LocalLoginGateHost(localConfig);
                Application.SetHighDpiMode(HighDpiMode.SystemAware);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new AppMain(localHost));
                localHost = null; // AppMain owns and disposes the host after FormClosed.
                return 0;
            }
            catch (Exception ex)
            {
                try { localHost?.Dispose(); } catch { }
                ShowError($"LoginGate could not start: {ex.GetBaseException().Message}");
                return 1;
            }
        }
        if (localError.Length != 0)
        {
            ShowError(localError);
            return 2;
        }

        if (!TryParseProviderArguments(args, out string assemblyPath, out string providerTypeName, out string error))
        {
            ShowError(error);
            return 2;
        }

        ILoginGateHost? host = null;
        try
        {
            string fullAssemblyPath = Path.GetFullPath(assemblyPath);
            if (!File.Exists(fullAssemblyPath))
                throw new FileNotFoundException("LoginGate deployment host assembly was not found.", fullAssemblyPath);

            Assembly providerAssembly = Assembly.LoadFrom(fullAssemblyPath);
            Type providerType = providerAssembly.GetType(providerTypeName, throwOnError: true, ignoreCase: false)!;
            if (!typeof(ILoginGateHostProvider).IsAssignableFrom(providerType) || providerType.IsAbstract)
                throw new InvalidOperationException($"{providerTypeName} must implement {nameof(ILoginGateHostProvider)}.");

            if (Activator.CreateInstance(providerType) is not ILoginGateHostProvider provider)
                throw new InvalidOperationException($"Could not create LoginGate host provider {providerTypeName}.");

            host = provider.CreateHost() ?? throw new InvalidOperationException("LoginGate host provider returned no host.");
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new AppMain(host));
            host = null; // AppMain owns and disposes the host after FormClosed.
            return 0;
        }
        catch (Exception ex)
        {
            try { host?.Dispose(); } catch { }
            ShowError($"LoginGate could not start: {ex.GetBaseException().Message}");
            return 1;
        }
    }

    public static bool TryParseLocalArguments(string[] args, out string configPath, out string error)
    {
        configPath = @".\Config.ini";
        error = string.Empty;
        if (args.Length == 0 || !string.Equals(args[0], "--local", StringComparison.Ordinal))
            return false;

        for (int index = 1; index < args.Length; index++)
        {
            if (string.Equals(args[index], "--config", StringComparison.Ordinal) && index + 1 < args.Length &&
                !string.IsNullOrWhiteSpace(args[index + 1]))
            {
                configPath = args[++index];
                continue;
            }

            error = "Invalid local LoginGate arguments. Usage: GameOfGeeM2.LoginGate.exe --local [--config <Config.ini>].";
            return false;
        }

        configPath = Path.GetFullPath(configPath);
        return true;
    }

    public static bool TryParseProviderArguments(string[] args,
        out string assemblyPath, out string providerTypeName, out string error)
    {
        assemblyPath = string.Empty;
        providerTypeName = string.Empty;
        error = string.Empty;
        if (args.Length == 3 && string.Equals(args[0], "--host", StringComparison.Ordinal) &&
            !string.IsNullOrWhiteSpace(args[1]) && !string.IsNullOrWhiteSpace(args[2]))
        {
            assemblyPath = args[1];
            providerTypeName = args[2];
            return true;
        }

        error = "LoginGate requires a deployment host. Usage: GameOfGeeM2.LoginGate.exe --host <assembly-path> <provider-type>.";
        return false;
    }

    private static void ShowError(string message)
    {
        try { MessageBox.Show(message, "LoginGate", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        catch { /* Also allow launch diagnostics in non-interactive service sessions. */ }
    }
}
