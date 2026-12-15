using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

VerifyNearestTargetAndStableTies();
VerifyExclusionsAndEligibilityCallbacks();
VerifyAdjacentBreakAndInvalidDistance();
VerifyTargetModeMasterPriority();
VerifyAcquireGateAndSafeZone();
VerifyExistingTargetAndExceptionUnlock();
Console.WriteLine("Hero target search policy checks passed.");

static void VerifyNearestTargetAndStableTies()
{
    var hero = Actor("hero", HeroSearchRace.Hero, 20, 20);
    var state = State(hero);
    var far = Actor("far", 80, 24, 20);
    var nearFirst = Actor("near-first", 80, 22, 20);
    var nearTie = Actor("near-tie", 80, 20, 22);
    var world = new World([far, nearFirst, nearTie]);
    var result = HeroTargetSearchPolicy.SearchTarget(state, world);
    Check(ReferenceEquals(result.Candidate, nearFirst), "strict Manhattan minimum preserves first tied visible actor");
    Check(result.TargetChanged && ReferenceEquals(state.CurrentTarget, nearFirst), "selected target acquired after scan");
    Check(result.FocusTickUpdated && state.TargetFocusTick == world.Now, "focus tick follows target acquisition");
    Check(world.Events.SequenceEqual(["lock", "proper:far", "proper:near-first", "proper:near-tie", "unlock", "attack:near-first", "target:near-first", "tick"]),
        "scan callbacks, unlock, attack check, and focus tick order: " + string.Join(",", world.Events));

    var unprotected = State(hero) with { ProtectStatus = false };
    var nonRetaliatingWorld = new World([far, nearFirst]);
    result = HeroTargetSearchPolicy.SearchTarget(unprotected, nonRetaliatingWorld);
    Check(result.Candidate is null, "non-protect hero does not initiate attacks against non-retaliating candidates");
}

static void VerifyExclusionsAndEligibilityCallbacks()
{
    var hero = Actor("hero", HeroSearchRace.Hero, 10, 10);
    var owner = Actor("owner", HeroSearchRace.Player, 10, 10);
    var hidden = Actor("hidden", 80, 11, 10, Hidden: true);
    var invisibleNpc = Actor("npc", HeroSearchRace.Npc, 11, 10);
    var peaceful = Actor("peaceful", HeroSearchRace.PeacefulAnimal, 11, 10);
    var guard = Actor("guard", HeroSearchRace.Guard, 11, 10);
    var training = Actor("training", HeroSearchRace.TrainingMaster, 11, 10);
    var state = State(hero, owner) with { ProtectStatus = true };
    var self = state.Self;
    var dead = Actor("dead", 80, 11, 10, Dead: true);
    var ghost = Actor("ghost", 80, 13, 10, Ghost: true);
    var friend = Actor("friend", 80, 11, 10) with { Owner = owner };
    var properRejected = Actor("proper-reject", 80, 11, 10);
    var archer = Actor("archer", HeroSearchRace.ArcherGuard, 11, 10);
    var world = new World([null, self, owner, dead, invisibleNpc, peaceful, guard, training, hidden, friend, properRejected, ghost, archer])
    {
        ProperRule = actor => ((Actor)actor).Id != "proper-reject"
    };
    var result = HeroTargetSearchPolicy.SearchTarget(state, world);
    Check(ReferenceEquals(result.Candidate, archer), "source excludes guards/NPC range, owner and self, hides, and preserves commented-out archer exclusion");
    Check(!world.Events.Any(item => item == "proper:npc" || item == "proper:peaceful" || item == "proper:guard" || item == "proper:training"),
        "race exclusions happen before IsProperTarget callback");
    Check(world.Events.Contains("proper:hidden") && world.Events.Contains("proper:friend") && world.Events.Contains("proper:proper-reject"),
        "hidden candidate checks proper-target first; owned candidates reach proper test");
    Check(!world.Events.Contains("proper:dead") && world.Events.Contains("proper:ghost"), "dead actors are excluded early while ghosts rely on proper-target policy");
    Check(world.Events.Contains("attack:archer"), "historical archer-guard exclusion remains commented out in SearchTarget");
}

static void VerifyAdjacentBreakAndInvalidDistance()
{
    var hero = Actor("hero", HeroSearchRace.Hero, 0, 0);
    var adjacentFirst = Actor("adjacent-first", 80, 1, 0);
    var adjacentSecond = Actor("adjacent-second", 80, 0, 1);
    var farther = Actor("farther", 80, 2, 0);
    var world = new World([adjacentFirst, adjacentSecond, farther]);
    var result = HeroTargetSearchPolicy.SearchTarget(State(hero), world);
    Check(ReferenceEquals(result.Candidate, adjacentFirst), "first Manhattan distance 1 candidate is selected");
    Check(!world.Events.Contains("proper:adjacent-second") && !world.Events.Contains("proper:farther"), "adjacent selection breaks visible scan immediately");

    var thresholdWorld = new World([Actor("at-999", 80, 999, 0), Actor("beyond", 80, 1_000, 0)]);
    var noPriority = HeroTargetSearchPolicy.SearchTarget(State(hero), thresholdWorld);
    Check(noPriority.Candidate is null && !noPriority.FocusTickUpdated, "distance 999 or higher never replaces initial priority");

    var sameCellWorld = new World([Actor("same-cell", 80, 0, 0)]);
    Check(HeroTargetSearchPolicy.SearchTarget(State(hero), sameCellWorld).Candidate is null, "same-coordinate actor is not selected");
}

static void VerifyTargetModeMasterPriority()
{
    var hero = Actor("hero", HeroSearchRace.Hero, 0, 0);
    var owner = Actor("owner", HeroSearchRace.Player, 0, 0);
    var requested = Actor("owner-target", HeroSearchRace.Player, 50, 50);
    owner.Target = requested;
    var scanFallback = Actor("visible", 80, 1, 0);
    var world = new World([scanFallback]) { AttackRule = _ => true };
    var state = State(hero, owner) with { AttackMode = 3 };
    var result = HeroTargetSearchPolicy.SearchTarget(state, world);
    Check(result.Pass == HeroTargetSearchPass.MasterTargetHandled && ReferenceEquals(result.Candidate, requested), "mode 3 prioritizes owner's active target");
    Check(result.TargetChanged && result.FocusTickUpdated && ReferenceEquals(state.CurrentTarget, requested), "mode 3 sets valid owner target and refreshes focus tick");
    Check(world.Events.SequenceEqual(["attack:owner-target", "target:owner-target", "tick"]), "master-target branch exits before visible scan");

    var rejectedWorld = new World([scanFallback]) { AttackRule = _ => false };
    var rejectedState = State(hero, owner) with { AttackMode = 3 };
    result = HeroTargetSearchPolicy.SearchTarget(rejectedState, rejectedWorld);
    Check(result.Pass == HeroTargetSearchPass.MasterTargetHandled && !result.TargetChanged && result.FocusTickUpdated,
        "failed IsAttackTarget still updates focus tick and exits");
    Check(rejectedWorld.Events.SequenceEqual(["attack:owner-target", "tick"]), "rejected master target does not scan visible list");

    var alreadyTargetingState = State(hero, owner) with { AttackMode = 3, TargetMode = true, CurrentTarget = scanFallback };
    var normalWorld = new World([scanFallback]);
    result = HeroTargetSearchPolicy.SearchTarget(alreadyTargetingState, normalWorld);
    Check(result.Pass == HeroTargetSearchPass.VisibleActorsScanned, "target-mode lock suppresses master-target shortcut");
}

static void VerifyAcquireGateAndSafeZone()
{
    var hero = Actor("hero", HeroSearchRace.Hero, 0, 0);
    var owner = Actor("owner", HeroSearchRace.Player, 0, 0, InSafeZone: true);
    var candidate = Actor("candidate", 80, 3, 0);
    var world = new World([candidate]);
    var state = State(hero, owner);
    var result = HeroTargetSearchPolicy.SearchTarget(state, world);
    Check(ReferenceEquals(result.Candidate, candidate) && !result.TargetChanged && result.FocusTickUpdated,
        "owner safe-zone gate suppresses acquisition but still refreshes focus tick");

    hero = hero with { InSafeZone = true };
    world.Events.Clear();
    state = State(hero, owner);
    result = HeroTargetSearchPolicy.SearchTarget(state, world);
    Check(result.TargetChanged && ReferenceEquals(state.CurrentTarget, candidate), "hero and owner both in safe zone may acquire");

    var stale = Actor("stale", 80, 0, 0, Dead: true);
    var staleState = State(hero, null) with { CurrentTarget = stale };
    var noOwnerWorld = new World([candidate]);
    result = HeroTargetSearchPolicy.SearchTarget(staleState, noOwnerWorld);
    Check(result.TargetChanged, "dead current target may be replaced");
}

static void VerifyExistingTargetAndExceptionUnlock()
{
    var hero = Actor("hero", HeroSearchRace.Hero, 0, 0);
    var live = Actor("live", 80, 2, 0);
    var nearer = Actor("nearer", 80, 1, 0);
    var world = new World([nearer]);
    var state = State(hero, null) with { CurrentTarget = live };
    var result = HeroTargetSearchPolicy.SearchTarget(state, world);
    Check(ReferenceEquals(result.Candidate, nearer) && !result.TargetChanged && !result.FocusTickUpdated,
        "visible candidate is not applied when existing target is alive/non-ghost");
    Check(world.Events.SequenceEqual(["lock", "proper:nearer", "unlock"]), "no attack-target check or focus tick for existing live target");

    var lockFailure = new IOException("visible enumeration");
    var throwingWorld = new World([nearer]) { ThrowOnVisibleIndex = lockFailure };
    Throws<IOException>(() => HeroTargetSearchPolicy.SearchTarget(State(hero, null), throwingWorld));
    Check(throwingWorld.Events.SequenceEqual(["lock", "unlock"]), "visible lock is released when source scan throws");
}

static HeroTargetSearchState State(IHeroSearchActor hero, IHeroSearchActor? owner = null)
{
    owner ??= Actor("implicit-owner", HeroSearchRace.Player, hero.X, hero.Y);
    IHeroSearchActor self = hero is Actor concrete ? concrete with { Owner = owner } : hero;
    return new HeroTargetSearchState { Self = self, ProtectStatus = true };
}

static Actor Actor(string id, int race, int x, int y, bool Dead = false, bool Ghost = false,
    bool Hidden = false, bool CoolEye = false, bool InSafeZone = false, bool PkFlag = false) =>
    new(id, race, x, y, Dead, Ghost, Hidden, CoolEye, InSafeZone, PkFlag);

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}");
}

sealed record Actor(
    string Id,
    int RaceServer,
    int X,
    int Y,
    bool Dead = false,
    bool Ghost = false,
    bool Hidden = false,
    bool CoolEye = false,
    bool InSafeZone = false,
    bool PkFlag = false) : IHeroSearchActor
{
    public IHeroSearchActor? Owner { get; init; }
    public IHeroSearchActor? Master => Owner?.Master ?? Owner;
    public IHeroSearchActor? Target { get; set; }
    public IHeroSearchActor? LastHiter { get; set; }
    public IReadOnlyList<IHeroSearchActor?> Slaves { get; init; } = [];
    public bool IsAnimal { get; init; }
}

sealed class World(IReadOnlyList<IHeroSearchActor?> visible) : IHeroTargetSearchWorld
{
    public List<string> Events { get; } = [];
    public uint Now { get; set; } = 1234;
    public Func<IHeroSearchActor, bool>? ProperRule { get; init; }
    public Func<IHeroSearchActor, bool>? AttackRule { get; init; }
    public Exception? ThrowOnVisibleIndex { get; init; }
    public int VisibleActorCount => visible.Count;
    public void LockVisibleActors() => Events.Add("lock");
    public IHeroSearchActor? GetVisibleActor(int index)
    {
        if (ThrowOnVisibleIndex is not null) throw ThrowOnVisibleIndex;
        return visible[index];
    }
    public void UnlockVisibleActors() => Events.Add("unlock");
    public bool IsProperTarget(HeroTargetSearchState state, IHeroSearchActor candidate)
    {
        Events.Add("proper:" + ((Actor)candidate).Id);
        return ProperRule?.Invoke(candidate) ?? true;
    }
    public bool IsAttackTarget(HeroTargetSearchState state, IHeroSearchActor candidate)
    {
        Events.Add("attack:" + ((Actor)candidate).Id);
        return AttackRule?.Invoke(candidate) ?? true;
    }
    public uint GetTickCount() { Events.Add("tick"); return Now; }
    public void SetTarget(HeroTargetSearchState state, IHeroSearchActor candidate)
    {
        Events.Add("target:" + ((Actor)candidate).Id);
        state.CurrentTarget = candidate;
    }
}
