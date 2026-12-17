using System.Globalization;
using GameOfGeeM2.CSharp.M2Engine;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void CheckThrows<TException>(Action action, string message)
    where TException : Exception
{
    try
    {
        action();
    }
    catch (Exception exception)
    {
        if (exception is TException) return;
        throw new InvalidOperationException(
            $"{message}: expected {typeof(TException).Name}, got {exception.GetType().Name}", exception);
    }

    throw new InvalidOperationException($"{message}: no exception was thrown");
}

static void CheckSequence(RecordingRuntime runtime, string context, params string[] expected)
{
    if (runtime.Events.SequenceEqual(expected, StringComparer.Ordinal)) return;
    throw new InvalidOperationException(
        $"{context}: expected [{string.Join(", ", expected)}], observed [{string.Join(", ", runtime.Events)}]");
}

static string NormalizeText(string value) =>
    value.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

static string Slice(string source, string startMarker, string endMarker)
{
    int start = source.IndexOf(startMarker, StringComparison.Ordinal);
    Check(start >= 0, $"missing source marker: {startMarker}");
    int end = source.IndexOf(endMarker, start + startMarker.Length, StringComparison.Ordinal);
    Check(end > start, $"missing source end marker after '{startMarker}': {endMarker}");
    return source[start..end];
}

static void CheckPoint((int X, int Y) actual, (int X, int Y) expected, string message)
{
    Check(actual == expected, $"{message}: expected {expected}, got {actual}");
}

string baseDirectory = AppContext.BaseDirectory;

VerifySourceAnchors(baseDirectory);
VerifyConstantsAndConstruction();
VerifyCoordinatesAndArithmetic();
VerifyStatusSemantics();
VerifyOwnerAndTargetPolicy();
VerifyWalkSemantics();
VerifyInitializeAndHostContracts();

Console.WriteLine(
    "Wave 39/034 ObjBase lifecycle/state checks passed " +
    "(source anchors, Race/status constants, Owner guards, Word status storage, " +
    "walk rollback/hide matrix, Initialize order, overflow boundaries, TSmartObject derivation).");

static void VerifySourceAnchors(string baseDirectory)
{
    string objBase = NormalizeText(File.ReadAllText(Path.Combine(baseDirectory, "ObjBase.pas")));
    string grobal2 = NormalizeText(File.ReadAllText(Path.Combine(baseDirectory, "Grobal2.pas")));
    string compilerConfig = NormalizeText(File.ReadAllText(Path.Combine(baseDirectory, "M2Server.cfg")));

    Check(compilerConfig.Contains("-$Q-", StringComparison.Ordinal) &&
          compilerConfig.Contains("-$R-", StringComparison.Ordinal),
        "M2Server.cfg disables overflow and range checking");
    Check(grobal2.Contains("MAX_STATUS_ATTR = 18;", StringComparison.Ordinal) &&
          grobal2.Contains("TStatusTime = array [0 .. MAX_STATUS_ATTR - 1] of Word;", StringComparison.Ordinal),
        "Delphi status storage is 18 Word entries");
    Check(grobal2.Contains("RC_PLAYOBJECT = 0;", StringComparison.Ordinal) &&
          grobal2.Contains("RC_HEROOBJECT = 1;", StringComparison.Ordinal) &&
          grobal2.Contains("RC_ANIMAL = 50;", StringComparison.Ordinal) &&
          grobal2.Contains("RC_MONSTER = 80;", StringComparison.Ordinal) &&
          grobal2.Contains("RC_PLAYMOSTER = 150;", StringComparison.Ordinal),
        "Grobal2 race identifiers are anchored");
    Check(objBase.Contains("m_btRaceServer := RC_ANIMAL;", StringComparison.Ordinal),
        "Delphi TBaseObject constructor seeds the animal race");

    string walkTo = Slice(objBase, "function TBaseObject.WalkTo(", "function TBaseObject.IsEnoughBag");
    int walkRaceGuard = walkTo.IndexOf(
        "if (m_btRaceServer in [RC_PLAYOBJECT, RC_HEROOBJECT]) then", StringComparison.Ordinal);
    int walkExtendedGuard = walkTo.IndexOf("TSmartObject(Self).m_nHideModeEx = 0", StringComparison.Ordinal);
    int walkTransparent = walkTo.IndexOf(
        "m_wStatusTimeArr[STATE_TRANSPARENT", StringComparison.Ordinal);
    Check(walkRaceGuard >= 0 && walkExtendedGuard > walkRaceGuard && walkTransparent > walkExtendedGuard,
        "Delphi WalkTo applies the extended-hide guard only to players and heroes");

    string isProperTarget = Slice(
        objBase, "function TBaseObject.IsProperTarget(", "function TBaseObject.IsProperTargetSKILL_71");
    int nullSelfGuard = isProperTarget.IndexOf(
        "if (BaseObject = nil) or (BaseObject = Self) then", StringComparison.Ordinal);
    int masterGuard = isProperTarget.IndexOf(
        "if (Master <> nil) and (Master = BaseObject) then", StringComparison.Ordinal);
    int slaveHumanGuard = isProperTarget.IndexOf(
        "if (m_nSlaveAttackHumPowerRate = 0) and (Master <> nil) and " +
        "(BaseObject.m_btRaceServer = RC_PLAYOBJECT) then", StringComparison.Ordinal);
    int attackTargetCall = isProperTarget.IndexOf(
        "Result := IsAttackTarget(BaseObject);", StringComparison.Ordinal);
    Check(nullSelfGuard >= 0 && masterGuard > nullSelfGuard &&
          slaveHumanGuard > masterGuard && attackTargetCall > slaveHumanGuard,
        "Delphi IsProperTarget rejects null/self, resolved master, and zero-rate slave human targets before attack policy");

    string getNextDamage = Slice(
        objBase, "function TBaseObject.GetNextDamage(", "function TBaseObject.GetAttackPower(): Integer;");
    Check(getNextDamage.Contains("if I64 >= High(Integer) then", StringComparison.Ordinal) &&
          getNextDamage.Contains("Result := High(Integer)", StringComparison.Ordinal) &&
          getNextDamage.Contains("Result := I64;", StringComparison.Ordinal) &&
          !getNextDamage.Contains("Low(Integer)", StringComparison.Ordinal) &&
          getNextDamage.Contains("m_nNextDamageRate := 100;", StringComparison.Ordinal),
        "Delphi GetNextDamage caps only High(Integer) before unchecked Integer narrowing");

    string makePoison = Slice(objBase, "function TBaseObject.MakePosion(", "function TBaseObject.MakeFrozen(");
    Check(makePoison.Contains("nTime := Max(0, nTime);", StringComparison.Ordinal) &&
          makePoison.Contains("if nType < MAX_STATUS_ATTR then", StringComparison.Ordinal) &&
          makePoison.Contains("m_wStatusTimeArr[nType] < nTime", StringComparison.Ordinal) &&
          makePoison.Contains("m_wStatusTimeArr[nType] := nTime;", StringComparison.Ordinal) &&
          makePoison.Contains("m_dwStatusArrTick[nType] := MyGetTickCount();", StringComparison.Ordinal),
        "Delphi MakePosion compares Integer time before assigning it to Word status storage");

    string makeFrozen = Slice(objBase, "function TBaseObject.MakeFrozen(", "function TBaseObject.MakePosionEx(");
    Check(makeFrozen.Contains("nTime := Max(0, nTime);", StringComparison.Ordinal) &&
          makeFrozen.Contains("m_wStatusTimeArr[STATE_FROZEN] < nTime", StringComparison.Ordinal) &&
          makeFrozen.Contains("m_wStatusTimeArr[STATE_FROZEN] := nTime;", StringComparison.Ordinal) &&
          makeFrozen.Contains("m_dwStatusArrTick[STATE_FROZEN] := MyGetTickCount();", StringComparison.Ordinal),
        "Delphi MakeFrozen has the same Word assignment semantics");

    string initialize = Slice(
        objBase, "procedure TBaseObject.Initialize;", "procedure TBaseObject.LoadSayMsg();");
    int initializeFail = initialize.IndexOf("m_boAddtoMapFail := True;", StringComparison.Ordinal);
    int initializeWalkAdd = initialize.IndexOf(
        "if m_PEnvir.CanWalk(m_nCurrX, m_nCurrY, True) and AddToMap() then", StringComparison.Ordinal);
    int initializeSuccess = initialize.IndexOf("m_boAddtoMapFail := False;", StringComparison.Ordinal);
    int initializeStatus = initialize.IndexOf("m_nCharStatus := GetCharStatus();", StringComparison.Ordinal);
    int initializeLuck = initialize.IndexOf("AddBodyLuck(0);", StringComparison.Ordinal);
    int initializeSay = initialize.IndexOf("LoadSayMsg();", StringComparison.Ordinal);
    Check(initializeFail >= 0 && initializeWalkAdd > initializeFail &&
          initializeSuccess > initializeWalkAdd && initializeStatus > initializeSuccess &&
          initializeLuck > initializeStatus && initializeSay > initializeLuck,
        "Delphi Initialize ordering is map failure flag, walk/add, status, body luck, then say-list setup");

    string canMove = Slice(
        objBase,
        "function TBaseObject.CanMove(nX, nY: Integer; boFlag: Boolean): Boolean;",
        "function TBaseObject.CanRun(nCurrX, nCurrY, nX, nY: Integer): Boolean;");
    Check(canMove.Contains("Abs(m_nCurrX - nX) <= 1", StringComparison.Ordinal) &&
          canMove.Contains("Abs(nCurrX - nX) <= 1", StringComparison.Ordinal),
        "Delphi CanMove overloads use wrapping distance arithmetic");

    string attackPower = Slice(
        objBase,
        "function TBaseObject.GetAttackPower(): Integer;",
        "constructor TSmartObject.Create();");
    Check(attackPower.Contains("Max(0, -m_nLuck)", StringComparison.Ordinal) &&
          attackPower.Contains("Abs(m_nLuck)", StringComparison.Ordinal),
        "Delphi GetAttackPower negates and absolutes Integer luck with overflow checking disabled");
}

static void VerifyConstantsAndConstruction()
{
    Check(TBaseObject.RacePlayer == 0 &&
          TBaseObject.RaceHero == 1 &&
          TBaseObject.RaceAnimal == 50 &&
          TBaseObject.RaceMonster == 80 &&
          TBaseObject.RacePlayerMonster == 150,
        "race constants match Common/Grobal2.pas");
    Check(TBaseObject.MaximumStatusAttributes == 18 &&
          TBaseObject.PoisonStone == 5 &&
          TBaseObject.StateTransparent == 8 &&
          TBaseObject.StateFrozen == 12 &&
          TBaseObject.StateContinuousMagicLock == 15,
        "status constants match Delphi declarations");

    var runtime = new RecordingRuntime();
    CheckThrows<ArgumentNullException>(
        () => _ = new TBaseObject(null!), "null runtime is rejected");

    foreach (int invalidCount in new[] { int.MinValue, -1, 0, 1, TBaseObject.MaximumStatusAttributes - 1 })
    {
        CheckThrows<ArgumentOutOfRangeException>(
            () => _ = new TBaseObject(runtime, invalidCount),
            $"status capacity {invalidCount} is rejected");
    }

    var minimum = new TBaseObject(runtime, TBaseObject.MaximumStatusAttributes);
    Check(minimum.StatusCount == TBaseObject.MaximumStatusAttributes,
        "minimum supported status array has 18 entries");
    Check(minimum.CanMove(),
        "18-entry status array safely supports fixed status-index checks");
    Check(minimum.MakePoison(TBaseObject.MaximumStatusAttributes - 1, 1, 0) &&
          minimum.GetStatusSeconds(TBaseObject.MaximumStatusAttributes - 1) == 1,
        "last valid status index 17 is writable");

    var defaults = new TBaseObject(runtime);
    Check(defaults.StatusCount >= TBaseObject.MaximumStatusAttributes,
        "default construction retains at least the required status capacity");
}

static void VerifyCoordinatesAndArithmetic()
{
    var runtime = new RecordingRuntime { MapWidth = 20, MapHeight = 20 };
    var actor = new TBaseObject(runtime)
    {
        MapName = "test",
        X = 0,
        Y = 0,
        Direction = TBaseObject.DirectionUp
    };

    CheckPoint(actor.GetFrontPosition(), (0, 0), "top edge blocks upward step");
    CheckPoint(actor.GetFrontPosition(19, 19, TBaseObject.DirectionDownRight), (19, 19),
        "bottom-right corner blocks diagonal step atomically");
    CheckPoint(actor.GetFrontPosition(20, 5, TBaseObject.DirectionDown), (20, 6),
        "only the approached edge is checked for an out-of-map origin");
    CheckPoint(actor.GetFrontPosition(4, 4, 8), (4, 4), "unknown direction leaves coordinates unchanged");
    CheckPoint(actor.GetFrontPosition(0, 0, TBaseObject.DirectionUpRight), (0, 0),
        "blocked diagonal component prevents both axes from moving");

    var backActor = new TBaseObject(runtime)
    {
        MapName = "test",
        X = 5,
        Y = 5,
        Direction = TBaseObject.DirectionDown
    };
    Check(backActor.TryGetBackPosition(out int backX, out int backY) && backX == 5 && backY == 4,
        "default back position reverses direction with step one");
    Check(backActor.TryGetBackPosition(TBaseObject.DirectionRight, 5, 5, 3, out int stepX, out int stepY) &&
          stepX == 2 && stepY == 5,
        "step overload applies source step arithmetic");
    Check(!backActor.TryGetBackPosition(TBaseObject.DirectionRight, 5, 5, 0, out int zeroX, out int zeroY) &&
          zeroX == 5 && zeroY == 5,
        "zero step rejects and preserves source coordinates");

    runtime.ClearEvents();
    Check(actor.CanMove(1, 1, true), "adjacent CanMove succeeds through walk contract");
    CheckSequence(runtime, "adjacent CanMove routing", "CanWalk(1,1,True)");

    runtime.ClearEvents();
    Check(actor.CanMove(2, 0, false), "non-adjacent CanMove delegates to run");
    CheckSequence(runtime, "far CanMove routing", "CanRun(0,0,2,0)");

    runtime.ClearEvents();
    Check(actor.CanMove(100, 100, 101, 101, true),
        "explicit-origin CanMove routes adjacent coordinates to walk");
    CheckSequence(runtime, "explicit-origin adjacent routing", "CanWalk(101,101,True)");

    runtime.ClearEvents();
    Check(actor.CanMove(100, 100, 103, 100, false),
        "explicit-origin CanMove routes distant coordinates to run with supplied origin");
    CheckSequence(runtime, "explicit-origin far routing", "CanRun(100,100,103,100)");

    runtime.ClearEvents();
    Check(actor.CanMove(int.MinValue, 0, false),
        "wrapped Int32.MinValue coordinate distance does not throw in member CanMove");
    CheckSequence(runtime, "Int32.MinValue member CanMove routing", "CanWalk(-2147483648,0,False)");

    runtime.ClearEvents();
    Check(actor.CanMove(0, int.MinValue, int.MinValue, 0, false),
        "wrapped Int32.MinValue distance does not throw in explicit-origin CanMove");
    CheckSequence(runtime, "Int32.MinValue explicit-origin routing", "CanWalk(-2147483648,0,False)");

    var luckyRuntime = new RecordingRuntime
    {
        UseNewLuckAlgorithm = true,
        MaxLuckMaxPower = 10,
        NextRandomValue = 0
    };
    var cursed = new TBaseObject(luckyRuntime) { Luck = int.MinValue };
    Check(cursed.GetAttackPower(10, 10) == 10,
        "new luck algorithm uses wrapping Abs(Int32.MinValue) without throwing");

    var legacyLuckRuntime = new RecordingRuntime
    {
        UseNewLuckAlgorithm = false,
        MaxLuckMaxPower = 10,
        NextRandomValue = 0
    };
    var legacyCursed = new TBaseObject(legacyLuckRuntime) { Luck = int.MinValue };
    Check(legacyCursed.GetAttackPower(10, 10) == 10,
        "legacy luck algorithm uses wrapping negation of Int32.MinValue without throwing");

    var combatRuntime = new RecordingRuntime
    {
        NextRandomValue = 0,
        SmartCombat = new FakeSmartCombat
        {
            PowerItemEnabled = true,
            PowerItemRate = 2.0
        }
    };
    var playerMonster = new TBaseObject(combatRuntime) { Race = TBaseObject.RacePlayerMonster };
    Check(playerMonster.GetAttackPower(100, 0) == 200 &&
          combatRuntime.SmartCombatLookups == 1,
        "RacePlayerMonster selects smart-combat power scaling");
    var monster = new TBaseObject(combatRuntime) { Race = TBaseObject.RaceMonster };
    Check(monster.GetAttackPower(100, 0) == 100 &&
          combatRuntime.SmartCombatLookups == 1,
        "RaceMonster does not query smart-combat power scaling");

    var damage = new TBaseObject(new RecordingRuntime());
    damage.NextDamageRate = 150;
    Check(damage.GetNextDamage(1234) == 1851 && damage.NextDamageRate == 100,
        "GetNextDamage applies the configured percentage and resets the rate");

    damage.NextDamageRate = 1000;
    Check(damage.GetNextDamage(int.MaxValue) == int.MaxValue && damage.NextDamageRate == 100,
        "GetNextDamage caps positive Int64 results at Int32.MaxValue");

    damage.NextDamageRate = -1000;
    Check(damage.GetNextDamage(int.MaxValue) == 10 && damage.NextDamageRate == 100,
        "GetNextDamage truncates negative overflow to low 32 bits and still resets the rate");

    damage.NextDamageRate = 200;
    Check(damage.GetNextDamage(int.MinValue) == 0 && damage.NextDamageRate == 100,
        "GetNextDamage wraps an exact negative multiple of 2^32 to zero");
}

static void VerifyStatusSemantics()
{
    foreach (int invalidType in new[] { -1, TBaseObject.MaximumStatusAttributes })
    {
        var rangeRuntime = new RecordingRuntime();
        var rangeActor = new TBaseObject(rangeRuntime);
        rangeRuntime.ClearEvents();
        Check(!rangeActor.MakePoison(invalidType, 5, 0),
            $"MakePoison rejects out-of-range status type {invalidType}");
        Check(rangeRuntime.Events.Count == 0 && rangeActor.GetStatusSeconds(invalidType) == 0,
            $"invalid status type {invalidType} has no side effects");
    }

    var gateRuntime = new RecordingRuntime();
    var gateActor = new TBaseObject(gateRuntime);
    Check(gateActor.CanMove(), "new actor can move");
    Check(gateActor.MakePoison(TBaseObject.PoisonStone, 1, 0) && !gateActor.CanMove(),
        "poison stone blocks CanMove");
    Check(gateActor.MakePoison(TBaseObject.PoisonStone, 0, 0, keepLonger: false) && gateActor.CanMove(),
        "clearing poison stone restores CanMove");
    Check(gateActor.MakePoison(TBaseObject.StateContinuousMagicLock, 1, 0) && !gateActor.CanMove(),
        "continuous magic lock blocks CanMove");
    Check(gateActor.MakePoison(TBaseObject.StateContinuousMagicLock, 0, 0, keepLonger: false) &&
          gateActor.CanMove(),
        "clearing continuous magic lock restores CanMove");
    gateActor.IsForeverFrozen = true;
    Check(!gateActor.CanMove(), "forever frozen blocks CanMove");
    gateActor.IsForeverFrozen = false;
    gateActor.IsTanHuan = true;
    Check(!gateActor.CanMove(), "TanHuan blocks CanMove");

    var poisonRuntime = new RecordingRuntime
    {
        TickCount = 1234,
        CalculateStatusResult = 64
    };
    int storedAtCalculate = -1;
    uint tickAtCalculate = 0;
    poisonRuntime.CalculateObserver = obj =>
    {
        storedAtCalculate = obj.GetStatusSeconds(0);
        tickAtCalculate = obj.GetStatusTick(0);
    };
    var poisoned = new TBaseObject(poisonRuntime);
    poisonRuntime.ClearEvents();
    Check(poisoned.MakePoison(0, 25, 50), "green poison applies");
    Check(storedAtCalculate == 25 && tickAtCalculate == 1234,
        "MakePoison stores duration and tick before calculating character status");
    Check(poisoned.GetStatusSeconds(0) == 25 && poisoned.GetStatusTick(0) == 1234,
        "green poison duration and tick are observable after application");
    CheckSequence(
        poisonRuntime,
        "green poison callback order",
        "CalculateCharacterStatus",
        "GetAttackPowerMax(50)",
        "OnGreenPoisonApplied(49)",
        "OnStatusChanged(64)",
        "OnPoisonApplied(0,25,50)");

    poisonRuntime.CalculateObserver = null;
    poisonRuntime.ClearEvents();
    Check(poisoned.MakePoison(1, 30, 7), "red poison applies with unchanged status mask");
    CheckSequence(
        poisonRuntime,
        "unchanged-status poison callback order",
        "CalculateCharacterStatus",
        "OnPoisonApplied(1,30,7)");

    foreach (byte resistantRace in new[] { TBaseObject.RacePlayer, TBaseObject.RaceHero })
    {
        var resistRuntime = new RecordingRuntime { ShouldResistParalysisResult = true };
        var resistant = new TBaseObject(resistRuntime) { Race = resistantRace };
        resistRuntime.ClearEvents();
        Check(!resistant.MakePoison(TBaseObject.PoisonStone, 10, 0),
            $"race {resistantRace} can resist poison stone");
        CheckSequence(resistRuntime, $"poison stone resistance race {resistantRace}", "ShouldResistParalysis");
    }

    var monsterResistRuntime = new RecordingRuntime { ShouldResistParalysisResult = true };
    var unresistableMonster = new TBaseObject(monsterResistRuntime) { Race = TBaseObject.RaceMonster };
    monsterResistRuntime.ClearEvents();
    Check(unresistableMonster.MakePoison(TBaseObject.PoisonStone, 10, 0),
        "non-player races skip player paralysis resist gate");
    Check(!monsterResistRuntime.Events.Contains("ShouldResistParalysis", StringComparer.Ordinal) &&
          monsterResistRuntime.LastPoisonTime == 10,
        "monster poison stone does not query player resist policy");

    var wordRuntime = new RecordingRuntime { TickCount = 100 };
    var wordActor = new TBaseObject(wordRuntime);
    Check(wordActor.MakePoison(TBaseObject.StateTransparent, 30, 0),
        "transparent status initializes at 30 seconds");
    wordRuntime.TickCount = 200;
    Check(wordActor.MakePoison(TBaseObject.StateTransparent, 65_536, 0, keepLonger: true) &&
          wordActor.GetStatusSeconds(TBaseObject.StateTransparent) == 0 &&
          wordActor.GetStatusTick(TBaseObject.StateTransparent) == 200 &&
          wordRuntime.LastPoisonTime == 65_536,
        "MakePoison compares full Integer time, narrows 65536 to Word zero, and refreshes tick/callback time");

    wordRuntime.TickCount = 300;
    Check(wordActor.MakePoison(TBaseObject.StateTransparent, 70_000, 0, keepLonger: false) &&
          wordActor.GetStatusSeconds(TBaseObject.StateTransparent) == 4464 &&
          wordActor.GetStatusTick(TBaseObject.StateTransparent) == 300,
        "MakePoison overwrite mode also narrows to the low 16 bits");

    wordRuntime.TickCount = 400;
    Check(wordActor.MakePoison(TBaseObject.StateTransparent, -7, 0, keepLonger: false) &&
          wordActor.GetStatusSeconds(TBaseObject.StateTransparent) == 0 &&
          wordRuntime.LastPoisonTime == 0,
        "MakePoison clamps negative time before storage and callback");

    var frozenRuntime = new RecordingRuntime
    {
        TickCount = 10,
        CalculateStatusResult = 8
    };
    int frozenAtCalculate = -1;
    frozenRuntime.CalculateObserver = obj => frozenAtCalculate = obj.GetStatusSeconds(TBaseObject.StateFrozen);
    var frozenActor = new TBaseObject(frozenRuntime);
    frozenRuntime.ClearEvents();
    Check(frozenActor.MakeFrozen(30) && !frozenActor.CanMove(),
        "MakeFrozen applies a blocking duration");
    Check(frozenAtCalculate == 30,
        "MakeFrozen stores duration before status calculation");
    CheckSequence(
        frozenRuntime,
        "MakeFrozen status-change callback order",
        "CalculateCharacterStatus",
        "OnStatusChanged(8)");

    frozenRuntime.TickCount = 20;
    frozenRuntime.ClearEvents();
    Check(frozenActor.MakeFrozen(10, keepLonger: true) &&
          frozenActor.GetStatusSeconds(TBaseObject.StateFrozen) == 30 &&
          frozenActor.GetStatusTick(TBaseObject.StateFrozen) == 20,
        "keepLonger retains the longer duration while refreshing tick");
    CheckSequence(
        frozenRuntime,
        "kept longer freeze still recalculates status",
        "CalculateCharacterStatus");

    frozenRuntime.TickCount = 30;
    Check(frozenActor.MakeFrozen(65_536, keepLonger: true) &&
          frozenActor.GetStatusSeconds(TBaseObject.StateFrozen) == 0 &&
          frozenActor.CanMove(),
        "MakeFrozen compares 65536 before Word narrowing and therefore replaces 30 with zero");

    Check(frozenActor.MakeFrozen(70_000, keepLonger: false) &&
          frozenActor.GetStatusSeconds(TBaseObject.StateFrozen) == 4464,
        "MakeFrozen overwrite stores low 16 bits");
    Check(frozenActor.MakeFrozen(-5, keepLonger: false) &&
          frozenActor.GetStatusSeconds(TBaseObject.StateFrozen) == 0,
        "MakeFrozen clamps negative time to zero");
}

static void VerifyOwnerAndTargetPolicy()
{
    var runtime = new RecordingRuntime { IsProperTargetResult = true };
    var root = new TBaseObject(runtime) { CharacterName = "root", Race = TBaseObject.RaceMonster };
    var middle = new TBaseObject(runtime) { CharacterName = "middle" };
    var child = new TBaseObject(runtime) { CharacterName = "child" };
    child.Master = middle;
    middle.Master = root;

    Check(ReferenceEquals(child.Master, root),
        "Master resolves the root summon owner");
    Check(ReferenceEquals(middle.Master, root),
        "one-hop owner resolves to the same root");

    runtime.ClearEvents();
    Check(!child.IsProperTarget(null), "null target is rejected");
    Check(!child.IsProperTarget(child), "self target is rejected");
    Check(!child.IsProperTarget(root), "resolved root master is rejected");
    Check(runtime.Events.Count == 0,
        "null/self/root-target rejects do not reach host IsProperTarget");

    runtime.ClearEvents();
    Check(child.IsProperTarget(middle),
        "resolved Master guard does not reject a non-root intermediate parent");
    CheckSequence(runtime, "non-root parent host delegation", "IsProperTarget(child,middle)");

    var slave = new TBaseObject(runtime)
    {
        CharacterName = "slave",
        Master = root,
        SlaveAttackHumanPowerRate = 0
    };
    var player = new TBaseObject(runtime) { CharacterName = "player", Race = TBaseObject.RacePlayer };
    var hero = new TBaseObject(runtime) { CharacterName = "hero", Race = TBaseObject.RaceHero };
    var mob = new TBaseObject(runtime) { CharacterName = "mob", Race = TBaseObject.RaceMonster };
    var orphan = new TBaseObject(runtime)
    {
        CharacterName = "orphan",
        SlaveAttackHumanPowerRate = 0
    };

    runtime.ClearEvents();
    Check(!slave.IsProperTarget(player),
        "zero human power rate rejects a player target for a summoned slave");
    Check(runtime.Events.Count == 0,
        "zero-rate player rejection does not reach host IsProperTarget");

    runtime.ClearEvents();
    Check(slave.IsProperTarget(mob), "zero-rate slave may still target monsters");
    CheckSequence(runtime, "zero-rate non-player delegation", "IsProperTarget(slave,mob)");

    runtime.ClearEvents();
    Check(slave.IsProperTarget(hero), "zero-rate guard is specific to RC_PLAYOBJECT");
    CheckSequence(runtime, "zero-rate hero target delegation", "IsProperTarget(slave,hero)");

    runtime.ClearEvents();
    Check(orphan.IsProperTarget(player), "masterless object ignores slave rate guard");
    CheckSequence(runtime, "masterless host delegation", "IsProperTarget(orphan,player)");

    runtime.IsProperTargetResult = false;
    Check(!slave.IsProperTarget(mob), "host rejection is returned unchanged");
    runtime.IsProperTargetResult = true;

    var smartRuntime = new RecordingRuntime { IsProperTargetResult = true };
    var smart = new TSmartObject(smartRuntime)
    {
        CharacterName = "smart",
        Master = root
    };
    smartRuntime.ClearEvents();
    Check(!smart.IsProperTarget(root), "TSmartObject inherits base owner guard");
    Check(smartRuntime.Events.Count == 0,
        "TSmartObject owner guard short-circuits before host delegation");
    var other = new TBaseObject(smartRuntime) { CharacterName = "other" };
    smartRuntime.ClearEvents();
    Check(smart.IsProperTarget(other), "TSmartObject delegates allowed targets to host");
    CheckSequence(smartRuntime, "TSmartObject delegation", "IsProperTarget(smart,other)");
}

static void VerifyWalkSemantics()
{
    byte[] races =
    [
        TBaseObject.RacePlayer,
        TBaseObject.RaceHero,
        TBaseObject.RaceAnimal,
        TBaseObject.RaceMonster,
        TBaseObject.RacePlayerMonster
    ];
    foreach (byte race in races)
    {
        foreach (bool extendedHidden in new[] { false, true })
            VerifyTransparentWalkCase(race, extendedHidden);
    }

    var rollbackRuntime = new RecordingRuntime
    {
        TickCount = 10,
        CalculateStatusResult = 8,
        WalkMessageId = 77,
        SendWalkMessageResult = false
    };
    var rollbackActor = new TBaseObject(rollbackRuntime)
    {
        MapName = "test",
        X = 2,
        Y = 2,
        Direction = TBaseObject.DirectionDown,
        Race = TBaseObject.RacePlayer,
        IsTransparent = true,
        IsHidden = true
    };
    Check(rollbackActor.MakePoison(TBaseObject.StateTransparent, 30, 0),
        "rollback actor starts transparent");
    rollbackRuntime.CalculateStatusResult = 0;
    rollbackRuntime.ClearEvents();
    Check(!rollbackActor.WalkTo(TBaseObject.DirectionRight, allowOccupied: true),
        "failed walk packet rejects movement");
    Check(rollbackActor.X == 2 && rollbackActor.Y == 2 &&
          rollbackActor.Direction == TBaseObject.DirectionRight,
        "failed walk rolls coordinates back without reverting direction");
    Check(rollbackActor.IsHidden &&
          rollbackActor.GetStatusSeconds(TBaseObject.StateTransparent) == 30 &&
          rollbackActor.CharacterStatus == 8,
        "failed walk does not cancel transparency");
    CheckSequence(
        rollbackRuntime,
        "failed walk rollback event order",
        "CanMoveOnSafeTile(3,2)",
        "MoveTo(2,2,3,2,True)",
        "SendWalkMessage(77)",
        "RemoveFromMap(3,2)",
        "AddToMap(2,2)");

    var edgeRuntime = new RecordingRuntime();
    var edgeActor = new TBaseObject(edgeRuntime)
    {
        MapName = "test",
        X = 0,
        Y = 0,
        Direction = TBaseObject.DirectionDown
    };
    edgeRuntime.ClearEvents();
    Check(!edgeActor.WalkTo(TBaseObject.DirectionUp, allowOccupied: false),
        "out-of-bounds WalkTo fails");
    Check(edgeActor.X == 0 && edgeActor.Y == 0 &&
          edgeActor.Direction == TBaseObject.DirectionUp,
        "border failure keeps coordinates but retains newly assigned direction");
    Check(edgeRuntime.Events.Count == 0,
        "border failure does not touch map/host movement callbacks");

    edgeActor.Direction = TBaseObject.DirectionDown;
    edgeActor.IsDingShen = true;
    Check(!edgeActor.WalkTo(TBaseObject.DirectionRight, allowOccupied: false) &&
          edgeActor.Direction == TBaseObject.DirectionDown,
        "DingShen exits before direction mutation");
    edgeActor.IsDingShen = false;
    edgeActor.IsHolySeize = true;
    Check(!edgeActor.WalkTo(TBaseObject.DirectionRight, allowOccupied: false) &&
          edgeActor.Direction == TBaseObject.DirectionDown,
        "HolySeize exits before direction mutation");

    var blockRuntime = new RecordingRuntime { CalculateStatusResult = 0 };
    var blockActor = new TBaseObject(blockRuntime)
    {
        MapName = "test",
        X = 2,
        Y = 2,
        Direction = TBaseObject.DirectionDown
    };
    blockRuntime.CanMoveOnSafeTileResult = false;
    blockRuntime.ClearEvents();
    Check(!blockActor.WalkTo(TBaseObject.DirectionRight, allowOccupied: false),
        "safe-tile rejection blocks movement");
    Check(blockActor.X == 2 && blockActor.Y == 2 &&
          blockActor.Direction == TBaseObject.DirectionRight,
        "safe-tile rejection still keeps assigned direction");
    CheckSequence(blockRuntime, "safe-tile rejection order", "CanMoveOnSafeTile(3,2)");

    blockRuntime.CanMoveOnSafeTileResult = true;
    blockRuntime.MoveToResult = false;
    blockRuntime.ClearEvents();
    Check(!blockActor.WalkTo(TBaseObject.DirectionRight, allowOccupied: true),
        "MoveTo rejection blocks movement");
    CheckSequence(
        blockRuntime,
        "MoveTo rejection order",
        "CanMoveOnSafeTile(3,2)",
        "MoveTo(2,2,3,2,True)");
}

static void VerifyTransparentWalkCase(byte race, bool extendedHidden)
{
    var runtime = new RecordingRuntime
    {
        TickCount = 10,
        CalculateStatusResult = 8,
        WalkMessageId = 77
    };
    var actor = new TBaseObject(runtime)
    {
        MapName = "test",
        X = 2,
        Y = 2,
        Direction = TBaseObject.DirectionDown,
        Race = race,
        IsTransparent = true,
        IsHidden = true,
        IsExtendedHidden = extendedHidden
    };
    Check(actor.MakePoison(TBaseObject.StateTransparent, 30, 0),
        $"transparent status initializes for race {race}");
    runtime.CalculateStatusResult = 0;

    bool calculated = false;
    int storedAtCalculate = -1;
    bool hiddenAtCalculate = true;
    runtime.CalculateObserver = obj =>
    {
        calculated = true;
        storedAtCalculate = obj.GetStatusSeconds(TBaseObject.StateTransparent);
        hiddenAtCalculate = obj.IsHidden;
    };
    runtime.ClearEvents();

    Check(actor.WalkTo(TBaseObject.DirectionRight, allowOccupied: false),
        $"race {race} extendedHidden={extendedHidden} walks successfully");
    Check(actor.X == 3 && actor.Y == 2 && actor.Direction == TBaseObject.DirectionRight,
        "successful WalkTo updates coordinates and direction");

    bool playerOrHero = race == TBaseObject.RacePlayer || race == TBaseObject.RaceHero;
    bool shouldCancel = !playerOrHero || !extendedHidden;
    if (shouldCancel)
    {
        Check(calculated && storedAtCalculate == 0 && !hiddenAtCalculate,
            "transparency is cleared before status recalculation");
        Check(!actor.IsHidden &&
              actor.GetStatusSeconds(TBaseObject.StateTransparent) == 0 &&
              actor.CharacterStatus == 0,
            "cancel case clears hidden flag, duration, and recalculated status");
        CheckSequence(
            runtime,
            $"transparent cancel race {race} extended={extendedHidden}",
            "CanMoveOnSafeTile(3,2)",
            "MoveTo(2,2,3,2,False)",
            "SendWalkMessage(77)",
            "CalculateCharacterStatus",
            "OnStatusChanged(0)",
            "OnSuccessfulWalk(3,2)");
    }
    else
    {
        Check(!calculated && actor.IsHidden &&
              actor.GetStatusSeconds(TBaseObject.StateTransparent) == 30 &&
              actor.CharacterStatus == 8,
            "extended-hidden player/hero retains transparency after successful movement");
        CheckSequence(
            runtime,
            $"transparent retain race {race} extended={extendedHidden}",
            "CanMoveOnSafeTile(3,2)",
            "MoveTo(2,2,3,2,False)",
            "SendWalkMessage(77)",
            "OnSuccessfulWalk(3,2)");
    }
}

static void VerifyInitializeAndHostContracts()
{
    var initializeRuntime = new RecordingRuntime
    {
        TickCount = 55,
        CalculateStatusResult = 42
    };
    var initialized = new TBaseObject(initializeRuntime)
    {
        CharacterName = "init",
        MapName = "test",
        X = 3,
        Y = 4
    };
    initializeRuntime.ClearEvents();
    initialized.Initialize();
    Check(!initialized.AddToMapFailed && initialized.CharacterStatus == 42,
        "successful Initialize clears map failure and recalculates status");
    CheckSequence(
        initializeRuntime,
        "successful Initialize event order",
        "CanWalk(3,4,True)",
        "TryAddToMap(3,4)",
        "CalculateCharacterStatus",
        "AddBodyLuck(0)");

    initializeRuntime.TryAddToMapResult = false;
    initializeRuntime.ClearEvents();
    initialized.Initialize();
    Check(initialized.AddToMapFailed && initialized.CharacterStatus == 42,
        "failed TryAddToMap leaves AddToMapFailed set and still recalculates status");
    CheckSequence(
        initializeRuntime,
        "failed TryAddToMap Initialize order",
        "CanWalk(3,4,True)",
        "TryAddToMap(3,4)",
        "CalculateCharacterStatus",
        "AddBodyLuck(0)");

    var blockedInitializeRuntime = new RecordingRuntime
    {
        CanWalkResult = false,
        CalculateStatusResult = 9
    };
    var blockedInitialize = new TBaseObject(blockedInitializeRuntime)
    {
        MapName = "test",
        X = 7,
        Y = 8
    };
    blockedInitializeRuntime.ClearEvents();
    blockedInitialize.Initialize();
    Check(blockedInitialize.AddToMapFailed && blockedInitialize.CharacterStatus == 9,
        "blocked CanWalk short-circuits TryAddToMap and still runs status/luck");
    CheckSequence(
        blockedInitializeRuntime,
        "blocked CanWalk Initialize order",
        "CanWalk(7,8,True)",
        "CalculateCharacterStatus",
        "AddBodyLuck(0)");

    var hostRuntime = new RecordingRuntime
    {
        WalkMessageId = 91,
        SendWalkMessageResult = false,
        StartPickUpItemResult = false
    };
    var hostActor = new TBaseObject(hostRuntime) { CharacterName = "hostActor" };
    hostRuntime.ClearEvents();
    Check(!hostActor.Walk(91), "Walk forwards and returns host result");
    hostActor.Run();
    Check(!hostActor.StartPickUpItem(
            isPickPlayerDrop: true,
            isPickPlayerScatter: false,
            scatterToPickTime: 123,
            moveToItem: false),
        "StartPickUpItem forwards and returns host result");
    Check(hostActor.Ask() == string.Empty, "base Ask returns an empty string");
    CheckSequence(
        hostRuntime,
        "host operation forwarding",
        "SendWalkMessage(91)",
        "RunObject(hostActor)",
        "StartPickUpItem(hostActor,True,False,123,False)");

    var smartRuntime = new RecordingRuntime { TickCount = 100, NextRandomValue = 0 };
    var smart = new TSmartObject(smartRuntime);
    smart.SetMovePath(
    [
        new SmartMovePoint(3, 2),
        new SmartMovePoint(4, 2)
    ]);
    Check(smart.MoveIndex == 0 && smart.MovePath.Count == 2,
        "TSmartObject path is initialized before space move");
    smart.OnSpaceMove();
    Check(smart.MoveIndex == -1 && smart.MovePath.Count == 0,
        "OnSpaceMove clears derived TSmartObject path and cursor");
}

public sealed class FakeSmartCombat : TBaseObject.SmartCombatState
{
    public bool PowerItemEnabled { get; init; }
    public double PowerItemRate { get; init; } = 1.0;
    public bool TrainingEnabled { get; init; }
    public int NgHealth { get; init; }
    public int GetNgAttackBonus() => 0;
}

public sealed class RecordingRuntime : TBaseObject.IObjectRuntime
{
    public List<string> Events { get; } = new();
    public int MaxLuckMaxPower { get; init; } = 10;
    public bool UseNewLuckAlgorithm { get; init; }
    public bool Skill43LocksParalyze { get; init; }
    public uint TickCount { get; set; } = 100;
    public int MaxChangeLevel { get; init; } = 1000;
    public int MaxLevel { get; init; } = 2000;
    public uint HeroMaxExpLevel { get; init; } = 1000;
    public uint PlayerMaxExpLevel { get; init; } = 1000;
    public uint PetMaxExpLevel { get; init; } = 100;
    public bool PetUsesFixedExp { get; init; }
    public bool UseFixedExp { get; init; }
    public uint HeroLevel1000FixedExp { get; init; } = 1_000_000;
    public uint BaseExp { get; init; } = 1;
    public uint AddExp { get; init; } = 1;
    public int PetAddExp { get; init; } = 1;
    public int PetBaseExp { get; init; } = 1;
    public int WalkMessageId { get; init; } = 77;

    public int MapWidth { get; init; } = 20;
    public int MapHeight { get; init; } = 20;
    public int NextRandomValue { get; init; }
    public int CalculateStatusResult { get; set; }
    public bool CanWalkResult { get; init; } = true;
    public bool MoveToResult { get; set; } = true;
    public bool SendWalkMessageResult { get; init; } = true;
    public bool CanMoveOnSafeTileResult { get; set; } = true;
    public bool TryAddToMapResult { get; set; } = true;
    public bool ShouldResistParalysisResult { get; init; }
    public bool IsProperTargetResult { get; set; } = true;
    public bool StartPickUpItemResult { get; init; } = true;
    public TBaseObject.SmartCombatState? SmartCombat { get; init; }
    public int SmartCombatLookups { get; private set; }
    public int LastPoisonType { get; private set; }
    public int LastPoisonTime { get; private set; }
    public int LastPoisonPoint { get; private set; }
    public Action<TBaseObject>? CalculateObserver { get; set; }

    public void ClearEvents() => Events.Clear();

    public int NextRandom(int exclusiveUpperBound) => NextRandomValue;
    public (int Width, int Height) GetMapSize(string mapName) => (MapWidth, MapHeight);
    public uint NeedExp(uint level) => level;
    public uint HeroNeedExp(uint level) => level;
    public uint PetNeedExp(uint level) => level;
    public ushort MedicineLevelNeedExps(int level) =>
        level is >= 0 and <= ushort.MaxValue ? (ushort)level : (ushort)0;
    public bool IsGamePet(TBaseObject obj) => false;

    public bool TryGetSmartCombat(TBaseObject obj, out TBaseObject.SmartCombatState state)
    {
        SmartCombatLookups++;
        if (SmartCombat is null)
        {
            state = null!;
            return false;
        }

        state = SmartCombat;
        return true;
    }

    public bool CanWalk(TBaseObject obj, int x, int y, bool allowOccupied)
    {
        Events.Add($"CanWalk({x},{y},{allowOccupied})");
        return CanWalkResult;
    }

    public bool CanRun(TBaseObject obj, int fromX, int fromY, int toX, int toY)
    {
        Events.Add($"CanRun({fromX},{fromY},{toX},{toY})");
        return true;
    }

    public bool CanRunDirection(TBaseObject obj, int direction)
    {
        Events.Add($"CanRunDirection({direction})");
        return true;
    }

    public bool CanUseParalysisAid(byte actionType)
    {
        Events.Add($"CanUseParalysisAid({actionType})");
        return true;
    }

    public bool ShouldResistParalysis(TBaseObject obj)
    {
        Events.Add("ShouldResistParalysis");
        return ShouldResistParalysisResult;
    }

    public int CalculateCharacterStatus(TBaseObject obj)
    {
        Events.Add("CalculateCharacterStatus");
        CalculateObserver?.Invoke(obj);
        return CalculateStatusResult;
    }

    public int GetAttackPowerMax(TBaseObject obj, int power)
    {
        Events.Add($"GetAttackPowerMax({power})");
        return power;
    }

    public void OnGreenPoisonApplied(TBaseObject obj, int damagePoint)
    {
        Events.Add($"OnGreenPoisonApplied({damagePoint})");
    }

    public void OnStatusChanged(TBaseObject obj)
    {
        Events.Add($"OnStatusChanged({obj.CharacterStatus})");
    }

    public void OnPoisonApplied(TBaseObject obj, int poisonType, int timeSeconds, int point)
    {
        LastPoisonType = poisonType;
        LastPoisonTime = timeSeconds;
        LastPoisonPoint = point;
        Events.Add($"OnPoisonApplied({poisonType},{timeSeconds},{point})");
    }

    public bool SendWalkMessage(TBaseObject obj, int messageId)
    {
        Events.Add($"SendWalkMessage({messageId})");
        return SendWalkMessageResult;
    }

    public bool CanMoveOnSafeTile(TBaseObject obj, int x, int y)
    {
        Events.Add($"CanMoveOnSafeTile({x},{y})");
        return CanMoveOnSafeTileResult;
    }

    public bool MoveTo(
        TBaseObject obj,
        int fromX,
        int fromY,
        int toX,
        int toY,
        bool allowOccupied)
    {
        Events.Add($"MoveTo({fromX},{fromY},{toX},{toY},{allowOccupied})");
        return MoveToResult;
    }

    public void RemoveFromMap(TBaseObject obj, int x, int y)
    {
        Events.Add($"RemoveFromMap({x},{y})");
    }

    public void AddToMap(TBaseObject obj, int x, int y)
    {
        Events.Add($"AddToMap({x},{y})");
    }

    public void OnSuccessfulWalk(TBaseObject obj)
    {
        Events.Add($"OnSuccessfulWalk({obj.X},{obj.Y})");
    }

    public bool TryAddToMap(TBaseObject obj)
    {
        Events.Add($"TryAddToMap({obj.X},{obj.Y})");
        return TryAddToMapResult;
    }

    public void AddBodyLuck(TBaseObject obj, double amount)
    {
        Events.Add($"AddBodyLuck({amount.ToString(CultureInfo.InvariantCulture)})");
    }

    public bool IsProperTarget(TBaseObject source, TBaseObject target)
    {
        Events.Add($"IsProperTarget({source.CharacterName},{target.CharacterName})");
        return IsProperTargetResult;
    }

    public bool RunTo(TBaseObject obj, int direction, bool allowOccupied)
    {
        Events.Add($"RunTo({direction},{allowOccupied})");
        return true;
    }

    public void RunObject(TBaseObject obj)
    {
        Events.Add($"RunObject({obj.CharacterName})");
    }

    public bool StartPickUpItem(
        TBaseObject obj,
        bool isPickPlayerDrop,
        bool isPickPlayerScatter,
        uint scatterToPickTime,
        bool moveToItem)
    {
        Events.Add(
            $"StartPickUpItem({obj.CharacterName},{isPickPlayerDrop},{isPickPlayerScatter}," +
            $"{scatterToPickTime},{moveToItem})");
        return StartPickUpItemResult;
    }

    public bool CanMove(TBaseObject obj)
    {
        Events.Add("CanMove");
        return true;
    }

    public void TurnTo(TBaseObject obj, int direction)
    {
        Events.Add($"TurnTo({direction})");
    }
}

namespace GameOfGeeM2.CSharp.M2Engine
{
    public partial class TPlayObject : TSmartObject
    {
        public TPlayObject(TBaseObject.IObjectRuntime runtime)
            : base(runtime)
        {
        }

        public bool IsGhost { get; set; }
    }

    public static class M2ShareHelpers
    {
        public static byte GetNextDirection(int fromX, int fromY, int toX, int toY)
        {
            int dx = toX == fromX ? 0 : toX > fromX ? 1 : -1;
            int dy = toY == fromY ? 0 : toY > fromY ? 1 : -1;
            return (dx, dy) switch
            {
                (0, -1) => 0,
                (1, -1) => 1,
                (1, 0) => 2,
                (1, 1) => 3,
                (0, 1) => 4,
                (-1, 1) => 5,
                (-1, 0) => 6,
                (-1, -1) => 7,
                _ => 4
            };
        }
    }
}
