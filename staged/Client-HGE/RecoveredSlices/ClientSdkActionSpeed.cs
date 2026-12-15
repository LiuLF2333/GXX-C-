namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>
/// Ordinal action keys from Client-HGE/SDK.pas TAntiPlugActionMode. This enum is
/// an index contract for g_wActionSpeedIntervals; keep the order identical to Delphi.
/// </summary>
public enum ClientSdkAntiPlugActionMode
{
    Hit,
    Spell,
    Walk,
    Run,
    Turn,
    CutMeat,
    WalkToHit,
    HitToWalk,
    RunToHit,
    HitToRun,
    WalkToSpell,
    SpellToWalk,
    RunToSpell,
    SpellToRun,
    TurnToHit,
    HitToTurn,
    TurnToSpell,
    SpellToTurn,
    CutMeatToHit,
    CutMeatToSpell,
    MoveToTurn,
    TurnToMove,
    MoveToCutMeat,
    CutMeatToMove,
    HitConcurrent,
    SpellConcurrent,
    MoveConcurrent
}

/// <summary>
/// Source-compatible declaration of the SDK's public mutable action-speed table.
/// Delphi declares TSpeedIntervals as 401 Word entries and a zero-initialized global
/// array indexed by TAntiPlugActionMode. Rows stay mutable for the RunGate message handler.
/// </summary>
public static class ClientSdkActionSpeed
{
    public const int HALF_SPEED_INTERVALS_COUNT = 200;
    public const int SPEED_INTERVALS_COUNT = HALF_SPEED_INTERVALS_COUNT * 2 + 1;
    public const int ActionModeCount = (int)ClientSdkAntiPlugActionMode.MoveConcurrent + 1;

    // `Word` is 16-bit; jagged rows permit the same direct row/element mutation used by
    // the Delphi global while making each enum-indexed interval table independently addressable.
    public static readonly ushort[][] g_wActionSpeedIntervals =
        Enumerable.Range(0, ActionModeCount)
            .Select(_ => new ushort[SPEED_INTERVALS_COUNT])
            .ToArray();
}
