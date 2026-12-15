namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Exact state facts read by TBaseObject/THeroObject.SetLastHiter.</summary>
public interface IHeroLastHiterState
{
    bool IsTargetMode { get; }
    object? TargetCreature { get; }
    object? LastHiter { get; }
    object? ExpHitter { get; }
    void SetLastHiter(object? attacker);
    void SetLastHiterTick(uint tick);
    void SetExpHitter(object attacker);
    void SetExpHitterTick(uint tick);
}

/// <summary>
/// Host boundary for facts owned by TBaseObject and its map/ownership rules.
/// IsProperTarget must evaluate the real server rule for (attacker, hero).
/// </summary>
public interface IHeroLastHiterRuntime
{
    uint GetTickCount();
    bool IsProperTarget(object attacker, IHeroLastHiterState hero);
}

/// <summary>
/// Ports THeroObject.SetLastHiter and the inherited TBaseObject bookkeeping needed
/// by its two inherited-call branches. THeroObject's special target-mode branch
/// intentionally refreshes LastHiterTick and ExpHitterTick with separate clock reads,
/// without checking attacker ownership/range or replacing ExpHitter.
/// </summary>
public static class HeroLastHiterPolicy
{
    public static void SetLastHiter(IHeroLastHiterState hero, object? attacker, IHeroLastHiterRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(runtime);

        if (hero.IsTargetMode && ReferenceEquals(attacker, hero.TargetCreature))
        {
            SetInheritedLastHiter(hero, attacker, runtime);
            return;
        }

        if (!hero.IsTargetMode)
        {
            SetInheritedLastHiter(hero, attacker, runtime);
            return;
        }

        // THeroObject target-mode override: this differs from inherited behavior.
        hero.SetLastHiter(attacker);
        hero.SetLastHiterTick(runtime.GetTickCount());
        hero.SetExpHitterTick(runtime.GetTickCount());
    }

    private static void SetInheritedLastHiter(IHeroLastHiterState hero, object? attacker, IHeroLastHiterRuntime runtime)
    {
        hero.SetLastHiter(attacker);
        hero.SetLastHiterTick(runtime.GetTickCount());
        object? expHitter = hero.ExpHitter;
        if (expHitter is null)
        {
            if (attacker is not null && runtime.IsProperTarget(attacker, hero))
            {
                hero.SetExpHitter(attacker);
                hero.SetExpHitterTick(runtime.GetTickCount());
            }
        }
        else if (ReferenceEquals(expHitter, attacker))
        {
            hero.SetExpHitterTick(runtime.GetTickCount());
        }
    }
}
