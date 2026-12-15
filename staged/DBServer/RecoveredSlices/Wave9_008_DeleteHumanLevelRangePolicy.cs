namespace GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

/// <summary>
/// Delphi TSpinEdit has no numeric bound when MinValue and MaxValue are both
/// zero, as they are for EditCanDeleteHumanLowLevel in Setting.dfm.
/// </summary>
public static class Wave9_008_DeleteHumanLevelRangePolicy
{
    public static int PreserveUnboundedValue(int value, int minValue, int maxValue)
    {
        if (minValue == 0 && maxValue == 0)
            return value;

        return minValue <= maxValue
            ? Math.Clamp(value, minValue, maxValue)
            : Math.Clamp(value, maxValue, minValue);
    }
}
