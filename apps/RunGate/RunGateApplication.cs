using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.RunGate.App;

/// <summary>Executable startup routing; the default remains the bounded M2 control-link window.</summary>
internal static class RunGateApplication
{
    internal const string HostAssemblyEnvironmentVariable = "GAMEOFGEE_RUNGATE_HOST_ASSEMBLY";
    internal const string HostTypeEnvironmentVariable = "GAMEOFGEE_RUNGATE_HOST_TYPE";
    internal const string Usage = "Usage: RunGate.App.exe [--m2-link] [--config <Config.ini>]\n" +
        "   or: RunGate.App.exe --host-assembly <path> --host-type <type>\n" +
        "   or: RunGate.App.exe --self-test-m2-link\n" +
        "Host assembly/type may also be selected with GAMEOFGEE_RUNGATE_HOST_ASSEMBLY and GAMEOFGEE_RUNGATE_HOST_TYPE. " +
        "--m2-link ignores these variables. --config applies only to the M2 control-link window.";

    internal static int Run(string[] args, Func<string, string?> readEnvironment,
        IRunGateApplicationLifetime lifetime, Func<string, Form> createControlLinkForm,
        Action<string> reportError)
    {
        if (!TryParse(args, readEnvironment, out var options, out string error))
        {
            reportError(error + Environment.NewLine + Usage);
            return 2;
        }

        IRunGateDeploymentHost? host = null;
        try
        {
            try
            {
                // The lifetime initializes WinForms before constructing an external
                // host, which may create controls in its constructor. The composition
                // owns the returned form; the host outlives that form and is disposed
                // after it on normal exit and every startup-failure path.
                return new RunGateStartupComposition(lifetime, () =>
                {
                    if (!options.UseDeploymentHost)
                        return createControlLinkForm(options.ConfigPath);
                    if (!RunGateDeploymentHostLoader.TryLoad(options.HostAssembly, options.HostType,
                        out host, out string loadError))
                        throw new InvalidOperationException(loadError);
                    return host!.CreateMainForm() ?? throw new InvalidOperationException(
                        "The RunGate deployment host returned no main form. Its IOCP manager, DB sockets, and download services must be supplied by the host.");
                }).Run();
            }
            finally { host?.Dispose(); }
        }
        catch (Exception ex)
        {
            reportError("RunGate startup failed: " + ex.GetBaseException().Message);
            return 1;
        }
    }

    private static bool TryParse(string[] args, Func<string, string?> readEnvironment,
        out LaunchOptions options, out string error)
    {
        options = new LaunchOptions(Path.Combine(AppContext.BaseDirectory, "Config.ini"), null, null);
        string? hostAssembly = null, hostType = null;
        bool forceControlLink = false, hasConfig = false;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < args.Length; index++)
        {
            string option = args[index];
            if (!seen.Add(option))
            {
                error = $"The RunGate option '{option}' was specified more than once.";
                return false;
            }
            if (option == "--m2-link")
            {
                forceControlLink = true;
                continue;
            }
            if (option is not ("--config" or "--host-assembly" or "--host-type"))
            {
                error = $"Unknown RunGate option '{option}'.";
                return false;
            }
            if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]) ||
                args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                error = $"The RunGate option '{option}' requires a value.";
                return false;
            }
            string value = args[++index];
            switch (option)
            {
                case "--config":
                    hasConfig = true;
                    try { options = options with { ConfigPath = Path.GetFullPath(value) }; }
                    catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
                    {
                        error = "The RunGate configuration path is invalid: " + ex.Message;
                        return false;
                    }
                    break;
                case "--host-assembly": hostAssembly = value; break;
                case "--host-type": hostType = value; break;
            }
        }

        if (forceControlLink)
        {
            if (hostAssembly is not null || hostType is not null)
            {
                error = "--m2-link cannot be combined with deployment-host options.";
                return false;
            }
        }
        else
        {
            hostAssembly ??= readEnvironment(HostAssemblyEnvironmentVariable);
            hostType ??= readEnvironment(HostTypeEnvironmentVariable);
            bool hasAssembly = !string.IsNullOrWhiteSpace(hostAssembly);
            bool hasType = !string.IsNullOrWhiteSpace(hostType);
            if (hasAssembly != hasType)
            {
                error = "A RunGate deployment host requires both an assembly path and a type name; no control-link fallback was started.";
                return false;
            }
            if (hasAssembly && hasConfig)
            {
                error = "--config is only supported by --m2-link. IRunGateDeploymentHost owns its deployment configuration and does not accept a configuration path.";
                return false;
            }
            if (hasAssembly) options = options with { HostAssembly = hostAssembly, HostType = hostType };
        }
        error = string.Empty;
        return true;
    }

    private sealed record LaunchOptions(string ConfigPath, string? HostAssembly, string? HostType)
    {
        internal bool UseDeploymentHost => HostAssembly is not null;
    }
}
