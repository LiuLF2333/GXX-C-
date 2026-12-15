namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Runtime operations owned by THeroObject's actual actor/stat implementation.
/// This policy preserves the recovered Initialize call order without fabricating
/// base-object allocation or ability-recalculation behavior.
/// </summary>
public interface IHeroInitializationRuntime
{
    void InitializeBaseActor();
    void RecalculateLevelAbilities(bool initialize);
    void RecalculateAbilities();
}

/// <summary>
/// Exact THeroObject.Initialize ordering recovered from ObjHero.pas:
/// inherited Initialize, RecalcLevelAbilitys(False), then RecalcAbilitys.
/// Calls are deliberately sequential and exceptions propagate as they do in Delphi.
/// </summary>
public static class HeroInitializationPolicy
{
    public static void Initialize(IHeroInitializationRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);

        runtime.InitializeBaseActor();
        runtime.RecalculateLevelAbilities(initialize: false);
        runtime.RecalculateAbilities();
    }
}
