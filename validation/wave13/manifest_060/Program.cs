using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.M2Engine;

CheckManifest();
CheckNpcCommon();
CheckNpcConditions();
CheckNpcActions();
CheckAxeMonster();
CheckBaseObject();

Console.WriteLine("Wave13 manifest task 060 checks passed.");

static void CheckManifest()
{
    using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
    var task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "060");
    var expected = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["M2Engine\\NpcActionCmd.pas"] = "CSharpPort\\staged\\M2Engine\\NpcActionCmd.cs",
        ["M2Engine\\NpcCommon.pas"] = "CSharpPort\\staged\\M2Engine\\NpcCommon.cs",
        ["M2Engine\\NpcConditionCmd.pas"] = "CSharpPort\\staged\\M2Engine\\NpcConditionCmd.cs",
        ["M2Engine\\ObjAxeMon.pas"] = "CSharpPort\\staged\\M2Engine\\ObjAxeMon.cs",
        ["M2Engine\\ObjBase.pas"] = "CSharpPort\\staged\\M2Engine\\ObjBase.cs"
    };
    var files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 060 contains exactly five assigned Delphi units");
    foreach (var file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        string candidate = file.GetProperty("stagedCandidates").EnumerateArray().Single().GetString()!;
        Check(expected.TryGetValue(source, out string? expectedCandidate) && candidate == expectedCandidate,
            $"task 060 has the exact candidate mapping for {source}");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(source))),
            $"assigned Delphi source is present for {source}");
    }
}

static void CheckNpcCommon()
{
    string source = ReadSource("NpcCommon.pas");
    string candidate = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "NpcCommon.cs"));
    var sourceConstants = ParsePascalConstants(source);
    var candidateConstants = ParseCSharpConstants(candidate);
    Check(sourceConstants.Count == candidateConstants.Count, "NpcCommon ports the complete Delphi constant set");
    foreach (var (name, value) in sourceConstants)
        Check(candidateConstants.TryGetValue(name, out var actual) && Equals(value, actual),
            $"NpcCommon constant {name} matches Delphi");

    CheckRegistry("g_NpcProcessCommand", NpcCommon.NpcProcessCommand, source, sourceConstants);
    CheckRegistry("g_CmdConditionList", NpcCommon.CmdConditionList, source, sourceConstants);
    CheckRegistry("g_CmdActionList", NpcCommon.CmdActionList, source, sourceConstants);
    CheckRegistry("g_NpcVarNameList", NpcCommon.NpcVarNameList, source, sourceConstants);
    Check(NpcCommon.CheckLableNpcProcessCommand("@RECLAIMITEM"), "process-label lookup is case-insensitive");
    Check(NpcCommon.TryGetConditionCode("checkmobilebind", out int condition) && condition == 240,
        "condition-name lookup preserves the Delphi code");
    Check(NpcCommon.TryGetActionCode("sum", out int action) && action == NpcCommon.nNA_DEC,
        "action aliases preserve the Delphi code");
    Check(NpcCommon.TryGetVariableCode("$h.combatpower", out int variable) && variable == 1208,
        "variable-name lookup preserves the Delphi code");
    Check(!NpcCommon.TryGetVariableCode(null, out _), "null variable-name lookup is rejected");
}

static Dictionary<string, object> ParsePascalConstants(string source)
{
    var values = new Dictionary<string, object>(StringComparer.Ordinal);
    foreach (Match match in Regex.Matches(source,
        @"^\s*(\w+)\s*=\s*(\$[0-9A-Fa-f]+|-?\d+|'(?:[^']|'')*')\s*;", RegexOptions.Multiline))
    {
        string value = match.Groups[2].Value;
        values.Add(match.Groups[1].Value, ParseLiteral(value));
    }
    return values;
}

static Dictionary<string, object> ParseCSharpConstants(string source)
{
    var values = new Dictionary<string, object>(StringComparer.Ordinal);
    foreach (Match match in Regex.Matches(source,
        "^\\s*public const (?:int|string) (\\w+)\\s*=\\s*(-?\\d+|0x[0-9A-Fa-f]+|\\\"(?:[^\\\"\\\\]|\\\\.)*\\\")\\s*;",
        RegexOptions.Multiline))
    {
        string value = match.Groups[2].Value;
        values.Add(match.Groups[1].Value, ParseLiteral(value));
    }
    return values;
}

static object ParseLiteral(string literal)
{
    if (literal.StartsWith('\'') || literal.StartsWith('"'))
        return literal[1..^1].Replace("''", "'", StringComparison.Ordinal);
    if (literal.StartsWith('$'))
        return Convert.ToInt32(literal[1..], 16);
    if (literal.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        return Convert.ToInt32(literal[2..], 16);
    return int.Parse(literal, NumberStyles.Integer, CultureInfo.InvariantCulture);
}

static void CheckRegistry(string sourceList, IReadOnlyList<NpcCommonEntry> candidate, string source,
    IReadOnlyDictionary<string, object> constants)
{
    var sourceEntries = Regex.Matches(source,
        $@"^\s*{sourceList}\.AddObject\(\s*([^,]+),\s*TObject\(([^)]+)\)\s*\);",
        RegexOptions.Multiline | RegexOptions.IgnoreCase)
        .Select(match => new NpcCommonEntry(
            ResolveString(match.Groups[1].Value.Trim(), constants),
            Convert.ToInt32(constants[match.Groups[2].Value.Trim()], CultureInfo.InvariantCulture)))
        .ToArray();
    Check(sourceEntries.SequenceEqual(candidate), $"{sourceList} registry exactly matches Delphi entries and order");
}

static string ResolveString(string token, IReadOnlyDictionary<string, object> constants)
{
    if (token.StartsWith('\'') && token.EndsWith('\''))
        return token[1..^1].Replace("''", "'", StringComparison.Ordinal);
    return (string)constants[token];
}

static void CheckNpcConditions()
{
    Check(NpcConditionCmd.ConditionOfRandomEx(null, null, null,
            new TQuestConditionInfo { Param1 = 1, Param2 = 0 }) &&
          !NpcConditionCmd.ConditionOfRandomEx(null, null, null,
            new TQuestConditionInfo { Param1 = 0, Param2 = 0 }),
        "random-ex with zero range compares zero against the requested threshold");

    var target = new QuestConditionObject { Race = ObjectRace.Player };
    target.QuestFlags[1] = 1;
    target.QuestFlags[2] = 1;
    target.QuestFlags[3] = 1;
    target.QuestFlags[4] = 1;
    var info = new TQuestConditionInfo { Param1 = 0, Param2 = 2, StringParam1 = "1-3, 4" };
    Check(NpcConditionCmd.ConditionOfCheck(null, target, null, info) && info.Param2 == 1,
        "quest-flag checks normalize nonzero target and accept comma/range expressions");

    var errors = 0;
    var npc = new TNormNpc { ConditionErrorHandler = (_, _) => errors++ };
    var invalid = new TQuestConditionInfo { Param1 = 0, Param2 = 1, StringParam1 = "1-x" };
    Check(!NpcConditionCmd.ConditionOfCheck(npc, target, null, invalid) && errors == 1,
        "invalid quest-flag expressions report a script condition error");
    Check(!NpcConditionCmd.ConditionOfCheck(null, new QuestConditionObject { Race = ObjectRace.Other }, null,
        new TQuestConditionInfo { Param1 = 0, Param2 = 0 }), "quest flags reject non-player races");
}

static void CheckNpcActions()
{
    var runtime = new FakeActionRuntime { ScriptGotoLimit = 2, TickCount = 1234 };
    var npc = new FakeActionNpc();
    var player = new FakeActionPlayer { MapName = "Lorencia", CurrentX = 12, CurrentY = 34 };
    var commands = new NpcActionCmd(runtime);
    Check(commands.JumpToLabel(npc, player, "START") && commands.JumpToLabel(npc, player, "START") &&
          !commands.JumpToLabel(npc, player, "START") && player.ScriptGotoCount == 3 && npc.LastLabel == "START",
        "script goto limit increments count and blocks only after the configured limit");

    var gotoPlayer = new FakeActionPlayer();
    gotoPlayer.ScriptParams[0] = "old-input-0";
    gotoPlayer.ScriptParams[1] = "old-input-1";
    gotoPlayer.ReturnParams[0] = "old-return-0";
    gotoPlayer.ReturnParams[1] = "old-return-1";
    Check(commands.Goto(npc, gotoPlayer, new QuestActionInfo { Param1 = "NEXT(new-input|new-return)" }) &&
          gotoPlayer.ScriptParams[0] == "new-input" && gotoPlayer.ScriptParams[1] == "old-input-1" &&
          gotoPlayer.ReturnParams[0] == "new-return" && gotoPlayer.ReturnParams[1] == "old-return-1",
        "GOTO updates supplied arguments and preserves untouched script and return parameter slots");

    var delimitedWhitespace = new FakeActionPlayer();
    const string gotoWhitespaceInput = "NEXT( \u00A0left , right\u00A0 | \u00A0return , tail\u00A0 )";
    Check(commands.Goto(npc, delimitedWhitespace, new QuestActionInfo { Param1 = gotoWhitespaceInput }) &&
          delimitedWhitespace.ScriptParams[0] == "\u00A0left " && delimitedWhitespace.ScriptParams[1] == " right\u00A0 " &&
          delimitedWhitespace.ReturnParams[0] == " \u00A0return " && delimitedWhitespace.ReturnParams[1] == " tail\u00A0",
        "GOTO trims the entire Delphi payload boundary while preserving spaces beside commas");

    player.CurrentX = 13;
    player.CurrentY = 35;
    commands.SetTimeRecall(player, 2);
    Check(player.TimeRecall && player.MoveMap == "Lorencia" && player.MoveX == 13 && player.MoveY == 35 &&
          player.TimeRecallTick == 121234,
        "time recall records the current location and adds minutes to the tick count");

    var state = new NpcActionState();
    commands.CaptureParam(state, 2, new QuestActionInfo { Param1 = "map", Number1 = 17 }, npc);
    Check(state.TextParams[1] == "map" && state.NumericParams[1] == 17,
        "parameter capture uses the one-based script slot");

    var decrementInfo = new QuestActionInfo
    {
        RawParam1 = "Variable", Param1 = "007", Number1 = 7, Param2 = "2", Number2 = 2,
        RawParam2 = "2", Variable1 = new NpcVariableInfo(NpcVariableType.Integer, NpcVariableAttribute.Fixed)
    };
    var decrementNpc = new RecordingActionNpc { RhsText = "2", RhsNumber = 2 };
    commands.DecrementVariable(decrementNpc, new FakeActionPlayer(), decrementInfo);
    Check(decrementNpc.SetCalls.Count == 1 && decrementNpc.SetCalls[0] == ("Variable", "007", 5),
        "DEC first write preserves original left text while storing the calculated number: " +
        string.Join(";", decrementNpc.SetCalls.Select(call => $"{call.Expression}/{call.Text}/{call.Number}")));

    decrementNpc = new RecordingActionNpc { RhsText = "2", RhsNumber = 2, ResolvedLeft = "ResolvedVariable" };
    decrementNpc.SetResults.Enqueue(false);
    decrementNpc.SetResults.Enqueue(true);
    commands.DecrementVariable(decrementNpc, new FakeActionPlayer(), decrementInfo);
    Check(decrementNpc.SetCalls.Count == 2 && decrementNpc.SetCalls[0] == ("Variable", "007", 5) &&
          decrementNpc.SetCalls[1] == ("ResolvedVariable", "5", 5),
        "DEC resolved-variable fallback writes the calculated number as text");

    var hexListInfo = new QuestActionInfo
    {
        RawParam1 = "L$Values", Param1 = "$10,remove", Number1 = 0,
        RawParam2 = "remove", Param2 = "remove", Number2 = 0
    };
    var hexListNpc = new RecordingActionNpc { RhsExpression = "remove", RhsText = "remove", RhsNumber = 0 };
    commands.DecrementVariable(hexListNpc, new FakeActionPlayer(), hexListInfo);
    Check(hexListNpc.SetCalls.Count == 1 && hexListNpc.SetCalls[0] == ("L$Values", "$10", 16),
        "DEC list value parses Delphi $ hexadecimal text");

    var listLogs = new List<string>();
    string tempDirectory = Path.Combine(Path.GetTempPath(), "npc-action-add-list-" + Guid.NewGuid().ToString("N"));
    string blockingFile = Path.Combine(Path.GetTempPath(), "npc-action-add-list-blocker-" + Guid.NewGuid().ToString("N"));
    try
    {
        NpcActionCmd.AddListEntry(tempDirectory, "invalid\0name.txt", "Player", listLogs.Add);
        Check(listLogs.Count == 1 && listLogs[0] == "保存失败 => " + Path.Combine(tempDirectory, "invalid\0name.txt"),
            "ADDNAMELIST catches invalid-path save errors and reports the failure");

        File.WriteAllText(blockingFile, "file prevents directory creation");
        NpcActionCmd.AddListEntry(blockingFile, "child.txt", "Player", listLogs.Add);
        Check(listLogs.Count == 2 && listLogs[1] == "保存失败 => " + Path.Combine(blockingFile, "child.txt"),
            "ADDNAMELIST catches directory-creation failures and reports the failure");

        NpcActionCmd.AddListEntry(tempDirectory, "names.txt", "Player", listLogs.Add);
        NpcActionCmd.AddListEntry(tempDirectory, "names.txt", "player", listLogs.Add);
        Check(File.ReadAllLines(Path.Combine(tempDirectory, "names.txt")).SequenceEqual(["Player"]),
            "ADDNAMELIST creates a missing parent and keeps case-insensitive trimmed duplicates out");

        File.WriteAllLines(Path.Combine(tempDirectory, "delphi-trim.txt"), ["\u00A0Player\u00A0"]);
        NpcActionCmd.AddListEntry(tempDirectory, "delphi-trim.txt", "Player", listLogs.Add);
        Check(File.ReadAllLines(Path.Combine(tempDirectory, "delphi-trim.txt"))
                .SequenceEqual(["\u00A0Player\u00A0", "Player"]),
            "ADDNAMELIST trims only Delphi ASCII whitespace when comparing existing entries");
    }
    finally
    {
        if (Directory.Exists(tempDirectory)) Directory.Delete(tempDirectory, recursive: true);
        if (File.Exists(blockingFile)) File.Delete(blockingFile);
    }
}

static void CheckAxeMonster()
{
    Check(AxeMonsterBehavior.Profile.DualAxe == new AxeMonsterBehavior.Profile(5, 250, 3000, 2, 87),
        "dual-axe profile matches Delphi constructor defaults");
    Check(AxeMonsterBehavior.Profile.ThornDark.AttackMax == 3 && AxeMonsterBehavior.Profile.ThornDark.RaceServer == 93 &&
          AxeMonsterBehavior.Profile.Archer.AttackMax == 6 && AxeMonsterBehavior.Profile.Archer.RaceServer == 104,
        "thorn-dark and archer profiles match Delphi constructors");
    var state = new AxeMonsterBehavior.SearchState(20, 20, 1000);
    var nearest = new AxeMonsterBehavior.Actor(21, 20);
    var farther = new AxeMonsterBehavior.Actor(23, 20);
    var result = AxeMonsterBehavior.SearchTarget(state,
        [new(farther), new(nearest), new(new AxeMonsterBehavior.Actor(20, 20, IsDead: true))],
        4000, _ => true);
    Check(result.Searched && result.Target == nearest && result.LastSearchTick == 4000,
        "axe monster acquisition selects the nearest eligible visible target at the source interval");
}

static void CheckBaseObject()
{
    var runtime = new FakeObjectRuntime { MapWidth = 10, MapHeight = 8 };
    var obj = new TBaseObject(runtime) { MapName = "test", X = 0, Y = 0, Direction = TBaseObject.DirectionUp };
    Check(obj.GetFrontPosition() == (0, 0), "front-position lookup stays at the map edge");
    obj.Direction = TBaseObject.DirectionRight;
    Check(obj.GetFrontPosition() == (1, 0), "front-position lookup follows the right direction");
    Check(obj.GetFrontPosition(-3, 2, TBaseObject.DirectionRight) == (-2, 2),
        "front-position lookup preserves Delphi's one-sided right-edge check for an out-of-map origin");
    Check(obj.GetFrontPosition(12, 2, TBaseObject.DirectionLeft) == (11, 2),
        "front-position lookup preserves Delphi's one-sided left-edge check beyond map width");
    Check(obj.GetFrontPosition(2, 0, TBaseObject.DirectionUpRight) == (2, 0),
        "blocked diagonal front-position lookup leaves both coordinates unchanged");
    Check(obj.TryGetBackPosition(TBaseObject.DirectionDown, 4, 5, 3, out int x, out int y) && x == 4 && y == 4,
        "back-position overload preserves Delphi's single-cell down-step behavior");
    Check(obj.TryGetBackPosition(TBaseObject.DirectionRight, 7, 5, 3, out x, out y) && x == 4 && y == 5,
        "rightward back-position subtracts the requested step as in Delphi");
    Check(!obj.TryGetBackPosition(TBaseObject.DirectionDown, 4, 5, 0, out x, out y) && x == 4 && y == 5,
        "zero back-position step leaves coordinates unchanged and reports failure");
    Check(obj.CanMove(), "base object can move without movement-blocking states");
    Check(obj.MakeFrozen(5) && !obj.CanMove(), "frozen status blocks base-object movement");
}

static string ReadSource(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class FakeActionRuntime : INpcActionRuntime
{
    public int ScriptGotoLimit { get; init; }
    public uint TickCount { get; init; }
    public void Log(string message) { }
}

sealed class FakeActionNpc : INpcActionNpc
{
    public string Name => "test";
    public string MapName => "Lorencia";
    public int X => 1;
    public int Y => 2;
    public string? LastLabel { get; private set; }
    public bool GotoLabel(INpcActionPlayer player, string label, bool externalJump)
    {
        LastLabel = label;
        return true;
    }
    public bool MapExists(string mapName) => true;
    public void GetVariable(INpcActionPlayer player, string expression, out string text, out int number, out bool breakParsing)
    {
        text = expression;
        number = 0;
        breakParsing = false;
    }
    public bool SetVariable(INpcActionPlayer player, string expression, string text, int number) => true;
    public void ScriptActionError(INpcActionPlayer player, QuestActionInfo action) => throw new InvalidOperationException("Unexpected script error");
    public void SendMerchantDialogClose(INpcActionObject target, nint npcHandle) { }
}

sealed class RecordingActionNpc : INpcActionNpc
{
    public string Name => "recording";
    public string MapName => "Lorencia";
    public int X => 0;
    public int Y => 0;
    public string RhsText { get; init; } = string.Empty;
    public int RhsNumber { get; init; }
    public string RhsExpression { get; init; } = "2";
    public string ResolvedLeft { get; init; } = "Variable";
    public Queue<bool> SetResults { get; } = new();
    public List<(string Expression, string Text, int Number)> SetCalls { get; } = new();
    public bool GotoLabel(INpcActionPlayer player, string label, bool externalJump) => true;
    public bool MapExists(string mapName) => true;
    public void GetVariable(INpcActionPlayer player, string expression, out string text, out int number, out bool breakParsing)
    {
        if (expression == RhsExpression) { text = RhsText; number = RhsNumber; }
        else if (expression.Length == 0) { text = string.Empty; number = 0; }
        else { text = ResolvedLeft; number = 7; }
        breakParsing = false;
    }
    public bool SetVariable(INpcActionPlayer player, string expression, string text, int number)
    {
        SetCalls.Add((expression, text, number));
        return SetResults.Count == 0 || SetResults.Dequeue();
    }
    public void ScriptActionError(INpcActionPlayer player, QuestActionInfo action) => throw new InvalidOperationException("Unexpected script error");
    public void SendMerchantDialogClose(INpcActionObject target, nint npcHandle) { }
}

sealed class FakeActionPlayer : INpcActionPlayer
{
    public NpcObjectRace Race => NpcObjectRace.Player;
    public int ScriptGotoCount { get; set; }
    public string MapName { get; init; } = string.Empty;
    public int CurrentX { get; set; }
    public int CurrentY { get; set; }
    public bool TimeRecall { get; set; }
    public string MoveMap { get; set; } = string.Empty;
    public int MoveX { get; set; }
    public int MoveY { get; set; }
    public uint TimeRecallTick { get; set; }
    public IList<string> ScriptParams { get; } = new string[10];
    public IList<string> ReturnParams { get; } = new string[10];
    public void SetQuestFlagStatus(int index, int value) { }
}

sealed class FakeObjectRuntime : TBaseObject.IObjectRuntime
{
    public int MapWidth { get; init; }
    public int MapHeight { get; init; }
    public int MaxLuckMaxPower => 10;
    public bool UseNewLuckAlgorithm => false;
    public bool Skill43LocksParalyze => false;
    public uint TickCount => 1;
    public int MaxChangeLevel => 100;
    public int MaxLevel => 100;
    public uint HeroMaxExpLevel => 100;
    public uint PlayerMaxExpLevel => 100;
    public uint PetMaxExpLevel => 100;
    public bool PetUsesFixedExp => false;
    public bool UseFixedExp => false;
    public uint BaseExp => 0;
    public uint AddExp => 0;
    public uint HeroLevel1000FixedExp => 1000;
    public int PetAddExp => 0;
    public int PetBaseExp => 0;
    public int WalkMessageId => 0;
    public int NextRandom(int exclusiveUpperBound) => 0;
    public (int Width, int Height) GetMapSize(string mapName) => (MapWidth, MapHeight);
    public uint NeedExp(uint level) => 0;
    public uint HeroNeedExp(uint level) => 0;
    public uint PetNeedExp(uint level) => 0;
    public ushort MedicineLevelNeedExps(int level) => 0;
    public bool IsGamePet(TBaseObject obj) => false;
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
