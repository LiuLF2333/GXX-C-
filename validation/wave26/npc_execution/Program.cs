using GameOfGeeM2.CSharp.M2Engine;

var compiler = new TestCompiler();
var parser = new NpcScriptParser(compiler);

var executionHost = new TestExecutionHost { TickCount = 500 };
var commandHost = new TestCommandHost();
var executor = NewExecutor(commandHost, executionHost);
var order = new List<string>();
RegisterStandardCommands(executor, order);

NpcScriptDocument document = Parse(parser, """
    [@main]
    #IF
    TRUE
    #ACT
    SENDNOW
    #SAY
    A
    #IF
    FALSE
    #ACT
    TRACK
    #SAY
    B
    #ELSEACT
    TRACK
    #ELSESAY
    C
    """);
var state = new TestState();
var result = executor.GotoLabel(document, new object(), new object(), state, "@MAIN");
Check(result.ReturnValue && result.Outcome == NpcScriptExecutionOutcome.Executed,
    "case-insensitive label lookup executes the matching label");
Check(result.ExecutedProcedureCount == 2, "both procedure blocks execute");
Check(executionHost.Sends.SequenceEqual([("A", true), ("AC", false)]),
    "branch text is accumulated before actions, first-send occurs per enabled block, and final send carries the full buffer");
Check(order.SequenceEqual(["condition:TRUE", "action:SENDNOW", "condition:FALSE", "action:TRACK"]),
    "condition/action order follows source procedure order");

var breakHost = new TestExecutionHost { TickCount = 1000 };
var breakOrder = new List<string>();
var breakExecutor = NewExecutor(new TestCommandHost(), breakHost);
RegisterStandardCommands(breakExecutor, breakOrder);
var breakDocument = Parse(parser, """
    [@main]
    #IF
    TRUE
    #ACT
    BREAKNOW
    #SAY
    stop
    #IF
    TRUE
    #ACT
    TRACK
    #SAY
    later
    """);
var breakResult = breakExecutor.GotoLabel(breakDocument, new object(), new object(), new TestState(), "@main");
Check(breakResult.Outcome == NpcScriptExecutionOutcome.ActionProcessStopped &&
      breakResult.ExecutedProcedureCount == 1,
    "QuestActionProcess false stops later procedure blocks");
Check(breakHost.Sends.SequenceEqual([("stop", false)]),
    "a stopped block skips first-send but still performs Delphi's final accumulated say");
Check(!breakOrder.Contains("action:TRACK"), "actions after a false action result are not executed");

var unknownHost = new TestExecutionHost { TickCount = 2000 };
var unknownCommandHost = new TestCommandHost();
var unknownExecutor = NewExecutor(unknownCommandHost, unknownHost);
var unknownOrder = new List<string>();
RegisterStandardCommands(unknownExecutor, unknownOrder);
var unknownDocument = Parse(parser, """
    [@main]
    #IF
    TRUE
    #ACT
    TRACK
    #SAY
    never-send
    #IF
    TRUE
    #ACT
    UNKNOWN
    """);
Expect<NpcScriptExecutionException>(() => unknownExecutor.GotoLabel(
    unknownDocument, new object(), new object(), new TestState(), "@main"));
Check(unknownCommandHost.ConditionCalls == 0 && unknownOrder.Count == 0 && unknownHost.Sends.Count == 0,
    "unregistered commands fail during full-label preflight before condition/action/dialog side effects");

var loopHost = new TestExecutionHost { TickCount = 3000 };
var loopOrder = new List<string>();
var loopExecutor = NewExecutor(new TestCommandHost(), loopHost);
RegisterStandardCommands(loopExecutor, loopOrder);
var loopDocument = Parse(parser, """
    [@main]
    #ACT
    WHILE
    TRACK
    ENDWHILE
    AFTER
    """);
var loopResult = loopExecutor.GotoLabel(loopDocument, new object(), new object(), new TestState(), "@main");
Check(loopResult.Outcome == NpcScriptExecutionOutcome.Executed &&
      loopOrder.SequenceEqual(["action:WHILE", "action:AFTER"]),
    "WHILE is a registered system action and ENDWHILE is consumed as its delimiter");

var nestedLoopOrder = new List<string>();
var nestedLoopExecutor = NewExecutor(new TestCommandHost(), new TestExecutionHost { TickCount = 4000 });
RegisterStandardCommands(nestedLoopExecutor, nestedLoopOrder);
var nestedLoopDocument = Parse(parser, """
    [@main]
    #ACT
    TRACK
    WHILE
    WHILE
    ENDWHILE
    ENDWHILE
    """);
Expect<NpcScriptExecutionException>(() => nestedLoopExecutor.GotoLabel(
    nestedLoopDocument, new object(), new object(), new TestState(), "@main"));
Check(nestedLoopOrder.Count == 0, "unsupported nested WHILE fails preflight without action effects");

var deniedExecutor = NewExecutor(new TestCommandHost(), new TestExecutionHost { TickCount = 5000 });
var deniedDocument = Parse(parser, "[@hidden FALSE]\n#SAY\nprivate\n");
var denied = deniedExecutor.GotoLabel(deniedDocument, new object(), new object(), new TestState(), "@hidden", externalJump: true);
Check(denied.Outcome == NpcScriptExecutionOutcome.ExternalJumpDenied && denied.ReturnValue,
    "an existing label returns true even when Delphi denies an external jump");

var gotoLimitExecutor = NewExecutor(new TestCommandHost(), new TestExecutionHost { TickCount = 6000 }, gotoLimit: 1);
var gotoLimitDocument = Parse(parser, "[@main]\n");
var gotoState = new TestState();
Check(gotoLimitExecutor.JumpToLabel(gotoLimitDocument, new object(), new object(), gotoState, "@main").ReturnValue,
    "the first JmpToLable call is within the configured count");
var limited = gotoLimitExecutor.JumpToLabel(gotoLimitDocument, new object(), new object(), gotoState, "@main");
Check(limited.Outcome == NpcScriptExecutionOutcome.GotoCountLimit && !limited.ReturnValue && gotoState.ScriptGotoCount == 2,
    "JmpToLable increments first and rejects counts strictly above the configured limit");

var repeatedHost = new TestExecutionHost { TickCount = 7000 };
var repeatedExecutor = NewExecutor(new TestCommandHost(), repeatedHost, gotoLimit: 1);
var repeatedDocument = Parse(parser, "[@main]\n");
var repeatedState = new TestState { LastGotoLabel = "@main", LastGotoLabelTick = 6999, OneLabelGotoCount = 5 };
repeatedExecutor.GotoLabel(repeatedDocument, new object(), new object(), repeatedState, "@main");
Check(repeatedState.OneLabelGotoCount == 6,
    "same-label calls inside 80 milliseconds increment the same-label counter");
repeatedState.LastGotoLabelTick = uint.MaxValue - 1;
repeatedHost.TickCount = 2;
repeatedExecutor.GotoLabel(repeatedDocument, new object(), new object(), repeatedState, "@main");
Check(repeatedState.OneLabelGotoCount == 7,
    "same-label repeat detection uses M2Share.tick_diff wrap arithmetic");

var idleHost = new TestExecutionHost { TickCount = 1000 };
var idleExecutor = NewExecutor(new TestCommandHost(), idleHost);
var idleState = new TestState { LastGotoLabel = "@main", LastGotoLabelTick = 900, OneLabelGotoCount = 25 };
idleExecutor.GotoLabel(repeatedDocument, new object(), new object(), idleState, "@main");
Check(idleState.OneLabelGotoCount == 0,
    "a same-label call after 80 milliseconds resets the rapid-repeat counter");

Console.WriteLine("Wave26 NPC script executor checks passed.");

static NpcScriptExecutor NewExecutor(TestCommandHost commandHost, TestExecutionHost executionHost,
    int gotoLimit = 10) => new(commandHost, executionHost,
    new NpcScriptExecutionOptions(gotoLimit, TestCompiler.WhileCode, TestCompiler.EndWhileCode));

static void RegisterStandardCommands(NpcScriptExecutor executor, List<string> order)
{
    executor.RegisterCondition(TestCompiler.TrueCode, context =>
    {
        order.Add("condition:TRUE");
        return true;
    });
    executor.RegisterCondition(TestCompiler.FalseCode, context =>
    {
        order.Add("condition:FALSE");
        return false;
    });
    executor.RegisterAction(TestCompiler.SendNowCode, (context, control) =>
    {
        order.Add("action:SENDNOW");
        control.SendNpcSay = true;
    });
    executor.RegisterAction(TestCompiler.TrackCode, (context, control) =>
        order.Add("action:TRACK"));
    executor.RegisterAction(TestCompiler.BreakNowCode, (context, control) =>
    {
        order.Add("action:BREAKNOW");
        control.SendNpcSay = true;
        control.Break = true;
    });
    executor.RegisterAction(TestCompiler.WhileCode, (context, control) =>
    {
        order.Add("action:WHILE");
        control.BreakWhile = true;
    });
    executor.RegisterAction(TestCompiler.AfterCode, (context, control) =>
        order.Add("action:AFTER"));
}

static NpcScriptDocument Parse(NpcScriptParser parser, string source)
{
    NpcScriptParseResult result = parser.Parse(source, "wave26-test.txt");
    if (!result.Success || result.Document is null)
        throw new InvalidOperationException(string.Join(Environment.NewLine, result.Diagnostics));
    return result.Document;
}

static void Expect<TException>(Action action) where TException : Exception
{
    try
    {
        action();
    }
    catch (TException)
    {
        return;
    }
    throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

sealed class TestCompiler : INpcScriptCommandCompiler
{
    public const int TrueCode = 1;
    public const int FalseCode = 2;
    public const int SendNowCode = 10;
    public const int TrackCode = 11;
    public const int BreakNowCode = 12;
    public const int WhileCode = 90;
    public const int EndWhileCode = 91;
    public const int AfterCode = 13;

    public bool TryCompile(NpcScriptCommandSyntax syntax, out NpcCommandInfo? command, out string? error)
    {
        int code = syntax.Name.ToUpperInvariant() switch
        {
            "TRUE" when syntax.Kind == NpcScriptCommandKind.Condition => TrueCode,
            "FALSE" when syntax.Kind == NpcScriptCommandKind.Condition => FalseCode,
            "SENDNOW" when syntax.Kind == NpcScriptCommandKind.Action => SendNowCode,
            "TRACK" when syntax.Kind == NpcScriptCommandKind.Action => TrackCode,
            "BREAKNOW" when syntax.Kind == NpcScriptCommandKind.Action => BreakNowCode,
            "WHILE" when syntax.Kind == NpcScriptCommandKind.Action => WhileCode,
            "ENDWHILE" when syntax.Kind == NpcScriptCommandKind.Action => EndWhileCode,
            "AFTER" when syntax.Kind == NpcScriptCommandKind.Action => AfterCode,
            _ => 999
        };
        command = new NpcCommandInfo
        {
            CommandCode = code,
            CommandLine = syntax.CommandLine,
            Negate = syntax.Negate
        };
        error = null;
        return true;
    }
}

sealed class TestCommandHost : INpcCommandHost
{
    public int ConditionCalls { get; private set; }
    public object? ResolveConditionTarget(object npc, object user, NpcCommandInfo command) => user;
    public object? ResolveActionTarget(object npc, object user, NpcCommandInfo command) => user;
    public bool IsPlayerObject(object candidate) => true;
    public bool ResolveRawVariable(object playObject, string rawText, ref string text, ref int number) => true;
    public void ResolveVariable(object playObject, string expression, ref string text, ref int number) { }
    public bool HasPluginManager => false;
    public bool HookCondition(NpcCommandContext context) { ConditionCalls++; throw new InvalidOperationException("Unexpected plugin condition fallback."); }
    public void HookAction(NpcCommandContext context, ActionControl control) => throw new InvalidOperationException("Unexpected plugin action fallback.");
    public void LogScriptException(string kind, Exception exception, object npc, NpcCommandInfo command, string label = "") => throw new InvalidOperationException("Unexpected command exception log path.", exception);
    public void LogInfiniteLoop(object npc, NpcCommandInfo command) => throw new InvalidOperationException("Unexpected WHILE loop guard.");
}

sealed class TestExecutionHost : INpcScriptExecutionHost
{
    public uint TickCount { get; set; }
    public List<(string Message, bool First)> Sends { get; } = new();
    public List<string> LoopLimitLabels { get; } = new();
    public void SendMerchantSay(object npc, object player, string message, bool firstMessage) => Sends.Add((message, firstMessage));
    public void LogRepeatedLabelLimit(object npc, object player, string label) => LoopLimitLabels.Add(label);
}

sealed class TestState : INpcScriptExecutionState
{
    public int ScriptGotoCount { get; set; }
    public string LastGotoLabel { get; set; } = string.Empty;
    public uint LastGotoLabelTick { get; set; }
    public int OneLabelGotoCount { get; set; }
}
