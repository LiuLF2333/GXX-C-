namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Race-server values directly tested by THeroObject.SearchTarget.</summary>
public static class HeroSearchRace
{
    public const int Player = 0;
    public const int Hero = 1;
    public const int Guard = 11;
    public const int Npc = 10;
    public const int PeacefulAnimal = 50;
    public const int ArcherGuard = 112;
    public const int TrainingMaster = 55;
}

/// <summary>
/// Live actor fields read by the original target scan. Master is the resolved root
/// owner property; Owner is the direct m_Master field used by several source tests.
/// </summary>
public interface IHeroSearchActor
{
    int RaceServer { get; }
    int X { get; }
    int Y { get; }
    bool Dead { get; }
    bool Ghost { get; }
    bool Hidden { get; }
    bool CoolEye { get; }
    bool InSafeZone { get; }
    bool PkFlag { get; }
    bool IsAnimal { get; }
    IHeroSearchActor? Owner { get; }
    IHeroSearchActor? Master { get; }
    IHeroSearchActor? Target { get; }
    IHeroSearchActor? LastHiter { get; }
    IReadOnlyList<IHeroSearchActor?> Slaves { get; }
}

/// <summary>Mutable hero fields read/written by SearchTarget.</summary>
public sealed record HeroTargetSearchState
{
    public required IHeroSearchActor Self { get; init; }
    public byte AttackMode { get; init; }
    public bool TargetMode { get; init; }
    public bool DummyObject { get; init; }
    public bool ProtectStatus { get; init; }
    public IHeroSearchActor? CurrentTarget { get; set; }
    public uint TargetFocusTick { get; set; }
}

/// <summary>
/// World operations owned by the M2 actor/map layer. Visible-list access is kept
/// inside the source lock/unlock bracket; attack eligibility and target mutation
/// happen after that bracket just like the Delphi routine.
/// </summary>
public interface IHeroTargetSearchWorld
{
    void LockVisibleActors();
    int VisibleActorCount { get; }
    IHeroSearchActor? GetVisibleActor(int index);
    void UnlockVisibleActors();
    bool IsProperTarget(HeroTargetSearchState hero, IHeroSearchActor candidate);
    bool IsAttackTarget(HeroTargetSearchState hero, IHeroSearchActor candidate);
    uint GetTickCount();
    void SetTarget(HeroTargetSearchState hero, IHeroSearchActor candidate);
}

public enum HeroTargetSearchPass
{
    VisibleActorsScanned,
    MasterTargetHandled
}

public readonly record struct HeroTargetSearchResult(
    HeroTargetSearchPass Pass,
    IHeroSearchActor? Candidate,
    bool TargetChanged,
    bool FocusTickUpdated);

/// <summary>
/// Candidate selection and target acquisition from M2Engine/ObjHero.pas
/// THeroObject.SearchTarget. It retains visible-list ordering, strict Manhattan
/// priority (1..998), and the early master-target branch. Proper/attack target
/// semantics and visible-list synchronization are host callbacks.
/// </summary>
public static class HeroTargetSearchPolicy
{
    public const int InitialDistancePriority = 999;

    public static HeroTargetSearchResult SearchTarget(HeroTargetSearchState hero, IHeroTargetSearchWorld world)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(hero.Self);
        ArgumentNullException.ThrowIfNull(world);

        IHeroSearchActor self = hero.Self;
        IHeroSearchActor? owner = self.Owner;
        IHeroSearchActor? master = self.Master;

        // Attack mode 3 follows the owner's active target only if the hero has not
        // already locked a target, and always refreshes the focus tick before exit.
        if (hero.AttackMode == 3 && owner?.Target is { } masterTarget &&
            (!hero.TargetMode || hero.CurrentTarget is null))
        {
            bool changed = false;
            if (world.IsAttackTarget(hero, masterTarget))
            {
                world.SetTarget(hero, masterTarget);
                changed = true;
            }
            hero.TargetFocusTick = world.GetTickCount();
            return new(HeroTargetSearchPass.MasterTargetHandled, masterTarget, changed, true);
        }

        IHeroSearchActor? selected = null;
        int bestDistance = InitialDistancePriority;
        world.LockVisibleActors();
        try
        {
            for (int i = 0; i < world.VisibleActorCount; i++)
            {
                IHeroSearchActor? candidate = world.GetVisibleActor(i);
                if (candidate is null || ReferenceEquals(candidate, self) || ReferenceEquals(candidate, owner))
                    continue;
                if (candidate.Dead)
                    continue;

                int race = candidate.RaceServer;
                if (race == HeroSearchRace.Guard || race == HeroSearchRace.TrainingMaster ||
                    race >= HeroSearchRace.Npc && race <= HeroSearchRace.PeacefulAnimal)
                    continue;
                if (!world.IsProperTarget(hero, candidate) || (candidate.Hidden && !self.CoolEye))
                    continue;

                if (UsesHumanLock(hero.AttackMode) && !CheckHumanLock(hero, candidate, owner))
                    continue;

                bool attacksOwner = ReferenceEquals(candidate.Target, owner) ||
                                    ReferenceEquals(candidate.LastHiter, owner);
                bool attacksOwnerOrOwnedActor =
                    (candidate.Target is { } targetOwner && ReferenceEquals(targetOwner.Master, master)) ||
                    (candidate.LastHiter is { } hitterOwner && ReferenceEquals(hitterOwner.Master, master));

                // Ownerless animal NPCs are retaliatory only after attacking the hero,
                // its direct owner, or another actor rooted under that owner.
                if (race >= HeroSearchRace.PeacefulAnimal && candidate.Owner is null && candidate.IsAnimal &&
                    !ReferenceEquals(candidate.LastHiter, self) && !ReferenceEquals(candidate.Target, self) &&
                    !attacksOwner && !attacksOwnerOrOwnedActor)
                    continue;

                if (ReferenceEquals(candidate.Master, master))
                    continue;

                if (!hero.ProtectStatus && !attacksOwner && !attacksOwnerOrOwnedActor)
                    continue;

                int distance = ManhattanDistance(self.X, self.Y, candidate.X, candidate.Y);
                if (distance != 0 && distance < bestDistance)
                {
                    selected = candidate;
                    bestDistance = distance;
                    // First visible adjacent actor wins; subsequent candidates are not inspected.
                    if (distance == 1)
                        break;
                }
            }
        }
        finally
        {
            world.UnlockVisibleActors();
        }

        bool focusUpdated = false;
        bool targetChanged = false;
        if (selected is not null &&
            (hero.CurrentTarget is null || hero.CurrentTarget.Dead || hero.CurrentTarget.Ghost))
        {
            // A hero does not acquire a new target while its owner is in a safe zone
            // unless the hero itself is also in one. The focus tick still updates.
            if (owner is not null && (!owner.InSafeZone || self.InSafeZone) &&
                world.IsAttackTarget(hero, selected))
            {
                world.SetTarget(hero, selected);
                targetChanged = true;
            }
            hero.TargetFocusTick = world.GetTickCount();
            focusUpdated = true;
        }

        return new(HeroTargetSearchPass.VisibleActorsScanned, selected, targetChanged, focusUpdated);
    }

    private static bool UsesHumanLock(byte attackMode) =>
        attackMode is 0 or 2 or 3 or 4 or 5 or 6 or 7;

    private static bool CheckHumanLock(
        HeroTargetSearchState hero,
        IHeroSearchActor candidate,
        IHeroSearchActor? owner)
    {
        int race = candidate.RaceServer;
        if (race is not (HeroSearchRace.Player or HeroSearchRace.Hero))
            return true;
        if (candidate.InSafeZone)
            return false;

        bool result = candidate.Target is { } lockedTarget &&
                      (ReferenceEquals(lockedTarget, hero.Self) || ReferenceEquals(lockedTarget.Master, owner)) &&
                      candidate.PkFlag;

        IReadOnlyList<IHeroSearchActor?> slaves = candidate.Slaves;
        for (int i = 0; i < slaves.Count; i++)
        {
            IHeroSearchActor? slave = slaves[i];
            if (slave?.Target is { } slaveTarget &&
                (ReferenceEquals(slaveTarget, hero.Self) || ReferenceEquals(slaveTarget.Master, owner)) &&
                slave.PkFlag)
            {
                result = true;
                break;
            }
        }

        if (hero.DummyObject && owner is not null && ReferenceEquals(owner.Target, candidate))
            result = true;

        if (ReferenceEquals(candidate.LastHiter, hero.Self) ||
            (owner is not null && ReferenceEquals(owner.LastHiter, candidate) && candidate.PkFlag))
            result = true;

        return result;
    }

    private static int ManhattanDistance(int x1, int y1, int x2, int y2)
    {
        int dx = DelphiAbs(unchecked(x1 - x2));
        int dy = DelphiAbs(unchecked(y1 - y2));
        return unchecked(dx + dy);
    }

    private static int DelphiAbs(int value) => value < 0 ? unchecked(-value) : value;
}
