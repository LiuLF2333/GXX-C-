namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>Deployment boundary for real SelGate config, session and transport services.</summary>
public interface ISelGateRuntimeProvider : IDisposable
{
    ISelGateRuntime CreateRuntime();
}
