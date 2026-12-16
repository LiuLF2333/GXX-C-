using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string itemSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ItemEvent.pas"));
string actorSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjBase.pas"));
string actorProjection = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "BaseObjectLegacyState.cs"));
string port = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ItemEvent.cs"));
Check(itemSource.Contains("TBaseObject(m_OfBaseObject).m_boGhost", StringComparison.Ordinal) &&
      itemSource.Contains("TBaseObject(m_DropBaseObject).m_boGhost", StringComparison.Ordinal),
    "Delphi clears both owner references by reading the TBaseObject ghost field");
Check(actorSource.Contains("m_boGhost: Boolean", StringComparison.Ordinal) &&
      actorProjection.Contains("public bool m_boGhost", StringComparison.Ordinal),
    "the managed first-party actor projection exposes Delphi m_boGhost");
Check(port.Contains("TBaseObject actor => actor.m_boGhost", StringComparison.Ordinal),
    "the item port checks the first-party actor state in addition to its host interface");

var runtime = new Runtime { TickCount = 10 };
var item = new ItemObject(runtime)
{
    Environment = new Environment(),
    CanPickUpTick = 10,
    FloorItemCanPickUpTime = 100
};
var pickupOwner = new TPlayObject(new ActorRuntime());
var dropOwner = new TBaseObject(new ActorRuntime());
item.CanBePickedUpBy = pickupOwner;
item.DroppedBy = dropOwner;

item.Run();
Check(ReferenceEquals(item.CanBePickedUpBy, pickupOwner) && ReferenceEquals(item.DroppedBy, dropOwner),
    "living first-party actor references remain attached");

pickupOwner.m_boGhost = true;
Check(pickupOwner.IsGhost, "the staged player ghost alias is the same state read by ItemObject");
item.Run();
Check(item.CanBePickedUpBy is null && ReferenceEquals(item.DroppedBy, dropOwner),
    "a ghost pickup owner clears only the pickup-owner reference");

dropOwner.m_boGhost = true;
item.Run();
Check(item.DroppedBy is null, "a ghost dropper clears the dropped-by reference");

var interfaceOwner = new InterfaceOwner();
item.CanBePickedUpBy = interfaceOwner;
interfaceOwner.IsGhost = true;
item.Run();
Check(item.CanBePickedUpBy is null, "the explicit host owner-state contract remains supported");

var retainedOwner = new object();
item.CanBePickedUpBy = retainedOwner;
runtime.TickCount = 111;
item.Run();
Check(item.CanBePickedUpBy is null, "the owner-protection timeout still clears non-actor references");

Console.WriteLine("Item-event owner ghost checks passed.");

sealed class Runtime : IItemEventRuntime
{
    public uint TickCount { get; set; }
    public uint ClearDropOnFloorItemTime => uint.MaxValue;
    public uint FloorItemCanPickUpTime => 100;
    public IItemStandardRecord? GetStandardItem(ushort itemIndex) => null;
    public void LogItemDisappear(string mapName, int x, int y, string itemName, int makeIndex, string description) { }
    public void ReportItemManagerException(Exception exception) => throw exception;
}

sealed class ActorRuntime : TBaseObject.IObjectRuntime
{
    public int MaxLuckMaxPower => 10;
    public bool UseNewLuckAlgorithm => false;
    public bool Skill43LocksParalyze => false;
    public uint TickCount => 10;
    public int MaxChangeLevel => 1000;
    public int MaxLevel => 2000;
    public uint HeroMaxExpLevel => 1000;
    public uint PlayerMaxExpLevel => 1000;
    public uint PetMaxExpLevel => 100;
    public bool PetUsesFixedExp => false;
    public bool UseFixedExp => false;
    public uint HeroLevel1000FixedExp => 1_000_000;
    public uint BaseExp => 1;
    public uint AddExp => 1;
    public int PetAddExp => 1;
    public int PetBaseExp => 1;
    public int WalkMessageId => 1;
    public int NextRandom(int exclusiveUpperBound) => 0;
    public (int Width, int Height) GetMapSize(string mapName) => (20, 20);
    public uint NeedExp(uint level) => level;
    public uint HeroNeedExp(uint level) => level;
    public uint PetNeedExp(uint level) => level;
    public ushort MedicineLevelNeedExps(int level) => (ushort)level;
    public bool IsGamePet(TBaseObject obj) => false;
    public bool TryGetSmartCombat(TBaseObject obj, out TBaseObject.SmartCombatState state) { state = null!; return false; }
    public bool CanWalk(TBaseObject obj, int x, int y, bool allowOccupied) => true;
    public bool CanRun(TBaseObject obj, int fromX, int fromY, int toX, int toY) => true;
    public bool CanRunDirection(TBaseObject obj, int direction) => true;
    public bool CanUseParalysisAid(byte actionType) => false;
    public bool ShouldResistParalysis(TBaseObject obj) => false;
    public int CalculateCharacterStatus(TBaseObject obj) => 0;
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

sealed class Environment : IItemEnvironment
{
    public bool IsInstanceMap => false;
    public bool IsInstanceMapCreated => true;
    public string MapName => "fixture";
    public bool DeleteFromMap(int x, int y, ItemObject item) => true;
}

sealed class InterfaceOwner : IItemOwnerState
{
    public bool IsGhost { get; set; }
}
