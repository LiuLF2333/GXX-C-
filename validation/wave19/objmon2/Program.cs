using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// ObjMon2.pas:TStickMonster.AttackTarget compares m_TargetCret.m_PEnvir to
// m_PEnvir by object identity. Equal map names do not make different map objects
// interchangeable, and the same map object remains equal despite a changed label.
var mapA = new object();
var mapB = new object();
var runtime = new RuntimeProbe { AttackDirection = false };
var state = new MonsterActor { MapName = "map", MapIdentity = mapA };
var target = new MonsterActor { MapName = "map", MapIdentity = mapB, Position = new MonsterPoint(7, 9) };
state.Target = target;
Check(!new TStickMonster(runtime, state).AttackTarget(), "failed direction scan remains false");
Check(runtime.TargetPointCalls == 0 && runtime.SetTargetCalls == 1 && state.Target is null,
    "same map label with different map identity clears target rather than aiming at it");

runtime = new RuntimeProbe { AttackDirection = false };
state = new MonsterActor { MapName = "old-label", MapIdentity = mapA };
target = new MonsterActor { MapName = "new-label", MapIdentity = mapA, Position = new MonsterPoint(7, 9) };
state.Target = target;
Check(!new TStickMonster(runtime, state).AttackTarget(), "same-map failed direction scan remains false");
Check(runtime.TargetPointCalls == 1 && runtime.SetTargetCalls == 0 && state.TargetPosition == target.Position,
    "same map identity keeps target and updates its target point despite differing labels");

Console.WriteLine("ObjMon2 map identity checks passed.");

sealed class RuntimeProbe : IObjMon2Runtime
{
    public uint TickCount => 0;
    public bool MonstersIgnoreOfflinePlayers => false;
    public bool GuardIgnoresPlayerMonsters => false;
    public bool DisableGuardAttackPets => false;
    public bool PetSleepControlledBySlave => false;
    public bool MoveGuardPicksItems => false;
    public bool AttackDirection { get; init; }
    public int TargetPointCalls { get; private set; }
    public int SetTargetCalls { get; private set; }
    public bool CanMove(MonsterActor actor) => false;
    public IReadOnlyList<MonsterActor?> VisibleActors(MonsterActor actor) => Array.Empty<MonsterActor?>();
    public bool GetAttackDirection(MonsterActor actor, MonsterActor target, out byte direction) { direction = 0; return AttackDirection; }
    public bool CanWalk(MonsterActor actor, MonsterPoint point, bool checkObjects) => true;
    public bool GetNextPosition(MonsterActor actor, MonsterPoint from, int direction, int steps, out MonsterPoint point) { point = from; return true; }
    public bool IsAllyGuild(MonsterGuild guild, MonsterGuild? other) => false;
    public MonsterPoint GetBackPosition(MonsterActor actor) => actor.Position;
    public void SetTarget(MonsterActor actor, MonsterActor? target) { SetTargetCalls++; actor.Target = target; }
    public void SetTargetPoint(MonsterActor actor, MonsterPoint point) { TargetPointCalls++; actor.TargetPosition = point; }
    public void GotoTarget(MonsterActor actor) { }
    public void SearchTarget(MonsterActor actor) { }
    public void Wonder(MonsterActor actor) { }
    public void TurnTo(MonsterActor actor, int direction) { }
    public void MakeGhost(MonsterActor actor) { }
    public void SpaceMove(MonsterActor actor, string mapName, MonsterPoint point, int range) { }
    public void SendRef(MonsterActor actor, int message, int direction, MonsterPoint point, long value = 0, string text = "") { }
    public void SendDelay(MonsterActor actor, int message, int power, MonsterPoint point, MonsterActor? target, int delayMs) { }
    public void PerformAttack(MonsterActor actor, MonsterActor target, byte direction) { }
    public void PerformAreaAttack(MonsterActor actor, IReadOnlyList<MonsterActor> targets, int effectKind) { }
    public void SpawnMonster(MonsterActor summoner, string monsterName, MonsterPoint position, MonsterActor? target) { }
    public void PickUpGuardItem(MonsterActor actor) { }
    public void MovePatrolStep(MonsterActor actor, MonsterPoint destination) { }
    public void SetMapFlag(MonsterActor actor, MonsterPoint point, bool blocked) { }
    public void SetActorTarget(MonsterActor actor, MonsterActor target) { }
    public void AwardExperience(MonsterActor player, int experience, bool heroShare) { }
    public void BaseRun(MonsterActor actor) { }
    public void BaseStruck(MonsterActor actor, MonsterActor? hitter) { }
    public void BaseDie(MonsterActor actor) { }
    public void LogError(string message) { }
}
