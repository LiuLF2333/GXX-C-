using System.Reflection;
using System.Runtime.CompilerServices;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + description);
}

var smart = (TSmartObject)RuntimeHelpers.GetUninitializedObject(typeof(TSmartObject));
var route = new[] { new SmartMovePoint(3, 4), new SmartMovePoint(5, 6) };
smart.m_MovePath = route;
smart.m_nMoveIndex = 1;
Check(smart.MovePath.Count == 2 && smart.MovePath[1] == new SmartMovePoint(5, 6),
    "legacy dynamic-array field and smart-object route view share one backing array");
Check(smart.MoveIndex == 1, "legacy path cursor aliases the smart-object cursor");
smart.m_boDuanJin = true;
smart.m_boCobwebWindingStatus = true;
Check(smart.IsDuanJin && smart.IsCobwebWindingStatus, "legacy movement status aliases share the existing smart-object flags");
Array.Resize(ref smart.m_MovePath, 0);
Check(smart.MovePath.Count == 0, "legacy SetLength-style reset clears the shared route");

Type playObject = typeof(TPlayObject);
foreach (string name in new[] { "m_btJob", "m_btAttatckMode", "m_btOldAttatckMode", "m_boDummyObject", "m_boAutoPickUpItem", "m_dwSearchTargetTick", "m_dwStruckTick", "m_boShopStall" })
    Check(playObject.GetField(name, BindingFlags.Instance | BindingFlags.Public) is not null ||
          playObject.GetProperty(name, BindingFlags.Instance | BindingFlags.Public) is not null,
        $"ObjDummy-required Delphi state member {name} is declared");

string gameRoot = FindGameRoot();
string delphiObjBase = File.ReadAllText(Path.Combine(gameRoot, "M2Engine", "ObjBase.pas"));
Check(delphiObjBase.Contains("m_dwMoveTimeTick := MyGetTickCount - LongWord(Random(3000));", StringComparison.Ordinal),
    "Delphi seeds the first movement tick with a random startup delay");
Check(delphiObjBase.Contains("m_dwHitTick := MyGetTickCount;", StringComparison.Ordinal),
    "Delphi seeds the first hit cooldown at construction");

var tickRuntime = new Runtime { CurrentTick = 100, RandomValue = 27 };
var actor = new TSmartObject(tickRuntime);
Check(tickRuntime.LastRandomBound == 3000,
    "smart-object construction asks the runtime for Delphi Random(3000)");
Check(actor.m_dwMoveTimeTick == 73,
    "smart-object construction delays initial movement by the sampled random interval");
Check(actor.m_dwHitTick == 100,
    "smart-object construction starts the initial hit cooldown at the current tick");

tickRuntime.CurrentTick = 10;
var wrappedActor = new TSmartObject(tickRuntime);
Check(wrappedActor.m_dwMoveTimeTick == unchecked(10u - 27u),
    "initial movement delay preserves DWORD wraparound near tick zero");
Check(wrappedActor.m_dwHitTick == 10,
    "initial hit tick follows the current clock after movement-tick seeding");

Console.WriteLine("Wave24 ObjDummy movement-state checks passed.");

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "M2Engine", "ObjBase.pas")))
            return directory.FullName;

    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

sealed class Runtime : TBaseObject.IObjectRuntime
{
    public uint CurrentTick { get; set; }
    public int RandomValue { get; set; }
    public int LastRandomBound { get; private set; }

    public int MaxLuckMaxPower => 10;
    public bool UseNewLuckAlgorithm => false;
    public bool Skill43LocksParalyze => false;
    public uint TickCount => CurrentTick;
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

    public int NextRandom(int exclusiveUpperBound)
    {
        LastRandomBound = exclusiveUpperBound;
        if (exclusiveUpperBound <= 0 || RandomValue < 0 || RandomValue >= exclusiveUpperBound)
            throw new ArgumentOutOfRangeException(nameof(exclusiveUpperBound));
        return RandomValue;
    }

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
