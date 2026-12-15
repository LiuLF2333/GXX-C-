namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>Deployment boundary for a runnable GameCenter application.</summary>
public interface IGameCenterMainHostProvider : IDisposable
{
    IGameCenterMainHost CreateHost(Action closeForm);
}
