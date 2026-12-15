namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>
/// Deployment entrypoint for the real LoginGate services. Implementations own
/// the configured IOCP, session registry, protocol callbacks, IPC, and logging;
/// the staged application never fabricates these services or their settings.
/// </summary>
public interface ILoginGateHostProvider
{
    ILoginGateHost CreateHost();
}
