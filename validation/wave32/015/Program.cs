using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var runtime = new RuntimeProbe { CanMoveResult = true, TickCount = 100 };
var target = new MonsterActor { Position = new MonsterPoint(1, 1) };
var attackingState = new MonsterActor
{
    FixedHideMode = false,
    WalkTick = 0,
    WalkSpeed = 0,
    WalkDelay = 0,
    HitTick = 0,
    NextHitTime = 0,
    Position = new MonsterPoint(0, 0),
    Target = target
};
var attackingMonster = new TStickMonster(runtime, attackingState);
attackingState.FixedHideMode = false;
attackingMonster.Run();
Check(runtime.AttackCalls == 1, "successful attack path reached the attack runtime once");
Check(runtime.BaseRunCalls == 1, "successful attack path calls base Run exactly once");

runtime = new RuntimeProbe { CanMoveResult = false, TickCount = 100 };
new TStickMonster(runtime).Run();
Check(runtime.BaseRunCalls == 1, "ordinary path calls base Run exactly once");

Console.WriteLine("ObjMon2 stick monster BaseRun checks passed.");

sealed class RuntimeProbe : IObjMon2Runtime
{
    public uint TickCount { get; init; }
    public bool CanMoveResult { get; init; }
    public int BaseRunCalls { get; private set; }
    public int AttackCalls { get; private set; }
    public bool MonstersIgnoreOfflinePlayers => false;
    public bool GuardIgnoresPlayerMonsters => false;
    public bool DisableGuardAttackPets => false;
    public bool PetSleepControlledBySlave => false;
    public bool MoveGuardPicksItems => false;
    public bool CanMove(MonsterActor actor) => CanMoveResult;
    public IReadOnlyList<MonsterActor?> VisibleActors(MonsterActor actor) => Array.Empty<MonsterActor?>();
    public bool GetAttackDirection(MonsterActor actor, MonsterActor target, out byte direction) { direction = 0; return true; }
    public bool CanWalk(MonsterActor actor, MonsterPoint point, bool checkObjects) => true;
    public bool GetNextPosition(MonsterActor actor, MonsterPoint from, int direction, int steps, out MonsterPoint point) { point = from; return true; }
    public bool IsAllyGuild(MonsterGuild guild, MonsterGuild? other) => false;
    public MonsterPoint GetBackPosition(MonsterActor actor) => actor.Position;
    public void SetTarget(MonsterActor actor, MonsterActor? target) => actor.Target = target;
    public void SetTargetPoint(MonsterActor actor, MonsterPoint point) => actor.TargetPosition = point;
    public void GotoTarget(MonsterActor actor) { }
    public void SearchTarget(MonsterActor actor) { }
    public void Wonder(MonsterActor actor) { }
    public void TurnTo(MonsterActor actor, int direction) { }
    public void MakeGhost(MonsterActor actor) { }
    public void SpaceMove(MonsterActor actor, string mapName, MonsterPoint point, int range) { }
    public void SendRef(MonsterActor actor, int message, int direction, MonsterPoint point, long value = 0, string text = "") { }
    public void SendDelay(MonsterActor actor, int message, int power, MonsterPoint point, MonsterActor? target, int delayMs) { }
    public void PerformAttack(MonsterActor actor, MonsterActor target, byte direction) => AttackCalls++;
    public void PerformAreaAttack(MonsterActor actor, IReadOnlyList<MonsterActor> targets, int effectKind) { }
    public void SpawnMonster(MonsterActor summoner, string monsterName, MonsterPoint position, MonsterActor? target) { }
    public void PickUpGuardItem(MonsterActor actor) { }
    public void MovePatrolStep(MonsterActor actor, MonsterPoint destination) { }
    public void SetMapFlag(MonsterActor actor, MonsterPoint point, bool blocked) { }
    public void SetActorTarget(MonsterActor actor, MonsterActor target) { }
    public void AwardExperience(MonsterActor player, int experience, bool heroShare) { }
    public void BaseRun(MonsterActor actor) => BaseRunCalls++;
    public void BaseStruck(MonsterActor actor, MonsterActor? hitter) { }
    public void BaseDie(MonsterActor actor) { }
    public void LogError(string message) { }
}
