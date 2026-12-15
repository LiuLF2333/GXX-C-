namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

/// <summary>
/// Models the Delphi UI's signed Integer spin edit boundary around the
/// LongWord-backed item cooldown fields. The DFM leaves MinValue and MaxValue
/// at zero (unbounded), so values cross the UI through a 32-bit bit-preserving
/// conversion in both directions.
/// </summary>
public static class Wave9_062_ItemEatCooldownSpinValuePolicy
{
    public static int ToSpinValue(uint storedValue) => unchecked((int)storedValue);

    public static uint FromSpinValue(int editedValue) => unchecked((uint)editedValue);
}
