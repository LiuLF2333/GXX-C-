namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Engine-owned combat actions inherited by TPlayObject from TSmartObject.
/// Implementations must bind the real map, magic, combat, and run-position
/// services and preserve the corresponding ObjBase.pas behavior.
///
/// All callbacks are synchronous and receive the actor plus the arguments
/// already narrowed to their Delphi parameter widths. Source-level exceptions
/// caught by ObjBase.pas (notably in ActThink and StartAttack) must be handled
/// and reported by the bound engine; exceptions escaping a callback remain host
/// integration faults and are not swallowed by this delegation layer.
/// </summary>
public interface IPlayCombatRuntime
{
    /// <summary>Runs the source SelectMagic decision for this actor's current target.</summary>
    int SelectMagic(TPlayObject actor);

    /// <summary>
    /// Runs TSmartObject.ActThink: build the magic movement path, reset its
    /// cursor, attempt GotoNext, and update the act-think/avoidance state when
    /// movement succeeds. <paramref name="magicId"/> is the source Word value
    /// after unchecked low-16-bit narrowing, widened back to Int32. Source
    /// exception reporting belongs to the bound engine.
    /// </summary>
    bool ActThink(TPlayObject actor, int magicId);

    /// <summary>
    /// Runs TSmartObject.StartAttack: clear last-avoid state, update attack and
    /// target-focus ticks, dispatch by job, and count successful attacks.
    /// <paramref name="magicId"/> is the source Word value after unchecked
    /// low-16-bit narrowing, widened back to Int32. Source exception reporting
    /// belongs to the bound engine.
    /// </summary>
    bool StartAttack(TPlayObject actor, int magicId);

    /// <summary>Source: TSmartObject.GetMagicCD(wMagIdx: Word): LongWord.</summary>
    uint GetMagicCD(TPlayObject actor, ushort magicId);

    /// <summary>Source: TSmartObject.AllowUseMagic(wMagIdx: Word; ShowLowMPHit: Boolean = False): Boolean.</summary>
    bool AllowUseMagic(TPlayObject actor, ushort magicId, bool showLowMpHit = false);

    /// <summary>Source: TSmartObject.OpenSuperShiled.</summary>
    void OpenSuperShiled(TPlayObject actor);

    /// <summary>Source: TSmartObject.HalfMoonOnOff(boSwitch: Boolean).</summary>
    void HalfMoonOnOff(TPlayObject actor, bool enabled);

    /// <summary>Source: TSmartObject.SkillCrsOnOff(boSwitch: Boolean).</summary>
    void SkillCrsOnOff(TPlayObject actor, bool enabled);

    /// <summary>Source: TSmartObject.AllowFireHitSkill(): Boolean.</summary>
    bool AllowFireHitSkill(TPlayObject actor);

    /// <summary>Source: TSmartObject.AllowSWordHitSkill(): Boolean.</summary>
    bool AllowSWordHitSkill(TPlayObject actor);

    /// <summary>Source: TSmartObject.Allow42HitSkill(): Boolean.</summary>
    bool Allow42HitSkill(TPlayObject actor);

    /// <summary>
    /// Source: TSmartObject.Allow66HitSkill(Target: TBaseObject): Boolean.
    /// The source accepts nil for auto-cast callers, which is forwarded as a
    /// null target so the implementation can take its non-hero default branch.
    /// </summary>
    bool Allow66HitSkill(TPlayObject actor, TBaseObject? target);

    /// <summary>Source: TSmartObject.Allow113HitSkill(): Boolean.</summary>
    bool Allow113HitSkill(TPlayObject actor);

    /// <summary>Source: TSmartObject.Allow115HitSkill(): Boolean.</summary>
    bool Allow115HitSkill(TPlayObject actor);

    /// <summary>
    /// Runs the source-backed TDummyObject/THeroObject group-attack branch.
    /// The staged tree has only a narrow <c>IHeroObject</c> identity view, not
    /// Delphi's full THeroObject combat state, so the concrete host must supply
    /// the real hero actor and reproduce ObjDummy.pas's eligibility ordering,
    /// optional preexisting-target fly, and group-spell handoff. A missing host
    /// binding is an integration error, never a fabricated failed attack.
    /// </summary>
    bool TryHeroJointAttack(TPlayObject actor);
}

/// <summary>
/// TPlayObject's inherited combat entry points. The full M2 engine owns
/// spell execution and map-aware pathfinding, so callers must bind that engine
/// explicitly; an absent binding is an integration error, never a fake miss or
/// a successful no-op.
/// </summary>
public partial class TPlayObject
{
    private IPlayCombatRuntime? _playCombatRuntime;

    /// <summary>Creates a play object with its combat engine already bound.</summary>
    public TPlayObject(string characterName, TBaseObject.IObjectRuntime objectRuntime,
        IPlayObjectRuntime runtime, IPlayCombatRuntime combatRuntime)
        : this(characterName, objectRuntime, runtime)
    {
        _playCombatRuntime = combatRuntime ?? throw new ArgumentNullException(nameof(combatRuntime));
    }

    /// <summary>
    /// Binds the M2 engine combat implementation after construction when the
    /// host creates actors before attaching their world services.
    /// </summary>
    public void BindPlayCombatRuntime(IPlayCombatRuntime combatRuntime)
    {
        _playCombatRuntime = combatRuntime ?? throw new ArgumentNullException(nameof(combatRuntime));
    }

    public int SelectMagic() => RequiredPlayCombatRuntime.SelectMagic(this);

    // Delphi's formal parameter is Word. ObjDummy passes its Integer
    // nSelectMagic directly (including -1), so the call site performs an
    // unchecked low-16-bit conversion before the method body observes it.
    public bool ActThink(int magicId) =>
        RequiredPlayCombatRuntime.ActThink(this, unchecked((ushort)magicId));

    public bool StartAttack(int magicId) =>
        RequiredPlayCombatRuntime.StartAttack(this, unchecked((ushort)magicId));

    public uint GetMagicCD(ushort magicId) => RequiredPlayCombatRuntime.GetMagicCD(this, magicId);

    public bool AllowUseMagic(ushort magicId, bool showLowMpHit = false) =>
        RequiredPlayCombatRuntime.AllowUseMagic(this, magicId, showLowMpHit);

    public void OpenSuperShiled() => RequiredPlayCombatRuntime.OpenSuperShiled(this);

    public void HalfMoonOnOff(bool enabled) => RequiredPlayCombatRuntime.HalfMoonOnOff(this, enabled);

    public void SkillCrsOnOff(bool enabled) => RequiredPlayCombatRuntime.SkillCrsOnOff(this, enabled);

    public bool AllowFireHitSkill() => RequiredPlayCombatRuntime.AllowFireHitSkill(this);

    public bool AllowSWordHitSkill() => RequiredPlayCombatRuntime.AllowSWordHitSkill(this);

    public bool Allow42HitSkill() => RequiredPlayCombatRuntime.Allow42HitSkill(this);

    public bool Allow66HitSkill(TBaseObject? target) => RequiredPlayCombatRuntime.Allow66HitSkill(this, target);

    public bool Allow113HitSkill() => RequiredPlayCombatRuntime.Allow113HitSkill(this);

    public bool Allow115HitSkill() => RequiredPlayCombatRuntime.Allow115HitSkill(this);

    public bool TryHeroJointAttack() => RequiredPlayCombatRuntime.TryHeroJointAttack(this);

    private IPlayCombatRuntime RequiredPlayCombatRuntime => _playCombatRuntime ??
        throw new InvalidOperationException(
            "TPlayObject combat actions require an injected IPlayCombatRuntime binding.");
}
