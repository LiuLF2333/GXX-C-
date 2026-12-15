using System.Reflection;
using System.Runtime.Loader;
using GameOfGeeM2.CSharp.LoginSrv;

namespace GameOfGeeM2.CSharp.LoginSrv.App;

/// <summary>
/// Deployment-owned composition boundary. The provider supplies real configuration,
/// socket/MAS services, and database factories; the executable never invents credentials
/// or binds a fake login protocol implementation.
/// </summary>
public interface ILoginSrvApplicationHostProvider : IDisposable
{
    ILoginSrvMainHost CreateHost(ILoginSrvUiHost uiHost);
}

public sealed record LoginSrvApplicationBootstrap(ILoginSrvMainHost Host, IDisposable ProviderLifetime)
    : IDisposable
{
    public void Dispose() => ProviderLifetime.Dispose();
}

public static class LoginSrvApplicationBootstrapLoader
{
    public static LoginSrvApplicationBootstrap Load(string? assemblyPath, string? providerTypeName, ILoginSrvUiHost uiHost)
    {
        ArgumentNullException.ThrowIfNull(uiHost);
        if (string.IsNullOrWhiteSpace(assemblyPath) || string.IsNullOrWhiteSpace(providerTypeName))
            throw new InvalidOperationException(
                "LoginSrv cannot start without a deployment host. Pass --host-assembly <path> and " +
                "--host-type <type implementing ILoginSrvApplicationHostProvider>. The host must supply " +
                "Logsrv.ini configuration, MAS/socket services, and an account database provider.");

        string path = Path.GetFullPath(assemblyPath);
        if (!File.Exists(path)) throw new FileNotFoundException("LoginSrv host provider assembly was not found.", path);
        Assembly assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
        Type type = assembly.GetType(providerTypeName, throwOnError: true, ignoreCase: false)!;
        if (type.IsAbstract || type.IsInterface || type.GetConstructor(Type.EmptyTypes) is null)
            throw new InvalidOperationException("LoginSrv host provider must be a concrete type with a public parameterless constructor.");
        if (!typeof(ILoginSrvApplicationHostProvider).IsAssignableFrom(type))
            throw new InvalidOperationException($"{type.FullName} does not implement {nameof(ILoginSrvApplicationHostProvider)}.");

        var provider = (ILoginSrvApplicationHostProvider)Activator.CreateInstance(type)!;
        try
        {
            ILoginSrvMainHost host = provider.CreateHost(uiHost)
                ?? throw new InvalidOperationException("LoginSrv host provider returned a null host.");
            return new LoginSrvApplicationBootstrap(host, provider);
        }
        catch
        {
            provider.Dispose();
            throw;
        }
    }
}
