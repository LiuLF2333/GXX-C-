namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Host access to the fifth spin edit's value and the shared five-entry setting array.</summary>
public interface IHumManuallyCustomHit5Host
{
    int SeHumManuallyCustomHit5Value { get; }
    void SetHumManuallyCustomHit(int index, int value);
}

/// <summary>
/// Port of TFrmClientConfigDlg.seHumManuallyCustomHit5Change. Delphi ignores Sender and
/// directly copies seHumManuallyCustomHit5.Value into gHumManuallyCustomHits[4].
/// There is no validation, clamping, persistence, or other side effect in this handler.
/// </summary>
public static class TFrmClientConfigDlg_seHumManuallyCustomHit5Change
{
    public const int TargetArrayIndex = 4;

    public static void Handle(IHumManuallyCustomHit5Host host, object? sender = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _ = sender;
        host.SetHumManuallyCustomHit(TargetArrayIndex, host.SeHumManuallyCustomHit5Value);
    }
}
