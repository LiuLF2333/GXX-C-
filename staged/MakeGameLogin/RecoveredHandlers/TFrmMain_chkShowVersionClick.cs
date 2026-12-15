namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Host access to Main's shared gResourcesChanged dirty flag.</summary>
public interface IShowVersionClickHost
{
    bool ResourcesChanged { get; set; }
}

/// <summary>
/// Recovered TFrmMain.chkShowVersionClick handler. The original body does not inspect the
/// checkbox value or write ShowVersion to Config.ini; every click sets the shared dirty flag.
/// </summary>
public sealed class TFrmMainChkShowVersionClick
{
    private readonly IShowVersionClickHost _host;

    public TFrmMainChkShowVersionClick(IShowVersionClickHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    /// <summary>Equivalent to the Delphi click handler; sender is intentionally ignored.</summary>
    public void ChkShowVersionClick(object? sender)
    {
        _ = sender;
        _host.ResourcesChanged = true;
    }
}
