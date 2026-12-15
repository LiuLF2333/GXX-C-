namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Host access to the fourth spin edit and shared manual-hit array.</summary>
public interface IHumManuallyCustomHit4Host
{
    int SeHumManuallyCustomHit4Value { get; }
    void SetHumManuallyCustomHit(int index, int value);
}

/// <summary>
/// Recovered Change handler from MakeGameLogin/ports/ClientConfigDlg/
/// TFrmClientConfigDlg.seHumManuallyCustomHit4Change.pas. It ignores Sender and
/// writes the spin edit's integer value directly to gHumManuallyCustomHits[3].
/// </summary>
public static class TFrmClientConfigDlg_seHumManuallyCustomHit4Change
{
    public static void Handle(IHumManuallyCustomHit4Host host, object? sender = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _ = sender;
        host.SetHumManuallyCustomHit(3, host.SeHumManuallyCustomHit4Value);
    }
}
