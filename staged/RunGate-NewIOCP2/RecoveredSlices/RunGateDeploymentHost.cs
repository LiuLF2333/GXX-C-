using System.Reflection;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

/// <summary>
/// Deployment contract for RunGate's application-specific main form and its
/// IOCP/manager/download-worker services. The staged migration deliberately
/// does not manufacture those live services from policy-only slices.
/// Implementations need a public parameterless constructor and own their
/// deployment configuration. They must reject missing services/dependencies
/// from that constructor or CreateMainForm rather than return a partial gateway.
/// The executable disposes the main form before disposing the host.
/// </summary>
public interface IRunGateDeploymentHost : IDisposable
{
    Form CreateMainForm();
}

/// <summary>Loads an explicit deployment host selected by the executable arguments/environment.</summary>
public static class RunGateDeploymentHostLoader
{
    public static bool TryLoad(
        string? assemblyPath,
        string? typeName,
        out IRunGateDeploymentHost? host,
        out string error)
    {
        host = null;
        if (string.IsNullOrWhiteSpace(assemblyPath) || string.IsNullOrWhiteSpace(typeName))
        {
            error = "RunGate application services are not configured. Supply --host-assembly <path> and --host-type <type> (or GAMEOFGEE_RUNGATE_HOST_ASSEMBLY and GAMEOFGEE_RUNGATE_HOST_TYPE). The main dashboard, IOCP manager, DB sockets, and download worker must be provided by the deployment host.";
            return false;
        }

        string fullPath;
        try { fullPath = Path.GetFullPath(assemblyPath); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            error = $"The RunGate deployment-host assembly path is invalid: {ex.Message}";
            return false;
        }

        if (!File.Exists(fullPath))
        {
            error = $"The RunGate deployment-host assembly was not found: {fullPath}";
            return false;
        }

        try
        {
            Assembly assembly = Assembly.LoadFrom(fullPath);
            Type? type = assembly.GetType(typeName, throwOnError: false, ignoreCase: false);
            if (type is null)
            {
                error = $"The deployment-host type '{typeName}' was not found in '{fullPath}'.";
                return false;
            }
            if (type.IsAbstract || type.IsInterface || !typeof(IRunGateDeploymentHost).IsAssignableFrom(type))
            {
                error = $"The deployment-host type '{typeName}' must be a concrete IRunGateDeploymentHost implementation.";
                return false;
            }
            if (type.GetConstructor(Type.EmptyTypes) is null)
            {
                error = $"The deployment-host type '{typeName}' must expose a public parameterless constructor.";
                return false;
            }

            host = (IRunGateDeploymentHost?)Activator.CreateInstance(type);
            if (host is null)
            {
                error = $"The deployment-host type '{typeName}' could not be created.";
                return false;
            }

            error = string.Empty;
            return true;
        }
        catch (Exception ex)
        {
            error = $"Could not load RunGate deployment host '{typeName}': {ex.GetBaseException().Message}";
            return false;
        }
    }
}
