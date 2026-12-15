namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Host boundary for the TfrmGeneralConfig.ColorBoxHintChange side effect.</summary>
public interface IGeneralConfigHintColorHost<TColor>
{
    void SetApplicationHintColor(TColor selectedColor);
}

/// <summary>
/// Exact policy for GeneralConfig.pas ColorBoxHintChange: immediately publish the
/// selected color to Application.HintColor. This event does not mark settings dirty
/// or persist the value to the configuration file.
/// </summary>
public static class GeneralConfigHintColorPolicy
{
    public static void SelectionChanged<TColor>(
        TColor selectedColor,
        IGeneralConfigHintColorHost<TColor> host)
    {
        host.SetApplicationHintColor(selectedColor);
    }
}
