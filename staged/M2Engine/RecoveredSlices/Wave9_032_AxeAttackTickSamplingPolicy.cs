namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Timing fields touched by TDualAxeMonster.AttackTarget.</summary>
public readonly record struct Wave9_032_AxeAttackTimingState(
    uint HitTick,
    int NextHitTime,
    int HitDelay,
    int AttackCount,
    int AttackMax,
    uint TargetFocusTick);

/// <summary>Observable result of the source's time-sampling portion of AttackTarget.</summary>
public readonly record struct Wave9_032_AxeAttackTimingResult(
    bool TargetEligible,
    bool HitGateOpened,
    bool AttackHandled,
    bool AttackSlotAvailable,
    Wave9_032_AxeAttackTimingState State);

/// <summary>
/// Preserves the distinct MyGetTickCount calls in ObjAxeMon.pas. Delphi samples
/// once for the hit-delay test, again to write HitTick, and a third time to
/// write TargetFocusTick when an in-range volley slot is available.
/// </summary>
public static class Wave9_032_AxeAttackTickSamplingPolicy
{
    public static Wave9_032_AxeAttackTimingResult Apply(
        Wave9_032_AxeAttackTimingState state,
        bool targetExists,
        bool targetInSafeZone,
        bool targetWithinAttackWindow,
        int random0To2,
        Func<uint> readTick)
    {
        ArgumentNullException.ThrowIfNull(readTick);

        if (!targetExists || targetInSafeZone)
            return new(false, false, false, false, state);

        uint gateTick = readTick();
        if (AxeMonsterBehavior.TickDiff(state.HitTick, gateTick) <= (long)state.NextHitTime + state.HitDelay)
            return new(true, false, false, false, state);

        uint hitTick = readTick();
        var updated = state with { HitTick = hitTick, HitDelay = 0 };
        if (!targetWithinAttackWindow)
            return new(true, true, false, false, updated);

        if (state.AttackMax - 1 > state.AttackCount)
        {
            uint focusTick = readTick();
            updated = updated with
            {
                AttackCount = state.AttackCount + 1,
                TargetFocusTick = focusTick
            };
            return new(true, true, true, true, updated);
        }

        if (random0To2 == 0)
            updated = updated with { AttackCount = 0 };
        return new(true, true, true, false, updated);
    }
}
