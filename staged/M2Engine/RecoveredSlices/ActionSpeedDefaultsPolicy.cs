namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public readonly record struct ActionSpeedValues(
    int ActionInterval,
    int RunLongHitInterval,
    int RunHitInterval,
    int WalkHitInterval,
    int RunMagicInterval,
    bool ControlAction,
    bool ControlRunLongHit,
    bool ControlRunHit,
    bool ControlWalkHit,
    bool ControlRunMagic);

public interface IActionSpeedDefaultsHost
{
    bool ConfirmRestoreDefaults();
    bool Opened { get; set; }
    bool Modified { get; set; }
    ActionSpeedValues Values { get; set; }
    void RefreshControls();
}

/// <summary>Ports TfrmActionSpeed.ButtonDefaultClick, including confirmation and UI state order.</summary>
public static class ActionSpeedDefaultsPolicy
{
    public static bool RestoreDefaults(IActionSpeedDefaultsHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (!host.ConfirmRestoreDefaults())
            return false;

        host.Opened = false;
        host.Modified = true;
        host.Values = new ActionSpeedValues(400, 800, 800, 800, 900,
            true, true, true, true, true);
        host.RefreshControls();
        host.Opened = true;
        return true;
    }
}
