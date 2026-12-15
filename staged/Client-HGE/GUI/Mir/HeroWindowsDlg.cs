namespace GameOfGeeM2.CSharp.ClientHge.GUI.Mir;

/// <summary>
/// Host boundary for the inherited TSerialWindows VCL lifecycle. The Delphi
/// HeroWindows unit adds no controls or handlers of its own.
/// </summary>
public interface IHeroWindowsHost
{
    byte ClientVersion { get; set; }
    void ConstructSerialWindows();
    void DestroySerialWindows();
}

/// <summary>
/// Port of THeroWindows. The inherited constructor runs first, then the client
/// version is changed to cvHero; destruction delegates to the inherited host.
/// </summary>
/// <remarks>
/// This is only the Hero specialization of the shared serial-window controller.
/// The substantial inherited TSerialWindows UI and event behavior is not part of
/// HeroWindowsDlg.pas and remains supplied by the client host.
/// </remarks>
public sealed class HeroWindowsDialog : IDisposable
{
    private readonly IHeroWindowsHost _host;
    private bool _disposed;

    public HeroWindowsDialog(IHeroWindowsHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _host.ConstructSerialWindows();
        // DxComponents.TClientVersion is a byte enum: cv176=0, cv185=1, cvHero=2.
        _host.ClientVersion = 2;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _host.DestroySerialWindows();
    }
}
