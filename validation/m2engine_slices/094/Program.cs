using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

TrainingGateAndOrdinaryAward();
MultiLevelAndIterationCap();
BoundaryAndRecoveryQuirks();
CompareNormalProgressionWithGetExpNgSlice();
Console.WriteLine("M2Engine slice 094 NG level progression checks passed.");

static void TrainingGateAndOrdinaryAward()
{
    var host = new FakeHost();
    var state = new NgLevelProgressionState { Level = 3, Experience = 7, MaximumExperience = 20 };
    var off = NgLevelProgression.Apply(state, false, 50, 8, host);
    Check(off.IgnoredBecauseNotTraining && state.Experience == 7 && host.Events.Count == 0,
        "training false is a strict no-op");

    var result = NgLevelProgression.Apply(state, true, 5, 8, host);
    Check(!result.IgnoredBecauseNotTraining && state.Experience == 12 && state.Level == 3,
        "ordinary under-threshold award adds to Exp");
    Check(host.Events.SequenceEqual(["send:5"]), "no level-up only sends original award");

    host = new FakeHost();
    state = new NgLevelProgressionState { Level = 2, Experience = 8, MaximumExperience = 10 };
    result = NgLevelProgression.Apply(state, true, 5, 4, host);
    Check(state.Level == 3 && state.Experience == 3,
        "one threshold transition stores residual after HasLevelUp changes next threshold");
    Check(host.PreviousLevels.SequenceEqual([2u]), "level callback receives prior level");
    Check(host.Events.SequenceEqual(["level-up:2", "send:5", "log:2:3"]),
        "HasLevelUpNG precedes award send then level log");
}

static void MultiLevelAndIterationCap()
{
    var host = new FakeHost();
    var state = new NgLevelProgressionState { Level = 1, Experience = 8, MaximumExperience = 10 };
    var result = NgLevelProgression.Apply(state, true, 27, 4, host);
    Check(state.Level == 3 && state.Experience == 15 && result.LevelIterations == 3,
        "two levels consume thresholds and residual accumulates at new threshold");
    Check(host.Events.SequenceEqual(["level-up:1", "level-up:2", "send:27", "log:1:3"]),
        "multi-level callback and side-effect order");

    host = new FakeHost();
    state = new NgLevelProgressionState { Level = 1, Experience = 0, MaximumExperience = 1 };
    result = NgLevelProgression.Apply(state, true, 30, 2, host);
    Check(result.LevelIterations == 2 && state.Level == 3 && state.Experience == 19,
        "iteration cap stores all remaining award after final permitted level");
    Check(host.Events.SequenceEqual(["level-up:1", "level-up:2", "send:30", "log:1:3"]),
        "iteration cap still sends once and logs once");
}

static void BoundaryAndRecoveryQuirks()
{
    var host = new FakeHost();
    var state = new NgLevelProgressionState { Level = NgLevelProgression.MaximumInternalLevel, Experience = 0, MaximumExperience = 10 };
    var atMax = NgLevelProgression.Apply(state, true, 10, 8, host);
    Check(state.Level == NgLevelProgression.MaximumInternalLevel && state.Experience == 0 && atMax.LeveledUp == false,
        "normal transition at maximum internal level does not add progress");
    Check(host.Events.SequenceEqual(["send:10"]), "max-level award still sends original amount");

    host = new FakeHost();
    state = new NgLevelProgressionState { Level = NgLevelProgression.MaximumInternalLevel, Experience = 12, MaximumExperience = 10 };
    var recovery = NgLevelProgression.Apply(state, true, 7, 1, host);
    Check(state.Level == 65_536 && state.Experience == 2 && recovery.LeveledUp,
        "overfull recovery branch bypasses MAXNG_LEVEL and subtracts only MaxExp");
    Check(host.Events.SequenceEqual(["level-up:65535", "send:7", "log:65535:65536"]),
        "recovery sends and logs after recovery level-up");

    host = new FakeHost();
    state = new NgLevelProgressionState { Level = 4, Experience = 20, MaximumExperience = 20 };
    var zero = NgLevelProgression.Apply(state, true, 0, 1, host);
    Check(state.Level == 5 && state.Experience == 0 && zero.LevelIterations == 1,
        "zero award still executes full-progress recovery branch");
    Check(host.Events.SequenceEqual(["level-up:4", "send:0", "log:4:5"]),
        "zero award still sends after recovery");

    host = new FakeHost();
    state = new NgLevelProgressionState { Level = uint.MaxValue, Experience = 12, MaximumExperience = 10 };
    NgLevelProgression.Apply(state, true, 5, 1, host);
    Check(state.Level == 0 && state.Experience == 2 && host.PreviousLevels.SequenceEqual([uint.MaxValue]),
        "unchecked recovery increment and prior-level subtraction wrap modulo 2^32");
}

static void CompareNormalProgressionWithGetExpNgSlice()
{
    var a = new NgLevelProgressionState { Level = 1, Experience = 8, MaximumExperience = 10 };
    var hostA = new FakeHost();
    NgLevelProgression.Apply(a, true, 27, 4, hostA);

    var b = new InternalExperienceState { Level = 1, Experience = 8, MaximumExperience = 10 };
    var hostB = new GetExpHost();
    PlayerExperienceSharing.Apply(b, new InternalExperienceContext(
        IsTrainingInternal: true,
        HeroExists: false,
        HeroDead: false,
        ExperienceComesFromHero: false,
        HeroIsOnSameMap: true,
        ShareHeroExperienceSameMap: false,
        AdjustHero: false,
        HeroGetsAllExperience: false,
        HumanGetsAllExperience: false,
        HeroKillMonsterExperienceRate: 0,
        HighLevelExperience: 0,
        MaximumInternalLevel: ushort.MaxValue,
        ConfiguredInternalLevelLimit: int.MaxValue,
        MaximumLevelUpsPerAward: 4,
        HasFunctionNpc: false), 27, hostB);

    Check(a.Level == b.Level && a.Experience == b.Experience && hostA.PreviousLevels.SequenceEqual(hostB.PreviousLevels),
        "ordinary non-hero progression matches GetExpNG slice state/callback levels");
    Check(hostA.Events.SequenceEqual(["level-up:1", "level-up:2", "send:27", "log:1:3"]),
        "IncExpNG notifications omit GetExpNG-only last-experience and function-NPC callbacks");
}

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed class FakeHost : INgLevelProgressionHost
{
    public List<string> Events { get; } = [];
    public List<uint> PreviousLevels { get; } = [];
    public void HandleLevelUp(NgLevelProgressionState state, uint previousLevel)
    {
        PreviousLevels.Add(previousLevel);
        state.MaximumExperience = state.Level switch { 2 => 10u, 3 => 20u, _ => 100u };
        Events.Add($"level-up:{previousLevel}");
    }
    public void SendInternalExperience(uint originalAward) => Events.Add($"send:{originalAward}");
    public void LogLevelChange(uint newLevel, uint oldLevel) => Events.Add($"log:{oldLevel}:{newLevel}");
}

sealed class GetExpHost : IPlayerInternalExperienceHost
{
    public List<uint> PreviousLevels { get; } = [];
    public void DispatchHeroInternalExperience(uint amount) => throw new InvalidOperationException("unexpected hero route");
    public void HandleInternalLevelUp(InternalExperienceState ability, uint previousLevel)
    {
        PreviousLevels.Add(previousLevel);
        ability.MaximumExperience = ability.Level switch { 2 => 10u, 3 => 20u, _ => 100u };
    }
    public void SetLastGetExperience(uint amount) { }
    public void SendInternalExperience(uint amount) { }
    public void ResetMasterScriptGotoCount() { }
    public void RunMasterInternalExperienceScript(string label) { }
    public void LogInternalLevelChange(uint newLevel, uint oldLevel) { }
}
