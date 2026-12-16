using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

// Source assertion ties the case to Delphi's explicit extended-hide guard in WalkTo.
string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjBase.pas"));
int walkStart = pascal.IndexOf("function TBaseObject.WalkTo(", StringComparison.Ordinal);
Check(walkStart >= 0, "Delphi WalkTo exists");
int walkEnd = pascal.IndexOf("function TBaseObject.IsEnoughBag", walkStart, StringComparison.Ordinal);
string walkSource = pascal[walkStart..walkEnd];
Check(walkSource.Contains("TSmartObject(Self).m_nHideModeEx = 0", StringComparison.Ordinal),
    "Delphi only cancels hiding when extended hide timestamp is zero");

var runtime = new Runtime();
var defaults = new TBaseObject(runtime);
Check(defaults.Direction == TBaseObject.DirectionDown,
    "constructor direction matches Delphi m_btDirection default");
Check(defaults.Dc1 == 0 && defaults.Dc2 == 0,
    "effective attack values start at zero like Delphi m_WAbil");

var extended = new TBaseObject(runtime)
{
    MapName = "test", X = 2, Y = 2, Direction = TBaseObject.DirectionRight,
    Race = TBaseObject.RacePlayer, IsTransparent = true, IsHidden = true, IsExtendedHidden = true
};
Check(extended.MakePoison(TBaseObject.StateTransparent, 30, 0), "transparent status initializes");
Check(extended.WalkTo(TBaseObject.DirectionRight, allowOccupied: false), "extended-hidden player walks");
Check(extended.IsHidden && extended.GetStatusSeconds(TBaseObject.StateTransparent) == 30,
    "extended hide survives movement");

var ordinary = new TBaseObject(runtime)
{
    MapName = "test", X = 2, Y = 2, Direction = TBaseObject.DirectionRight,
    Race = TBaseObject.RacePlayer, IsTransparent = true, IsHidden = true
};
Check(ordinary.MakePoison(TBaseObject.StateTransparent, 30, 0), "ordinary transparent status initializes");
Check(ordinary.WalkTo(TBaseObject.DirectionRight, allowOccupied: false), "ordinary hidden player walks");
Check(!ordinary.IsHidden && ordinary.GetStatusSeconds(TBaseObject.StateTransparent) == 0,
    "ordinary transparent hide is canceled after movement");

Console.WriteLine("ObjBase extended-hide movement checks passed.");

sealed class Runtime : TBaseObject.IObjectRuntime
{
    public int MaxLuckMaxPower => 10;
    public bool UseNewLuckAlgorithm => false;
    public bool Skill43LocksParalyze => false;
    public uint TickCount => 123;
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
