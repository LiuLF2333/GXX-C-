namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Models the source handlers' boOpened gate. Control enablement is performed
/// before the gate, while writes to the shared config and dirty marker happen
/// only after the dialog has completed its initial load.
/// </summary>
public static class Wave9_037_ActionSpeedOpenGuardPolicy
{
    public static void Apply(
        bool opened,
        Action updateControlState,
        Action updateSharedConfiguration,
        Action markModified)
    {
        ArgumentNullException.ThrowIfNull(updateControlState);
        ArgumentNullException.ThrowIfNull(updateSharedConfiguration);
        ArgumentNullException.ThrowIfNull(markModified);

        updateControlState();
        if (!opened)
            return;

        updateSharedConfiguration();
        markModified();
    }
}
