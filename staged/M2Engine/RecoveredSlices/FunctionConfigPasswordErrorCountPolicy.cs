using System;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// The isolated password-error count policy from FunctionConfig.pas.
/// DFM configures TSpinEditEx with MinValue=1, MaxValue=10 and Value=10.
/// </summary>
public static class FunctionConfigPasswordErrorCountPolicy
{
    public const int Minimum = 1;
    public const int Maximum = 10;
    public const int DefaultValue = 10;

    /// <summary>
    /// Mirrors TSpinEditEx.CheckValue: bounds are active only when MaxValue differs from
    /// MinValue; the lower-bound branch is tested before the upper-bound branch.
    /// </summary>
    public static int CheckAssignedValue(int value, int minValue = Minimum, int maxValue = Maximum)
    {
        if (maxValue != minValue)
        {
            if (value < minValue) return minValue;
            if (value > maxValue) return maxValue;
        }
        return value;
    }

    /// <summary>
    /// Mirrors both EditErrorPasswordCountChange and CheckBoxErrorCountKickClick:
    /// if boOpened is false, return without reading/writing config; otherwise assign the
    /// control's Value first, then call ModValue. The passed value is not clamped again,
    /// because the Delphi getter uses StrToIntDef(Text, 0) and can yield zero for bad text.
    /// </summary>
    public static bool CommitChangedValue(
        bool opened,
        int controlValue,
        Action<int>? writeConfiguration,
        Action? markModified)
    {
        if (!opened) return false;

        ArgumentNullException.ThrowIfNull(writeConfiguration);
        writeConfiguration(controlValue);

        // Keep validation/invocation after the config assignment to retain source exception order.
        ArgumentNullException.ThrowIfNull(markModified);
        markModified();
        return true;
    }
}
