namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// M2Locker.pas packed-state semantics: bit 0 marks a writer, readers add two,
/// and the source masks with $FFFFFFFC before compare/exchange. The legacy mask
/// clears bit 1 as well, so a second reader cannot acquire from state 2.
/// </summary>
public static class Wave9_050_M2LockerPackedStatePolicy
{
    public static bool BeginRead(ref int target, TimeSpan? timeout = null) =>
        DelphiPackedLockPolicy.BeginRead(ref target, timeout);

    public static void EndRead(ref int target) => DelphiPackedLockPolicy.EndRead(ref target);

    public static bool BeginWrite(ref int target, TimeSpan? timeout = null) =>
        DelphiPackedLockPolicy.BeginWrite(ref target, timeout);

    public static void EndWrite(ref int target) => DelphiPackedLockPolicy.EndWrite(ref target);
}
