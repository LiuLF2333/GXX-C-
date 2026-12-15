using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjBase.pas"));
int start = pas.IndexOf("procedure TBaseObject.SetTargetCreat", StringComparison.Ordinal);
int end = pas.IndexOf("procedure TBaseObject.DelTargetCreat", start, StringComparison.Ordinal);
Check(start >= 0 && end > start, "Delphi SetTargetCreat source is present");
string setSource = pas[start..end];
Check(setSource.Contains("SameText(BaseObject.m_sCharName, m_sAttackTargetName)", StringComparison.Ordinal), "Delphi named target guard");
Check(setSource.Contains("BaseObject.m_boDeath", StringComparison.Ordinal) && setSource.Contains("BaseObject.m_boGhost", StringComparison.Ordinal), "Delphi dead/ghost guards");
Check(setSource.Contains("m_dwTargetFocusTick := MyGetTickCount()", StringComparison.Ordinal) && setSource.Contains("m_dwSetTargetCretTick := MyGetTickCount", StringComparison.Ordinal), "Delphi two target tick samples");
Check(pas[end..].IndexOf("m_TargetCret := nil", StringComparison.Ordinal) >= 0, "Delphi delete clears current target");

var runtime = new Runtime();
var actor = new TBaseObject(runtime) { m_sCharName = "Hunter", m_sAttackTargetName = "Mob" };
var directOwner = new TBaseObject(runtime) { m_sCharName = "DirectOwner" };
var rootOwner = new TBaseObject(runtime) { m_sCharName = "RootOwner" };
var nested = new TBaseObject(runtime) { m_sCharName = "Nested" };
nested.m_Master = directOwner;
directOwner.m_Master = rootOwner;
Check(ReferenceEquals(nested.m_Master, directOwner), "m_Master exposes the direct owner link");
Check(ReferenceEquals(nested.Master, rootOwner), "Master resolves the root owner through nested summons");
var allowed = new TBaseObject(runtime) { m_sCharName = "mob" };
actor.SetTargetCreat(allowed);
Check(ReferenceEquals(actor.m_TargetCret, allowed), "ASCII case-insensitive named target is accepted");
Check(actor.m_dwTargetFocusTick == 40 && actor.m_dwSetTargetCretTick == 41, "target focus and set ticks are sampled separately");
var unchanged = new TBaseObject(runtime) { m_sCharName = "Other" };
actor.SetTargetCreat(unchanged);
Check(ReferenceEquals(actor.m_TargetCret, allowed), "named-target mismatch preserves existing target");
actor.DelTargetCreat();
Check(actor.m_TargetCret is null, "delete clears target");
actor.m_sAttackTargetName = string.Empty;
var dead = new TBaseObject(runtime) { m_sCharName = "dead", m_boDeath = true };
actor.SetTargetCreat(dead);
Check(actor.m_TargetCret is null, "dead target is rejected");
var ghost = new TBaseObject(runtime) { m_sCharName = "ghost", m_boGhost = true };
actor.SetTargetCreat(ghost);
Check(actor.m_TargetCret is null, "ghost target is rejected");
var self = new TBaseObject(runtime);
self.SetTargetCreat(self);
Check(ReferenceEquals(self.m_TargetCret, self), "Delphi self-target call preserves current target state");

Console.WriteLine("Wave24 target policy checks passed.");

sealed class TPlayObject : TBaseObject
{
    public TPlayObject(TBaseObject.IObjectRuntime runtime) : base(runtime) { }
    public bool IsGhost { get; set; }
}

sealed class Runtime : TBaseObject.IObjectRuntime
{
    private uint _tick = 40;
    public int MaxLuckMaxPower => 10;
    public bool UseNewLuckAlgorithm => false;
    public bool Skill43LocksParalyze => false;
    public uint TickCount => _tick++;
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
