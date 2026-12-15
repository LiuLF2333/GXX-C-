namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Host access to the spin edit and the original gHumManuallyCustomHits global array.</summary>
public interface IHumManuallyCustomHit1Host
{
    int SeHumManuallyCustomHit1Value { get; }
    void SetHumManuallyCustomHit(int index, int value);
}

/// <summary>
/// Recovered Change handler from MakeGameLogin/ports/ClientConfigDlg/
/// TFrmClientConfigDlg.seHumManuallyCustomHit1Change.pas.
/// The Delphi handler ignores Sender and assigns the spin edit's integer Value to array slot zero.
/// </summary>
public static class TFrmClientConfigDlg_seHumManuallyCustomHit1Change
{
    public static void Handle(IHumManuallyCustomHit1Host host, object? sender = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _ = sender;
        host.SetHumManuallyCustomHit(0, host.SeHumManuallyCustomHit1Value);
    }
}
