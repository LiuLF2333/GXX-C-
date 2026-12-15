namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Result of one Delphi <c>TDummyObject.TryAttackTarget</c> pass.</summary>
public enum DummyAttackFlow
{
    Continue,
    ImmediateExit,
    BaseAndExit
}

/// <summary>
/// Inputs that the owning M2 runtime already has when a dummy is processing a
/// target.  Keeping these values in a small record makes the host boundary
/// explicit without inventing a second actor hierarchy.
/// </summary>
public readonly record struct DummyAttackRequest(
    int Job,
    int SelectMagic,
    uint NowTick,
    uint HitTick,
    int BaseAttackTime,
    int IncreaseSpeedDecInterval,
    int HitSpeed,
    uint MoveTimeTick,
    int WalkTime,
    bool MovePathEmpty,
    int CurrentX,
    int CurrentY,
    int TargetX,
    int TargetY,
    int MagicAttackRange,
    byte TargetRace,
    byte PlayerRace);

/// <summary>State returned to the host after a dummy attack decision.</summary>
public readonly record struct DummyAttackDecision(
    DummyAttackFlow Flow,
    uint HitTick,
    bool AttackStarted,
    bool ActThinkCalled,
    bool HeroJointCalled,
    bool MovementRequested);

/// <summary>
/// Host callbacks used by the source-backed dummy combat orchestration.  The
/// callbacks perform the actual spell, movement and hero operations owned by
/// the full engine; this adapter only preserves ordering and exit semantics.
/// </summary>
public interface IDummyAttackHost
{
    bool TryHeroJointAttack();
    bool TryActThink(int magicId);
    bool TryMoveIntoMagicRange(int targetX, int targetY, int range);
    bool TryMoveToOwnedFire();
    bool TryStartAttack(int magicId);
}

/// <summary>
/// Deterministic translation of the attack section in ObjDummy.Run.  In
/// Delphi warriors try hero cooperation before their selected magic, whereas
/// mages and taoists call ActThink first, then move, then try hero cooperation.
/// The adapter deliberately leaves random fire movement to the host through
/// <paramref name="allowOwnedFireMove"/>.
/// </summary>
public static class DummyAttackHostAdapter
{
    public static DummyAttackDecision TryAttackTarget(
        DummyAttackRequest request,
        int warriorAttackTime,
        int wizardAttackTime,
        int taoistAttackTime,
        IDummyAttackHost host,
        bool allowOwnedFireMove = false)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (request.Job is < 0 or > 2)
            return new(DummyAttackFlow.Continue, request.HitTick, false, false, false, false);

        int configuredTime = request.Job switch
        {
            0 => warriorAttackTime,
            1 => wizardAttackTime,
            _ => taoistAttackTime
        };
        int attackTime = Math.Max(0, configuredTime - request.IncreaseSpeedDecInterval * request.HitSpeed);
        if (TickDiff(request.HitTick, request.NowTick) <= (uint)attackTime)
            return new(DummyAttackFlow.Continue, request.HitTick, false, false, false, false);

        uint hitTick = request.NowTick;
        bool actThinkCalled = false;
        bool heroJointCalled = false;
        bool movementRequested = false;

        if (request.Job == 0)
        {
            heroJointCalled = true;
            if (host.TryHeroJointAttack())
                return new(DummyAttackFlow.ImmediateExit, hitTick, false, false, true, false);

            if (request.SelectMagic != -1)
            {
                actThinkCalled = true;
                if (host.TryActThink(request.SelectMagic))
                    return new(DummyAttackFlow.BaseAndExit, hitTick, false, true, false, false);
            }
        }
        else
        {
            actThinkCalled = true;
            if (host.TryActThink(request.SelectMagic))
                return new(DummyAttackFlow.BaseAndExit, hitTick, false, true, false, false);

            // Delphi uses a raw DWORD subtraction for the movement gate
            // (`MyGetTickCount - m_dwMoveTimeTick > nWalkTime`), while the
            // hit cooldown above uses the shared tick_diff helper.  Keep the
            // two operations distinct: across a wrap the raw subtraction is
            // one greater than tick_diff's `High(Cardinal)-start+end` branch.
            // Delphi compares the raw DWORD subtraction with the signed
            // Integer nWalkTime.  In that mixed comparison a negative
            // nWalkTime is converted to an unsigned DWORD, rather than being
            // clamped to zero.  Preserve that unchecked conversion here so an
            // injected negative walk interval cannot accidentally enable a
            // movement pass.
            if (request.MovePathEmpty &&
                unchecked(request.NowTick - request.MoveTimeTick) > unchecked((uint)request.WalkTime))
            {
                if (Math.Abs(request.CurrentX - request.TargetX) > request.MagicAttackRange ||
                    Math.Abs(request.CurrentY - request.TargetY) > request.MagicAttackRange)
                {
                    movementRequested = host.TryMoveIntoMagicRange(
                        request.TargetX, request.TargetY, request.MagicAttackRange);
                    if (movementRequested)
                        return new(DummyAttackFlow.ImmediateExit, hitTick, false, true, false, true);
                }
                else if (request.Job == 1 && request.TargetRace != request.PlayerRace && allowOwnedFireMove)
                {
                    movementRequested = host.TryMoveToOwnedFire();
                    if (movementRequested)
                        return new(DummyAttackFlow.ImmediateExit, hitTick, false, true, false, true);
                }
            }

            heroJointCalled = true;
            if (host.TryHeroJointAttack())
                return new(DummyAttackFlow.ImmediateExit, hitTick, false, true, true, movementRequested);
        }

        bool attackStarted = host.TryStartAttack(request.SelectMagic);
        return new(DummyAttackFlow.Continue, hitTick, attackStarted,
            actThinkCalled, heroJointCalled, movementRequested);
    }

    private static uint TickDiff(uint then, uint now) =>
        now >= then ? now - then : uint.MaxValue - then + now;
}
