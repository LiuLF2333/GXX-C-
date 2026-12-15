using GameOfGeeM2.CSharp.M2Engine;

CheckOrdinaryAboveCapUsesConfiguredGrowth();
CheckFixedAndHeroSchedulesRemainIntact();
CheckPetSchedulesRemainIntact();
Console.WriteLine("Port 084 GetLevelExp checks passed.");

static void CheckOrdinaryAboveCapUsesConfiguredGrowth()
{
    var runtime = new FakeRuntime { BaseExp = 100, AddExp = 25 };
    var monster = new TBaseObject(runtime) { Race = TBaseObject.RaceMonster };
    var player = new TBaseObject(runtime) { Race = TBaseObject.RacePlayer };
    Check(monster.GetLevelExp(103) == 175, "ordinary non-fixed level growth uses configured base plus add exp");
    Check(player.GetLevelExp(102) == 150, "non-fixed player growth uses the same configured base/add values");
}

static void CheckFixedAndHeroSchedulesRemainIntact()
{
    var runtime = new FakeRuntime { UseFixedExp = true };
    var monster = new TBaseObject(runtime) { Race = TBaseObject.RaceMonster };
    var player = new TBaseObject(runtime) { Race = TBaseObject.RacePlayer };
    var hero = new TBaseObject(runtime) { Race = TBaseObject.RaceHero };
    Check(monster.GetLevelExp(102) == 20_012_000, "fixed ordinary schedule adds ten million per level above cap");
    Check(player.GetLevelExp(102) == 60_000_000, "fixed player schedule starts from player table maximum");
    Check(hero.GetLevelExp(102) == 12_246, "hero schedule uses its dedicated configured post-cap increment");
}

static void CheckPetSchedulesRemainIntact()
{
    var runtime = new FakeRuntime { IsPet = true, PetBaseExp = 55, PetAddExp = 17 };
    var pet = new TBaseObject(runtime);
    Check(pet.GetLevelExp(103) == 106, "non-fixed pet schedule uses configured pet base/add values");
    runtime.PetUsesFixedExp = true;
    Check(pet.GetLevelExp(102) == 60_000_000, "fixed pet schedule uses pet table maximum and ten million increment");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class FakeRuntime : TBaseObject.IObjectRuntime
{
    public int MaxLuckMaxPower => 10;
    public bool UseNewLuckAlgorithm => false;
    public bool Skill43LocksParalyze => false;
    public uint TickCount => 0;
    public int MaxChangeLevel => 100;
    public int MaxLevel => 1000;
    public uint HeroMaxExpLevel => 100;
    public uint PlayerMaxExpLevel => 100;
    public uint PetMaxExpLevel => 100;
    public bool PetUsesFixedExp { get; set; }
    public bool UseFixedExp { get; init; }
    public uint HeroLevel1000FixedExp => 123;
    public uint BaseExp { get; init; }
    public uint AddExp { get; init; }
    public int PetAddExp { get; init; }
    public int PetBaseExp { get; init; }
    public int WalkMessageId => 0;
    public bool IsPet { get; init; }
    public int NextRandom(int exclusiveUpperBound) => 0;
    public (int Width, int Height) GetMapSize(string mapName) => (10, 10);
    public uint NeedExp(uint level) => level == PlayerMaxExpLevel ? 40_000_000 : level;
    public uint HeroNeedExp(uint level) => level == HeroMaxExpLevel ? 12_000 : level;
    public uint PetNeedExp(uint level) => level == PetMaxExpLevel ? 40_000_000 : level;
    public ushort MedicineLevelNeedExps(int level) => 0;
    public bool IsGamePet(TBaseObject obj) => IsPet;
    public bool TryGetSmartCombat(TBaseObject obj, out TBaseObject.SmartCombatState state) { state = null!; return false; }
    public bool CanWalk(TBaseObject obj, int x, int y, bool allowOccupied) => true;
    public bool CanRun(TBaseObject obj, int fromX, int fromY, int toX, int toY) => true;
    public bool CanRunDirection(TBaseObject obj, int direction) => true;
    public bool CanUseParalysisAid(byte actionType) => true;
    public bool ShouldResistParalysis(TBaseObject obj) => false;
    public int CalculateCharacterStatus(TBaseObject obj) => obj.CharacterStatus;
    public int GetAttackPowerMax(TBaseObject obj, int power) => power;
    public void OnGreenPoisonApplied(TBaseObject obj, int damagePoint) { }
    public void OnStatusChanged(TBaseObject obj) { }
    public void OnPoisonApplied(TBaseObject obj, int poisonType, int timeSeconds, int point) { }
    public bool SendWalkMessage(TBaseObject obj, int messageId) => true;
    public bool CanMoveOnSafeTile(TBaseObject obj, int x, int y) => true;
    public bool MoveTo(TBaseObject obj, int fromX, int fromY, int toX, int toY, bool allowOccupied) => true;
    public void RemoveFromMap(TBaseObject obj, int x, int y) { }
    public void AddToMap(TBaseObject obj, int x, int y) { }
    public void OnSuccessfulWalk(TBaseObject obj) { }
    public bool TryAddToMap(TBaseObject obj) => true;
    public void AddBodyLuck(TBaseObject obj, double amount) { }
    public bool IsProperTarget(TBaseObject source, TBaseObject target) => true;
    public bool RunTo(TBaseObject obj, int direction, bool allowOccupied) => true;
    public void RunObject(TBaseObject obj) { }
    public bool StartPickUpItem(TBaseObject obj, bool isPickPlayerDrop, bool isPickPlayerScatter, uint scatterToPickTime, bool moveToItem) => true;
    public bool CanMove(TBaseObject obj) => true;
    public void TurnTo(TBaseObject obj, int direction) { }
}
