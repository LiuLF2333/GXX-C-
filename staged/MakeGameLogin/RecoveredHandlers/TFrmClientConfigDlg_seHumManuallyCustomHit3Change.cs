namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Access to the Delphi spin edit's Value getter and shared hit-count array.</summary>
public interface IHumManuallyCustomHit3Host
{
    /// <summary>
    /// Value returned by TSpinEditEx.GetValue; the source getter parses its text
    /// with StrToIntDef(Text, 0), so malformed text is represented as zero here.
    /// </summary>
    int SeHumManuallyCustomHit3Value { get; }

    void SetHumManuallyCustomHit(int index, int value);
}

/// <summary>
/// Recovered Delphi Change handler. It ignores Sender and copies the spin edit's
/// Int32 Value directly to gHumManuallyCustomHits[2] without clamping or narrowing.
/// </summary>
public static class TFrmClientConfigDlg_seHumManuallyCustomHit3Change
{
    public static void Handle(IHumManuallyCustomHit3Host host, object? sender = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _ = sender;
        host.SetHumManuallyCustomHit(2, host.SeHumManuallyCustomHit3Value);
    }
}
