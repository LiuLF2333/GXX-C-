using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// Training/zero gates happen before map routing, hero callbacks, or local side effects.
var host = new FakeHost();
var state = new InternalExperienceState { Level = 3, Experience = 7, MaximumExperience = 20 };
var ignored = PlayerExperienceSharing.Apply(state, Context(training: false, fromHero: true, hero: true, sameMap: false), 50, host);
Check(ignored.Ignored && !ignored.DivertedToHero && host.Events.Count == 0 && state.Experience == 7,
    "non-training internal cultivation is a strict no-op");
ignored = PlayerExperienceSharing.Apply(state, Context(hero: true, sameMap: false, fromHero: true), 0, host);
Check(ignored.Ignored && host.Events.Count == 0, "zero internal award is a strict no-op before hero routing");

// Hero-origin internal XP on a disallowed off-map route goes wholly to hero then exits;
// this precedes IsAdjustHero and suppresses all player callbacks.
host = new FakeHost();
state = new InternalExperienceState { Level = 8, Experience = 4, MaximumExperience = 100 };
var diverted = PlayerExperienceSharing.Apply(state,
    Context(hero: true, fromHero: true, sameMap: false, shareSameMap: false, adjustHero: false), 0x8000_0001u, host);
Check(diverted.DivertedToHero && diverted.Ignored && host.HeroAwards.SequenceEqual([0x8000_0001u]),
    "off-map hero-origin internal award is fully redirected with uint amount");
Check(host.Events.SequenceEqual(["hero:2147483649"]), "diversion returns immediately after one hero callback");
Check(state.Level == 8 && state.Experience == 4, "diversion leaves human internal ability untouched");

// Ordinary share uses Delphi nearest-even Round, then the human either gets only the remainder
// or keeps the full amount according to HumanGetsAllExp. Hero callback precedes local progress.
host = new FakeHost();
state = new InternalExperienceState { Level = 2, Experience = 0, MaximumExperience = 1000 };
var split = PlayerExperienceSharing.Apply(state,
    Context(hero: true, killRate: 50, humanGetsAll: false), 5, host);
Check(host.HeroAwards.SequenceEqual([2u]), "2.5 hero share uses nearest-even LongWord rounding");
Check(split.AmountReported == 3 && split.ProgressExperience == 3 && state.Experience == 3,
    "human share-remainder amount is reported and progressed");
Check(host.Events.SequenceEqual(["hero:2", "last:3", "send:3", "reset-master-script", "script:@HeroGetNGExp"]),
    "hero share and final notifications follow GetExpNG callback order");

host = new FakeHost();
state = new InternalExperienceState { Level = 2, Experience = 0, MaximumExperience = 1000 };
var humanFull = PlayerExperienceSharing.Apply(state,
    Context(hero: true, killRate: 50, humanGetsAll: true), 5, host);
Check(host.HeroAwards.SequenceEqual([2u]) && humanFull.AmountReported == 5 && state.Experience == 5,
    "HumanGetsAllExp preserves full human progress while sharing rounded hero portion");

host = new FakeHost();
state = new InternalExperienceState { Level = 2, Experience = 0, MaximumExperience = 1000 };
var heroFull = PlayerExperienceSharing.Apply(state,
    Context(hero: true, heroGetsAll: true, killRate: 17), 23, host);
Check(host.HeroAwards.SequenceEqual([23u]) && heroFull.AmountReported == 23 && state.Experience == 23,
    "HeroGetsAllExp gives hero and human the full original amount");

// Dead/map-ineligible heroes do not receive shares. With adjustHero false ordinary experience
// continues locally, except hero-origin off-map routing handled above.
host = new FakeHost();
state = new InternalExperienceState { Level = 1, Experience = 5, MaximumExperience = 20 };
var dead = PlayerExperienceSharing.Apply(state, Context(hero: true, heroDead: true), 7, host);
Check(host.HeroAwards.Count == 0 && dead.AmountReported == 7 && state.Experience == 12,
    "dead hero is excluded from normal internal XP distribution");

// MAXNG_LEVEL replaces the notification/bead-equivalent amount with max(highExp,0),
// while keeping at least the signed configured floor for progress.
host = new FakeHost();
state = new InternalExperienceState { Level = ushort.MaxValue, Experience = 10, MaximumExperience = 100 };
var high = PlayerExperienceSharing.Apply(state, Context(highLevelExp: 25, levelLimit: int.MaxValue), 7, host);
Check(high.AmountReported == 25 && high.ProgressExperience == 25 && state.Experience == 35,
    "maximum internal level applies the configured replacement/floor");
Check(host.Events.SequenceEqual(["last:25", "send:25", "reset-master-script", "script:@HeroGetNGExp"]),
    "high-level award side effects report the capped amount");

// Signed config is promoted with unsigned progress. Negative config is lower than any uint,
// so progress remains unchanged, while the separately reported amount clamps to zero.
host = new FakeHost();
state = new InternalExperienceState { Level = ushort.MaxValue, Experience = 1, MaximumExperience = 100 };
var negativeHigh = PlayerExperienceSharing.Apply(state, Context(highLevelExp: -1, levelLimit: int.MaxValue), 9, host);
Check(negativeHigh.AmountReported == 0 && negativeHigh.ProgressExperience == 9 && state.Experience == 10,
    "negative high-level experience clamps reported amount but does not lower unsigned progress");

// Configured NGMaxLevelLimte is checked after hero allocation and cap math, but before ability
// mutation, messages, scripts, or level logging.
host = new FakeHost();
state = new InternalExperienceState { Level = 40, Experience = 3, MaximumExperience = 10 };
var blocked = PlayerExperienceSharing.Apply(state,
    Context(hero: true, killRate: 50, humanGetsAll: false, levelLimit: 40), 20, host);
Check(blocked.BlockedByConfiguredLevelLimit && host.HeroAwards.SequenceEqual([10u]),
    "configured limit still dispatches the hero share before returning");
Check(state.Level == 40 && state.Experience == 3 && host.Events.SequenceEqual(["hero:10"]),
    "configured limit blocks local progress and all later side effects");

// Multi-level progression calls HasLevelUpNG immediately after each increment/exp reset,
// then the award message, master script, and level log occur after the loop.
host = new FakeHost();
state = new InternalExperienceState { Level = 1, Experience = 8, MaximumExperience = 10 };
var multi = PlayerExperienceSharing.Apply(state, Context(adjustHero: false, maxUpCount: 4), 27, host);
Check(state.Level == 3 && state.Experience == 15 && multi.ProgressExperience == 15,
    "two internal levels consume thresholds and the remaining progress is stored against the third-level threshold");
Check(host.InternalLevelUps.SequenceEqual([1u, 2u]), "HasLevelUpNG receives old level after each internal level increment");
Check(host.Events.SequenceEqual([
        "has-internal-level-up:1", "has-internal-level-up:2", "last:27", "send:27",
    "reset-master-script", "script:@HeroGetNGExp", "log-internal:1:3"]),
    "internal progression, award message, master script and log order");

// Iteration cap: remaining internal experience is added after the final threshold is crossed.
host = new FakeHost();
state = new InternalExperienceState { Level = 1, Experience = 0, MaximumExperience = 1 };
var capped = PlayerExperienceSharing.Apply(state, Context(adjustHero: false, maxUpCount: 2, hasFunctionNpc: false), 30, host);
Check(capped.LevelIterations == 2 && state.Level == 3 && state.Experience == 19,
    "max-up iteration count limits retries while storing remaining progress");
Check(host.Events.SequenceEqual(["has-internal-level-up:1", "has-internal-level-up:2", "last:30", "send:30", "log-internal:1:3"]),
    "function NPC absence skips master script reset and callback");

// Source malformed/full-progress recovery branch ignores MAXNG_LEVEL and does not subtract new progress.
host = new FakeHost();
state = new InternalExperienceState { Level = ushort.MaxValue, Experience = 12, MaximumExperience = 10 };
var recovery = PlayerExperienceSharing.Apply(state,
    Context(adjustHero: false, levelLimit: int.MaxValue, maxUpCount: 1), 7, host);
Check(state.Level == 65536 && state.Experience == 2 && recovery.LeveledUp,
    "already-full recovery branch increments past MAXNG_LEVEL and subtracts MaxExp only");
Check(host.InternalLevelUps.SequenceEqual([65535u]), "recovery HasLevelUpNG uses prior level");

// The ordinary path at max internal level cannot make a standard transition.
host = new FakeHost();
state = new InternalExperienceState { Level = ushort.MaxValue, Experience = 0, MaximumExperience = 10 };
var atMax = PlayerExperienceSharing.Apply(state, Context(adjustHero: false, levelLimit: int.MaxValue), 50, host);
Check(state.Level == ushort.MaxValue && state.Experience == 0 && atMax.AmountReported == 10,
    "standard threshold transition respects MAXNG_LEVEL even though recovery path does not");

Console.WriteLine("M2Engine slice 071 internal experience sharing checks passed.");

static InternalExperienceContext Context(
    bool training = true,
    bool hero = false,
    bool heroDead = false,
    bool fromHero = false,
    bool sameMap = true,
    bool shareSameMap = false,
    bool adjustHero = true,
    bool heroGetsAll = false,
    bool humanGetsAll = false,
    int killRate = 50,
    int highLevelExp = 10,
    int levelLimit = 65535,
    int maxUpCount = 8,
    bool hasFunctionNpc = true) => new(
        training, hero, heroDead, fromHero, sameMap, shareSameMap, adjustHero, heroGetsAll,
        humanGetsAll, killRate, highLevelExp, ushort.MaxValue, levelLimit, maxUpCount, hasFunctionNpc);

sealed class FakeHost : IPlayerInternalExperienceHost
{
    public List<string> Events { get; } = [];
    public List<uint> HeroAwards { get; } = [];
    public List<uint> InternalLevelUps { get; } = [];
    public void DispatchHeroInternalExperience(uint amount) { HeroAwards.Add(amount); Events.Add($"hero:{amount}"); }
    public void HandleInternalLevelUp(InternalExperienceState ability, uint previousLevel)
    {
        InternalLevelUps.Add(previousLevel);
        ability.MaximumExperience = ability.Level switch { 2 => 10u, 3 => 20u, _ => 100u };
        Events.Add($"has-internal-level-up:{previousLevel}");
    }
    public void SetLastGetExperience(uint amount) => Events.Add($"last:{amount}");
    public void SendInternalExperience(uint amount) => Events.Add($"send:{amount}");
    public void ResetMasterScriptGotoCount() => Events.Add("reset-master-script");
    public void RunMasterInternalExperienceScript(string label) => Events.Add("script:" + label);
    public void LogInternalLevelChange(uint newLevel, uint oldLevel) => Events.Add($"log-internal:{oldLevel}:{newLevel}");
}
