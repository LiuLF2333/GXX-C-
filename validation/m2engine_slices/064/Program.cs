using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static ExperienceAwardContext Context(
    bool hero = false,
    bool heroDead = false,
    bool fromHero = false,
    bool heroSameMap = true,
    bool shareSameMap = false,
    bool adjustHero = true,
    bool fromNpc = false,
    bool increaseBead = true,
    bool fromChange = false,
    bool heroGetsAll = false,
    bool humanGetsAll = false,
    int heroNpcRate = 30,
    int heroKillRate = 40,
    int highLevel = 1000,
    int highExperience = 10_000,
    int maxLevelMode = 0,
    uint maxUpLevel = 1000,
    int maxUpCount = 8,
    bool functionNpc = true) => new(
        hero, heroDead, fromHero, heroSameMap, shareSameMap, adjustHero, fromNpc, increaseBead,
        fromChange, heroGetsAll, humanGetsAll, heroNpcRate, heroKillRate, highLevel, highExperience,
        maxLevelMode, maxUpLevel, maxUpCount, functionNpc);

// NPC exp uses the not-kill-monster rate, rounds 30.3 to 30, and awards the remainder to player.
var host = new FakeHost();
var state = new ExperienceAwardState { Level = 20, Experience = 0, MaximumExperience = 1000 };
var result = ExperienceAwardPolicy.Apply(state, Context(hero: true, fromNpc: true, heroNpcRate: 30), 101, host);
Check(host.HeroCalls.Single() == new HeroCall(30, true, true), "NPC hero share amount/arguments mismatch.");
Check(result.AwardedToPlayer == 71 && result.RemainingProgressExperience == 71, "Human remainder mismatch.");
Check(state.Experience == 71 && result.NewLevel == 20, "Player progression mismatch.");
Check(host.LastGetExperience == 71 && host.BeadCalls.Single() == (71u, true), "GetExp/bead award amount mismatch.");
Check(host.Events.SequenceEqual(["hero:30:True:True", "luck:0.142", "last:71", "bead:71:True", "send:71", "reset-script-count", "script:@GetExp"]),
    "NPC experience callback sequence mismatch.");

// A hero-originated award on a disallowed different map routes all XP to hero then exits.
host = new FakeHost();
state = new ExperienceAwardState { Level = 10, Experience = 5, MaximumExperience = 100 };
result = ExperienceAwardPolicy.Apply(state,
    Context(hero: true, fromHero: true, heroSameMap: false, fromNpc: true, increaseBead: false), 73, host);
Check(result.DivertedToHero && host.HeroCalls.Single() == new HeroCall(73, false, false), "Off-map hero diversion mismatch.");
Check(host.Events.SequenceEqual(["hero:73:False:False"]), "Off-map diversion must return without local notifications.");
Check(state.Level == 10 && state.Experience == 5, "Diverted award must leave player's ability unchanged.");

// Non-NPC split uses HeroKillMonsterExperienceRate and nearest-even banker rounding.
host = new FakeHost();
state = new ExperienceAwardState { Level = 1, Experience = 0, MaximumExperience = 1000 };
result = ExperienceAwardPolicy.Apply(state, Context(hero: true, heroKillRate: 50), 5, host);
Check(host.HeroCalls.Single().Amount == 2, "A 2.5 hero share must round to nearest-even (2).");
Check(result.AwardedToPlayer == 3 && state.Experience == 3, "Non-NPC human share mismatch.");

// HeroGetsAllExp gives hero and human the full award; HumanGetsAllExp also keeps full human award after ordinary sharing.
host = new FakeHost();
state = new ExperienceAwardState { Level = 1, Experience = 0, MaximumExperience = 1000 };
result = ExperienceAwardPolicy.Apply(state, Context(hero: true, heroGetsAll: true), 25, host);
Check(host.HeroCalls.Single().Amount == 25 && result.AwardedToPlayer == 25, "HeroGetsAllExp behavior mismatch.");
host = new FakeHost();
state = new ExperienceAwardState { Level = 1, Experience = 0, MaximumExperience = 1000 };
result = ExperienceAwardPolicy.Apply(state, Context(hero: true, heroKillRate: 40, humanGetsAll: true), 25, host);
Check(host.HeroCalls.Single().Amount == 10 && result.AwardedToPlayer == 25, "HumanGetsAllExp behavior mismatch.");

// Dead or ineligible-map hero does not receive a share.
host = new FakeHost();
state = new ExperienceAwardState { Level = 1, Experience = 0, MaximumExperience = 1000 };
result = ExperienceAwardPolicy.Apply(state, Context(hero: true, heroDead: true), 25, host);
Check(host.HeroCalls.Count == 0 && result.AwardedToPlayer == 25, "Dead hero must not receive a share.");

// High-level cap replaces reported/bead amount while limiting progression. Change-exp bypasses it.
host = new FakeHost();
state = new ExperienceAwardState { Level = 100, Experience = 40, MaximumExperience = 100 };
result = ExperienceAwardPolicy.Apply(state, Context(highLevel: 100, highExperience: 15), 80, host);
Check(result.AwardedToPlayer == 15 && result.RemainingProgressExperience == 15 && state.Experience == 55, "High-level cap mismatch.");
Check(host.LastGetExperience == 15 && host.BeadCalls.Single().Amount == 15, "Capped amount should be reported and added to bead.");
host = new FakeHost();
state = new ExperienceAwardState { Level = 100, Experience = 40, MaximumExperience = 100 };
result = ExperienceAwardPolicy.Apply(state, Context(highLevel: 100, highExperience: 15, fromChange: true), 80, host);
Check(result.AwardedToPlayer == 80 && state.Level == 101 && state.Experience == 20, "FromExperienceChange must bypass high-level cap.");

// Multi-level awards use the required-exp callback at each new level and keep exact side-effect order.
host = new FakeHost { RequiredExperienceFor = level => level switch { 2 => 10u, 3 => 20u, _ => 100u } };
state = new ExperienceAwardState { Level = 1, Experience = 8, MaximumExperience = 10 };
result = ExperienceAwardPolicy.Apply(state, Context(adjustHero: false, maxUpCount: 8), 27, host);
Check(state.Level == 3 && state.Experience == 15 && state.MaximumExperience == 20, "Multi-level progression mismatch.");
Check(host.RequiredLevels.SequenceEqual([2u, 3u]), "Required-level callback must run after each level increment.");
Check(host.Events.SequenceEqual([
    "luck:0.004", "required:2", "restore", "luck:0.02", "required:3", "restore", "luck:0.03",
    "last:27", "bead:27:False", "send:27", "reset-script-count", "script:@GetExp", "reset-script-count", "script:@KillMonGetExp",
    "log:1:3", "level-abilities", "abilities", "level-effect", "refresh"]),
    "Multi-level callback order mismatch.");

// At the iteration cap, leftover XP is added after the latest level's threshold has been loaded.
host = new FakeHost { RequiredExperienceFor = _ => 10 };
state = new ExperienceAwardState { Level = 1, Experience = 0, MaximumExperience = 1 };
result = ExperienceAwardPolicy.Apply(state, Context(adjustHero: false, maxUpCount: 2, functionNpc: false), 30, host);
Check(result.LevelIterations == 2 && state.Level == 3 && state.Experience == 19, "Maximum level-up iteration cap mismatch.");

// Delphi's malformed/full-progress recovery branch increments even past the configured max level.
host = new FakeHost { RequiredExperienceFor = _ => 5 };
state = new ExperienceAwardState { Level = 1000, Experience = 12, MaximumExperience = 10 };
result = ExperienceAwardPolicy.Apply(state, Context(adjustHero: false, maxUpLevel: 1000, maxUpCount: 1, functionNpc: false), 7, host);
Check(state.Level == 1001 && state.Experience == 2 && result.LeveledUp, "Full-progress recovery branch must preserve its max-level bypass.");

// FromNPC controls the script set, and no function-NPC means no script calls.
host = new FakeHost();
state = new ExperienceAwardState { Level = 1, Experience = 0, MaximumExperience = 100 };
ExperienceAwardPolicy.Apply(state, Context(adjustHero: false, fromNpc: false, functionNpc: false), 1, host);
Check(!host.Events.Any(e => e.StartsWith("script:", StringComparison.Ordinal)), "Missing function NPC must suppress both scripts.");

Console.WriteLine("OK: hero routing/splits, level cap, required-level callbacks, progression, and side-effect order verified.");

sealed record HeroCall(uint Amount, bool FromNpc, bool IncreaseBead);

sealed class FakeHost : IExperienceAwardHost
{
    public Func<uint, uint> RequiredExperienceFor { get; init; } = _ => 1000;
    public List<uint> RequiredLevels { get; } = [];
    public List<HeroCall> HeroCalls { get; } = [];
    public List<(uint Amount, bool FromNpc)> BeadCalls { get; } = [];
    public List<string> Events { get; } = [];
    public uint LastGetExperience { get; private set; }

    public uint GetRequiredLevelExperience(uint nextLevel)
    {
        RequiredLevels.Add(nextLevel);
        Events.Add($"required:{nextLevel}");
        return RequiredExperienceFor(nextLevel);
    }
    public void DispatchHeroGetExp(uint amount, bool fromNpc, bool increaseBead)
    {
        HeroCalls.Add(new HeroCall(amount, fromNpc, increaseBead));
        Events.Add($"hero:{amount}:{fromNpc}:{increaseBead}");
    }
    public void SetLastGetExperience(uint amount) { LastGetExperience = amount; Events.Add($"last:{amount}"); }
    public void AddBodyLuck(double amount) => Events.Add($"luck:{amount:0.###}");
    public void RestoreHealthAndSpell() => Events.Add("restore");
    public void AddBeadExperience(uint amount, bool fromNpc) { BeadCalls.Add((amount, fromNpc)); Events.Add($"bead:{amount}:{fromNpc}"); }
    public void SendExperience(uint amount) => Events.Add($"send:{amount}");
    public void ResetScriptGotoCount() => Events.Add("reset-script-count");
    public void RunExperienceScript(string label) => Events.Add("script:" + label);
    public void LogLevelChange(uint newLevel, uint oldLevel) => Events.Add($"log:{oldLevel}:{newLevel}");
    public void RecalculateLevelAbilities() => Events.Add("level-abilities");
    public void RecalculateAbilities() => Events.Add("abilities");
    public void SendLevelUpEffect() => Events.Add("level-effect");
    public void RefreshHealthAndSpell() => Events.Add("refresh");
}
