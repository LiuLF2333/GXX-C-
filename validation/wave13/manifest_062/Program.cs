using System.Text.Json;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void Has(string text, string fragment, string message) =>
    Check(text.Contains(fragment, StringComparison.Ordinal), message);

string root = AppContext.BaseDirectory;
using var assignments = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "audit-assignments.json")));
var task = assignments.RootElement.GetProperty("tasks").EnumerateArray()
    .Single(item => item.GetProperty("id").GetString() == "062");
var files = task.GetProperty("files").EnumerateArray().ToArray();
string[] sources =
[
    "M2Engine\\ObjHero.pas", "M2Engine\\ObjMon.pas", "M2Engine\\ObjMon2.pas",
    "M2Engine\\ObjNpc.pas", "M2Engine\\ObjPlayer.pas"
];
string[][] candidatePaths =
[
    ["CSharpPort\\staged\\M2Engine\\ObjHero.cs"],
    ["CSharpPort\\staged\\M2Engine\\ObjMon.cs"],
    ["CSharpPort\\staged\\M2Engine\\ObjMon2.cs"],
    ["CSharpPort\\staged\\M2Engine\\ObjNpc.cs"],
    ["CSharpPort\\staged\\M2Engine\\ObjPlayer.cs"]
];
Check(files.Length == sources.Length, "wave11 task 062 assigns exactly five files");
for (int i = 0; i < sources.Length; i++)
{
    var entry = files[i];
    Check(entry.GetProperty("source").GetString() == sources[i], $"task 062 source order/mapping at {i}");
    string[] candidates = entry.GetProperty("stagedCandidates").EnumerateArray()
        .Select(candidate => candidate.GetString()!).ToArray();
    Check(candidates.SequenceEqual(candidatePaths[i], StringComparer.Ordinal),
        $"task 062 exact staged candidate mapping for {sources[i]}");
}

string heroPas = File.ReadAllText(Path.Combine(root, "ObjHero.pas"));
string monPas = File.ReadAllText(Path.Combine(root, "ObjMon.pas"));
string mon2Pas = File.ReadAllText(Path.Combine(root, "ObjMon2.pas"));
string npcPas = File.ReadAllText(Path.Combine(root, "ObjNpc.pas"));
string playerPas = File.ReadAllText(Path.Combine(root, "ObjPlayer.pas"));
string heroCs = File.ReadAllText(Path.Combine(root, "ObjHero.candidate.cs"));
string monCs = File.ReadAllText(Path.Combine(root, "ObjMon.candidate.cs"));
string mon2Cs = File.ReadAllText(Path.Combine(root, "ObjMon2.candidate.cs"));
string npcCs = File.ReadAllText(Path.Combine(root, "ObjNpc.candidate.cs"));
string playerCs = File.ReadAllText(Path.Combine(root, "ObjPlayer.candidate.cs"));

// Direct source anchors keep this validator tied to the assigned Delphi units,
// while the candidate checks ensure the corresponding recovered behavior is present.
Has(heroPas, "function THeroObject.GetQuestFlagStatus(nFlag: Integer): Integer;", "Delphi hero quest-flag source anchor");
Has(heroPas, "if ((128 shr n14) and (m_QuestFlag[n10])) <> 0 then", "Delphi hero flags are one-based, MSB-first bits");
Has(heroPas, "function THeroObject.GetMoveTime: Integer;", "Delphi hero movement timing source anchor");
Has(heroCs, "public const int QuestFlagCount = 1024;", "hero candidate exposes 1024 source quest flags");
Has(heroCs, "public static int GetMoveTime", "hero candidate includes movement timing rule");

Has(monPas, "function TMonster.Think(): Boolean;", "Delphi shared monster think source anchor");
Has(monPas, "if (MyGetTickCount - m_dwThinkTick) > 3 * 1000 then", "Delphi monster think uses strict three-second gate");
Has(monPas, "function TMonster.AttackTarget(): Boolean;", "Delphi shared monster target source anchor");
Has(monPas, "tick_diff(m_dwHitTick, MyGetTickCount) > m_nNextHitTime + m_nHitDelay", "Delphi monster attack cooldown comparison is strict");
Has(monCs, "ThinkIntervalMilliseconds = 3_000", "monster candidate carries think interval");
Has(monCs, "public static bool AttackTarget", "monster candidate carries target rule");

Has(mon2Pas, "TBigHeartMonster = class(TAnimalObject)", "Delphi ObjMon2 contains BigHeart monster source");
Has(mon2Pas, "tick_diff(m_dwHitTick, MyGetTickCount) > m_nNextHitTime + m_nHitDelay", "Delphi BigHeart attack cooldown comparison is strict");
Has(mon2Pas, "nPower := SmallInt(WAbil.DC2 - WAbil.DC1) + 1;", "Delphi BigHeart damage uses signed 16-bit range width");
Has(mon2Pas, "procedure TCentipedeKingMonster.Run;", "Delphi ObjMon2 contains centipede behavior source");
Has(mon2Cs, "public sealed class TBigHeartMonster", "ObjMon2 candidate ports BigHeart behavior");
Has(mon2Cs, "if (ObjMon2Rules.Elapsed(State.HitTick, now) <=", "ObjMon2 candidate keeps the source strict cooldown gate");
Has(mon2Cs, "unchecked((short)(actor.DamageHigh - actor.DamageLow)) + 1", "ObjMon2 candidate keeps Delphi SmallInt damage-range width");
Has(mon2Cs, "public sealed class TCentipedeKingMonster", "ObjMon2 candidate ports centipede behavior");

Has(npcPas, "function TNormNpc.AllowSelect(sLabel: string): Boolean;", "Delphi NPC selection source anchor");
Has(npcPas, "procedure TNormNpc.AddSelectLable(sLabel: string);", "Delphi NPC blocked-label insertion source anchor");
Has(npcPas, "procedure TNormNpc.UserSelect(PlayObject: TPlayObject; sData: string);", "Delphi NPC navigation source anchor");
Has(npcCs, "public bool AllowSelect", "NPC candidate includes selection filtering");
Has(npcCs, "public void UserSelect", "NPC candidate includes script navigation behavior");

Has(playerPas, "m_QuestFlag: TQuestFlag;", "Delphi player stores the shared quest-flag record");
Has(playerPas, "function TPlayObject.GetQuestFlagStatus(nFlag: Integer): Integer;", "Delphi player quest-flag source anchor");
Has(playerPas, "function TPlayObject.CheckMoney(sMoneyName: string; nValue: Integer): Boolean;", "Delphi player named-currency source anchor");
Has(playerCs, "QuestFlagByteCount = 128", "player candidate keeps source 128-byte quest-flag storage");
Has(playerCs, "GetQuestFlagStatus", "player candidate includes quest flag access");
Has(playerCs, "CheckMoney(string name, int amount)", "player candidate includes custom-currency checks");

// Exercise the candidate's self-contained rules; engine-owned side effects remain
// explicit interfaces in the slice and are not simulated by this manifest check.
byte[] flags = new byte[128];
HeroBehavior.SetQuestFlagStatus(flags, 1, 1);
HeroBehavior.SetQuestFlagStatus(flags, 8, 1);
HeroBehavior.SetQuestFlagStatus(flags, 9, 1);
HeroBehavior.SetQuestFlagStatus(flags, 1024, 1);
Check(flags[0] == 0x81 && flags[1] == 0x80 && flags[127] == 0x01, "hero flag boundaries use one-based MSB-first indexing");
Check(HeroBehavior.GetQuestFlagStatus(flags, 1) == 1 && HeroBehavior.GetQuestFlagStatus(flags, 1024) == 1,
    "hero flag reads return selected bits");
HeroBehavior.SetQuestFlagStatus(flags, 1024, 0);
Check(HeroBehavior.GetQuestFlagStatus(flags, 1024) == 0 && HeroBehavior.GetQuestFlagStatus(flags, 0) == 0,
    "hero flag clear and out-of-range read");
var timing = new HeroMovementConfig(600, 500, 700, 12);
Check(HeroBehavior.GetMoveTime(0, 0, timing) == 600 && HeroBehavior.GetMoveTime(0, 100, timing) == 50 &&
      HeroBehavior.GetMoveTime(99, 0, timing) == 500, "hero movement timing and lower bound");

var npc = new NpcInteractionState();
npc.AddSelectLabel("@blocked");
npc.AddSelectLabel("@BLOCKED-child");
Check(npc.NoUserSelectLabels.SequenceEqual(["@blocked"]) && !npc.AllowSelect("@BLOCKED-child"),
    "NPC blocked-label prefix comparison follows Delphi behavior");
var player = new NpcPlayer();
npc.Click(player);
Check(player.Gotos.SequenceEqual([("@main", false)]) && player.CurrentScriptLabel.Length == 0,
    "NPC click resets navigation and enters @main");
player.CurrentScriptLabel = "@old";
npc.UserSelect(player, "@next\roption");
Check(player.CurrentScriptLabel == "@next" && player.GoBackScriptLabel == "@old", "NPC navigation remembers prior label");

var runtime = new MonsterRuntime { TickCount = 3_001, ObjectCount = 2 };
var monster = new MonsterTargetState { X = 10, Y = 10 };
runtime.Walk = (state, _) => { state.X++; return true; };
Check(ObjMonRules.Think(monster, runtime) && monster.X == 11 && !monster.DuplicateTileMode,
    "monster duplicate-tile recovery uses host movement and clears on success");
var target = new MonsterTargetState { RaceServer = 0, MapName = "same", X = 3, Y = 4 };
monster.Target = target;
monster.MapName = "same";
runtime.TickCount = 5_000;
runtime.AttackDirection = true;
Check(ObjMonRules.AttackTarget(monster, runtime) && runtime.AttackCount == 1,
    "monster adjacent attack is delegated to the runtime");

var mon2Runtime = new Mon2Runtime();
var actor = new MonsterActor { Position = new MonsterPoint(0, 0) };
var nearest = new MonsterActor { Position = new MonsterPoint(2, 1) };
var farther = new MonsterActor { Position = new MonsterPoint(5, 0) };
var dead = new MonsterActor { Position = new MonsterPoint(0, 0), Dead = true };
Check(ReferenceEquals(ObjMon2Rules.ClosestTarget(actor, [farther, dead, nearest], _ => true, mon2Runtime), nearest),
    "ObjMon2 closest-target rule skips dead actors and keeps minimum Manhattan distance");
actor.Children.AddRange([dead, new MonsterActor { Ghost = true }, nearest]);
ObjMon2Rules.PruneChildren(actor);
Check(actor.Children.SequenceEqual([nearest]), "ObjMon2 child pruning removes dead and ghost actors");

var mapA = new object();
var mapB = new object();
var mapActor = new MonsterActor { MapName = "same-name", MapIdentity = mapA };
var otherMapActor = new MonsterActor { MapName = "same-name", MapIdentity = mapB };
Check(!ObjMon2Rules.SameMap(mapActor, otherMapActor), "ObjMon2 map checks use object identity when available");
Check(!ObjMon2Rules.SameMap(mapActor, new MonsterActor { MapName = "same-name" }),
    "a missing map object never matches a present map object by name");
Check(ObjMon2Rules.SameMap(mapActor,
    new MonsterActor { MapName = "different-name", MapIdentity = mapA }),
    "the same map object matches even when names differ");

var stickRuntime = new Mon2Runtime { TickCount = 10 };
var stickState = new MonsterActor { FixedHideMode = true, CoolEye = true, AttackRangeX = 4, AttackRangeY = 4 };
var hiddenTarget = new MonsterActor { Hidden = true, Position = new MonsterPoint(1, 0) };
stickRuntime.Visible = [hiddenTarget];
new TStickMonster(stickRuntime, stickState).Run();
Check(!stickState.FixedHideMode && stickRuntime.RefMessages.Contains(ObjMon2Rules.RM_DIGUP),
    "stick monster reveals for a hidden target visible through cool eye");

var blindStickRuntime = new Mon2Runtime { TickCount = 10 };
var blindStickState = new MonsterActor { FixedHideMode = true, AttackRangeX = 4, AttackRangeY = 4 };
blindStickRuntime.Visible = [hiddenTarget];
new TStickMonster(blindStickRuntime, blindStickState).Run();
Check(blindStickState.FixedHideMode && !blindStickRuntime.RefMessages.Contains(ObjMon2Rules.RM_DIGUP),
    "stick monster does not reveal to a hidden target without cool eye");

var explosionRuntime = new Mon2Runtime { TickCount = 100, AttackDirection = true };
var explosionState = new MonsterActor
{
    HitPoints = 100,
    DamageLow = 4,
    DamageHigh = 4,
    Target = new MonsterActor { Position = new MonsterPoint(1, 0) }
};
var explosionEdgeTarget = new MonsterActor { Position = new MonsterPoint(1, 1) };
var explosionFarTarget = new MonsterActor { Position = new MonsterPoint(2, 0) };
var explosionDeadTarget = new MonsterActor { Position = new MonsterPoint(0, 0), Dead = true };
explosionRuntime.Visible = [explosionState.Target, explosionEdgeTarget, explosionFarTarget, explosionDeadTarget];
Check(new TExplosionSpider(explosionRuntime, explosionState).AttackTarget() && explosionState.HitPoints == 0 &&
      explosionRuntime.AreaAttackCount == 1 && explosionRuntime.AreaAttackPower == 4 &&
      explosionRuntime.AreaAttackTargets.SequenceEqual([explosionState.Target, explosionEdgeTarget]),
    "explosion spider dies and delegates one damage roll against live targets in the source 3x3 area");

var guardRuntime = new Mon2Runtime { TickCount = 100, AttackDirection = true };
var guardState = new MonsterActor { MapName = "shared-name", MapIdentity = mapA };
var foreignTarget = new MonsterActor { RaceServer = ObjMon2Rules.Hero, MapName = "shared-name", MapIdentity = mapB };
var guard = new TGuardMonster(guardRuntime, guardState);
guardState.Target = foreignTarget;
Check(!guard.AttackTarget() && guardState.Target is null,
    "guard drops a target on a different map with the same name");

var sameMapRuntime = new Mon2Runtime { TickCount = 100, AttackDirection = true };
var sameMapGuardState = new MonsterActor { MapName = "map-a", MapIdentity = mapA };
var sameMapTarget = new MonsterActor { RaceServer = ObjMon2Rules.Hero, MapName = "alias", MapIdentity = mapA };
sameMapGuardState.Target = sameMapTarget;
Check(new TGuardMonster(sameMapRuntime, sameMapGuardState).AttackTarget() &&
      ReferenceEquals(sameMapTarget.LastHitter, sameMapGuardState),
    "guard accepts a target that shares the map object despite a different map name");

var gamePetRuntime = new Mon2Runtime { TickCount = 100, DisableGuardAttackPets = true };
var gamePetGuardState = new MonsterActor();
var gamePet = new MonsterActor { RaceServer = ObjMon2Rules.Player, PkLevel = 2, IsGamePet = true };
gamePetRuntime.Visible = [gamePet];
new TGuardMonster(gamePetRuntime, gamePetGuardState).Run();
Check(gamePetGuardState.Target is null, "guard skips protected game pets when configured");

var ordinaryPetRuntime = new Mon2Runtime { TickCount = 100, DisableGuardAttackPets = true };
var ordinaryPetGuardState = new MonsterActor();
var ordinaryPet = new MonsterActor { RaceServer = ObjMon2Rules.Player, PkLevel = 2, IsPet = true };
ordinaryPetRuntime.Visible = [ordinaryPet];
new TGuardMonster(ordinaryPetRuntime, ordinaryPetGuardState).Run();
Check(ReferenceEquals(ordinaryPetGuardState.Target, ordinaryPet),
    "guard game-pet rule does not filter an ordinary pet");

var playRuntime = new PlayRuntime();
var playObject = new TPlayObject("Tester", new ObjectRuntimeStub(), playRuntime);
// Internal awards have two source entry points with different gates: GetExpNG
// rejects a zero award, applies the max-level report/progress floor, and enforces
// the configured level ceiling; IncExpNG skips those GetExpNG-only rules.
playObject.InternalExperience.Level = 2;
playObject.InternalExperience.Experience = 20;
playObject.InternalExperience.MaximumExperience = 20;
playObject.IsTrainingInternal = true;
playRuntime.InternalExperienceEvents.Clear();
playObject.GetExpNG(0);
Check(playObject.InternalExperience.Level == 2 && playObject.InternalExperience.Experience == 20 &&
      playRuntime.InternalExperienceEvents.Count == 0,
    "zero GetExpNG returns before full-progress recovery or notifications");

playRuntime.MaximumInternalLevel = ushort.MaxValue;
playRuntime.InternalLevelLimit = ushort.MaxValue + 1;
playRuntime.HighLevelExperience = 25;
playObject.InternalExperience.Level = ushort.MaxValue;
playObject.InternalExperience.Experience = 10;
playObject.InternalExperience.MaximumExperience = 100;
playObject.GetExpNG(7);
Check(playObject.InternalExperience.Experience == 35 && playObject.LastInternalExperienceAwarded == 25 &&
      playRuntime.InternalExperienceEvents.SequenceEqual(["notify:25"]),
    "GetExpNG at MAXNG_LEVEL applies the configured floor to progress and reported amount");

playRuntime.InternalLevelLimit = 50;
playObject.InternalExperience.Level = 50;
playObject.InternalExperience.Experience = 4;
playObject.InternalExperience.MaximumExperience = 100;
playRuntime.InternalExperienceEvents.Clear();
playObject.GetExpNG(10);
Check(playObject.InternalExperience.Experience == 4 && playRuntime.InternalExperienceEvents.Count == 0,
    "GetExpNG configured ceiling returns before local progress or notifications");

playRuntime.InternalExperienceEvents.Clear();
playObject.IncExpNG(10);
Check(playObject.InternalExperience.Experience == 14 && playObject.LastInternalExperienceAwarded == 10 &&
      playRuntime.InternalExperienceEvents.SequenceEqual(["notify:10"]),
    "IncExpNG skips GetExpNG high-level/ceiling gates while processing the source amount");

playObject.SetQuestFlagStatus(1, 1);
playObject.SetQuestFlagStatus(8, 1);
playObject.SetQuestFlagStatus(9, 1);
playObject.SetQuestFlagStatus(1024, 1);
Check(playObject.CopyQuestFlags().SequenceEqual(flagsForPlayer()), "player quest flags use the same source bit ordering");
Check(playObject.GetQuestFlagStatus(1) == 1 && playObject.GetQuestFlagStatus(1024) == 1 &&
      playObject.GetQuestFlagStatus(0) == 0, "player quest-flag reads handle bounds");
playObject.RegisterMoney(7, "Gem", 9);
Check(playObject.CheckMoney("gEm", 8) && playObject.GetMoney(7) == 9, "player named and indexed currency lookup");
Check(playObject.DecMoney("GEM", 4, out int remaining) == 4 && remaining == 5 && playObject.GetMoney("gem") == 5,
    "player currency decrement reports actual removed amount and persists balance");
playObject.RegisterMoney(8, "Ruby", 10);
Check(playObject.DecMoney("Ruby", -5, out int increasedBalance) == -5 &&
      increasedBalance == 15 && playObject.GetMoney("Ruby") == 15,
    "negative named-currency decrement increases balance and returns the signed delta");
playObject.RegisterMoney(9, "Sapphire", 10);
Check(playObject.DecMoney(9, -5, out int increasedIndexedBalance) == -5 &&
      increasedIndexedBalance == 15 && playObject.GetMoney(9) == 15,
    "negative indexed-currency decrement increases balance and returns the signed delta");
playObject.IncGameGlory(12);
playObject.DecGameGlory(5);
Check(playObject.GameGlory == 7, "player game glory increases and decreases as in Delphi");

Console.WriteLine("Wave13 manifest task 062 checks passed.");

static byte[] flagsForPlayer()
{
    var expected = new byte[128];
    expected[0] = 0x81;
    expected[1] = 0x80;
    expected[127] = 0x01;
    return expected;
}

sealed class NpcPlayer : INpcInteractionPlayer
{
    public int ScriptGotoCount { get; set; }
    public string CurrentScriptLabel { get; set; } = string.Empty;
    public string GoBackScriptLabel { get; set; } = string.Empty;
    public string RandomString { get; set; } = string.Empty;
    public string InputData { get; set; } = string.Empty;
    public string SelectedNpcItemName { get; set; } = string.Empty;
    public List<(string Label, bool External)> Gotos { get; } = [];
    public void GotoLabel(string label, bool externalJump) => Gotos.Add((label, externalJump));
}

sealed class MonsterRuntime : IMonsterTargetRuntime
{
    public uint TickCount { get; set; }
    public int PlayerRaceServer => 0;
    public int StonePoisonType => 5;
    public int ObjectCount { get; set; }
    public bool AttackDirection { get; set; }
    public int AttackCount { get; private set; }
    public Func<MonsterTargetState, int, bool> Walk { get; set; } = (_, _) => false;
    public bool IsProperTarget(MonsterTargetState monster, MonsterTargetState? target) => target is not null;
    public bool AreOnSameMap(MonsterTargetState first, MonsterTargetState second) => first.MapName == second.MapName;
    public int GetObjectCountAt(MonsterTargetState monster, int x, int y) => ObjectCount;
    public int GetNpcObjectCountAt(MonsterTargetState monster, int x, int y) => 0;
    public int NextRandom(int exclusiveUpperBound) => 0;
    public bool WalkTo(MonsterTargetState monster, int direction, bool allowOccupied) => Walk(monster, direction);
    public bool TryGetAttackDirection(MonsterTargetState monster, MonsterTargetState target, out byte direction)
    { direction = 0; return AttackDirection; }
    public void ClearTarget(MonsterTargetState monster) => monster.Target = null;
    public void SetTargetPosition(MonsterTargetState monster, int x, int y) { monster.TargetX = x; monster.TargetY = y; }
    public void Attack(MonsterTargetState monster, MonsterTargetState target, byte direction) => AttackCount++;
    public void BreakHolySeizeMode(MonsterTargetState monster) { }
    public void ApplyPoison(MonsterTargetState target, int poisonType, int seconds, int power) { }
}

sealed class Mon2Runtime : IObjMon2Runtime
{
    public uint TickCount { get; set; }
    public bool MonstersIgnoreOfflinePlayers => true;
    public bool GuardIgnoresPlayerMonsters => false;
    public bool DisableGuardAttackPets { get; set; }
    public bool PetSleepControlledBySlave => false;
    public bool MoveGuardPicksItems => false;
    public bool CanMove(MonsterActor actor) => true;
    public bool AttackDirection { get; set; }
    public IReadOnlyList<MonsterActor?> Visible { get; set; } = Array.Empty<MonsterActor?>();
    public List<int> RefMessages { get; } = [];
    public int AreaAttackCount { get; private set; }
    public int AreaAttackPower { get; private set; }
    public IReadOnlyList<MonsterActor> AreaAttackTargets { get; private set; } = Array.Empty<MonsterActor>();
    public int AttackCount { get; private set; }
    public IReadOnlyList<MonsterActor?> VisibleActors(MonsterActor actor) => Visible;
    public bool GetAttackDirection(MonsterActor actor, MonsterActor target, out byte direction) { direction = 0; return AttackDirection; }
    public bool CanWalk(MonsterActor actor, MonsterPoint point, bool checkObjects) => true;
    public bool GetNextPosition(MonsterActor actor, MonsterPoint from, int direction, int steps, out MonsterPoint point) { point = from; return true; }
    public bool IsAllyGuild(MonsterGuild guild, MonsterGuild? other) => guild.IsAlly(other);
    public MonsterPoint GetBackPosition(MonsterActor actor) => actor.Position;
    public void SetTarget(MonsterActor actor, MonsterActor? target) => actor.Target = target;
    public void SetTargetPoint(MonsterActor actor, MonsterPoint point) => actor.TargetPosition = point;
    public void GotoTarget(MonsterActor actor) { }
    public void SearchTarget(MonsterActor actor) { }
    public void Wonder(MonsterActor actor) { }
    public void TurnTo(MonsterActor actor, int direction) { }
    public void MakeGhost(MonsterActor actor) { }
    public void SpaceMove(MonsterActor actor, string mapName, MonsterPoint point, int range) { }
    public void SendRef(MonsterActor actor, int message, int direction, MonsterPoint point, long value = 0, string text = "") => RefMessages.Add(message);
    public void SendDelay(MonsterActor actor, int message, int power, MonsterPoint point, MonsterActor? target, int delayMs) { }
    public void PerformAttack(MonsterActor actor, MonsterActor target, byte direction) => AttackCount++;
    public void PerformAreaAttack(MonsterActor actor, IReadOnlyList<MonsterActor> targets, int effectKind)
    { AreaAttackCount++; AreaAttackTargets = targets; AreaAttackPower = effectKind; }
    public void SpawnMonster(MonsterActor summoner, string monsterName, MonsterPoint position, MonsterActor? target) { }
    public void PickUpGuardItem(MonsterActor actor) { }
    public void MovePatrolStep(MonsterActor actor, MonsterPoint destination) { }
    public void SetMapFlag(MonsterActor actor, MonsterPoint point, bool blocked) { }
    public void SetActorTarget(MonsterActor actor, MonsterActor target) => actor.Target = target;
    public void AwardExperience(MonsterActor player, int experience, bool heroShare) { }
    public void BaseRun(MonsterActor actor) { }
    public void BaseStruck(MonsterActor actor, MonsterActor? hitter) { }
    public void BaseDie(MonsterActor actor) { }
    public void LogError(string message) { }
}

sealed class ObjectRuntimeStub : IObjectRuntime { }

sealed class PlayRuntime : IPlayObjectRuntime
{
    public List<string> InternalExperienceEvents { get; } = [];
    public int SystemKillMonsterExperienceMultiple => 1;
    public int HighLevel => int.MaxValue;
    public int HighLevelExperience { get; set; }
    public uint MaximumNormalLevel => uint.MaxValue;
    public uint MaximumInternalLevel { get; set; } = uint.MaxValue;
    public int InternalLevelLimit { get; set; } = int.MaxValue;
    public int MaximumLevelMode => 0;
    public int MaximumLevelUpsPerAward => 1;
    public bool ShareHeroExperienceSameMap => false;
    public bool HeroGetsAllExperience => false;
    public bool HumanGetsAllExperience => false;
    public int HeroNotKillMonsterExperienceRate => 0;
    public int HeroKillMonsterExperienceRate => 0;
    public bool MapExperienceRateEnabled => false;
    public int MapExperienceRate => 100;
    public int InternalKillMonsterExperienceRate => 100;
    public bool RecordPrivateMessages => false;
    public string UserNotOnlineMessage => string.Empty;
    public string CannotMessageNowMessage => string.Empty;
    public string DeniesWhisperMessage => string.Empty;
    public uint ApplyExperienceRate(uint amount) => amount;
    public uint GetRequiredExperience(TPlayObject player, uint nextLevel, bool internalCultivation) => uint.MaxValue;
    public TPlayObject? FindPlayer(string name) => null;
    public bool AreOnSameMap(TPlayObject left, TPlayObject right) => false;
    public bool IsDead(TPlayObject player) => false;
    public void RestoreLevelVitals(TPlayObject player, bool internalCultivation) { }
    public void AddBodyLuck(TPlayObject player, double amount) { }
    public void AddBeadExperience(TPlayObject player, uint amount, bool fromNpc) { }
    public void NotifyExperience(TPlayObject player, uint amount, bool internalCultivation)
    {
        if (internalCultivation) InternalExperienceEvents.Add($"notify:{amount}");
    }
    public void RunExperienceScript(TPlayObject player, string label) { }
    public void LogLevelChange(TPlayObject player, string category, uint oldLevel, uint newLevel)
    {
        if (category == "内功等级") InternalExperienceEvents.Add($"log:{oldLevel}:{newLevel}");
    }
    public void RecalculateLevelAbilities(TPlayObject player, bool isInternal)
    {
        if (isInternal) InternalExperienceEvents.Add("recalculate-internal");
    }
    public void RecalculateAbilities(TPlayObject player) { }
    public void SendLevelUpEffect(TPlayObject player) { }
    public void RefreshHealthAndSpell(TPlayObject player) { }
    public void ReportMissingMoney(TPlayObject player, string idOrName) { }
    public void SendMoneyChanged(TPlayObject player, string currencyName, int newBalance) { }
    public void SendSystemHint(TPlayObject player, string message) { }
    public void RecordPrivateMessage(string from, string to, string text) { }
    public void SendAutoReply(TPlayObject sender, TPlayObject recipient, string reply, bool showRecipientLevel) { }
    public void RouteWhisper(TPlayObject sender, TPlayObject recipient, string text, bool privileged) { }
    public void RouteWhisperMonitor(TPlayObject monitor, TPlayObject sender, TPlayObject recipient, string text, bool privileged) { }
}
