using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.M2Engine;

var host = new ExceptionBoundaryHost();
var runtime = new NpcCommandRuntime(host);
object npc = new();
object user = new();

var builtInConditionFailure = new InvalidOperationException("built-in condition");
runtime.RegisterCondition(10, _ => throw builtInConditionFailure);
var andConditions = new NpcConditionList();
andConditions.Items.Add(new NpcCommandInfo { CommandCode = 10 });
Check(ReferenceEquals(Expect<InvalidOperationException>(() => runtime.CheckConditions(npc, user, andConditions)),
        builtInConditionFailure),
    "registered AND condition exception is rethrown unchanged");
Check(host.Logs.SequenceEqual([("Condition", 10, "")]), "registered AND condition failure is logged once");

host.Logs.Clear();
var builtInOrFailure = new InvalidOperationException("built-in OR condition");
runtime.RegisterCondition(11, _ => throw builtInOrFailure);
var orConditions = new NpcConditionList { Type = NpcConditionListType.Or };
orConditions.Items.Add(new NpcCommandInfo { CommandCode = 11 });
Check(ReferenceEquals(Expect<InvalidOperationException>(() => runtime.CheckConditions(npc, user, orConditions)),
        builtInOrFailure),
    "registered OR condition exception is rethrown unchanged");
Check(host.Logs.SequenceEqual([("Condition", 11, "")]), "registered OR condition failure is logged once");

host.Logs.Clear();
host.ConditionHookException = new InvalidOperationException("condition plugin");
var pluginCondition = new NpcConditionList();
pluginCondition.Items.Add(new NpcCommandInfo { CommandCode = 12 });
Check(ReferenceEquals(Expect<InvalidOperationException>(() => runtime.CheckConditions(npc, user, pluginCondition)),
        host.ConditionHookException),
    "condition plugin exception propagates unchanged");
Check(host.Logs.Count == 0 && host.ConditionHookCalls == 1,
    "condition plugin exception is not logged as a built-in handler error");

host.Logs.Clear();
host.ConditionHookCalls = 0;
host.ConditionHookException = new InvalidOperationException("condition OR plugin");
var pluginOrCondition = new NpcConditionList { Type = NpcConditionListType.Or };
pluginOrCondition.Items.Add(new NpcCommandInfo { CommandCode = NpcCommandRuntime.MaxNpcCommandCode });
Check(ReferenceEquals(Expect<InvalidOperationException>(() => runtime.CheckConditions(npc, user, pluginOrCondition)),
        host.ConditionHookException),
    "OR condition plugin exception propagates unchanged");
Check(host.Logs.Count == 0 && host.ConditionHookCalls == 1,
    "OR condition plugin exception is not logged as a built-in handler error");

host.ConditionHookException = null;
host.Logs.Clear();
var builtInActionFailure = new InvalidOperationException("built-in action");
runtime.RegisterAction(20, (_, _) => throw builtInActionFailure);
Check(ReferenceEquals(Expect<InvalidOperationException>(() => RunAction(runtime, npc, user, 20)), builtInActionFailure),
    "registered action exception is rethrown unchanged");
Check(host.Logs.SequenceEqual([("Action", 20, "@test")]), "registered action failure is logged with its label");

host.Logs.Clear();
host.ActionHookException = new InvalidOperationException("action plugin");
Check(ReferenceEquals(Expect<InvalidOperationException>(() => RunAction(runtime, npc, user,
        NpcCommandRuntime.MaxNpcCommandCode)), host.ActionHookException),
    "action plugin exception propagates unchanged");
Check(host.Logs.Count == 0 && host.ActionHookCalls == 1,
    "action plugin exception is not logged as a built-in handler error");

host.ActionHookException = null;
host.ActionHookCalls = 0;
host.Logs.Clear();
var whileHeaderFailure = new InvalidOperationException("while header");
runtime.RegisterAction(30, (_, _) => throw whileHeaderFailure);
Check(ReferenceEquals(Expect<InvalidOperationException>(() => RunActions(runtime, npc, user,
        [new NpcCommandInfo { CommandCode = 30 }, new NpcCommandInfo { CommandCode = 31 }],
        whileCode: 30, endWhileCode: 31)), whileHeaderFailure),
    "WHILE header handler exception propagates unchanged");
Check(host.Logs.Count == 0, "Delphi WHILE header handler failure is outside its logging catch");

var whileBodyFailure = new InvalidOperationException("while body");
runtime.RegisterAction(40, (_, _) => { });
runtime.RegisterAction(41, (_, _) => throw whileBodyFailure);
Check(ReferenceEquals(Expect<InvalidOperationException>(() => RunActions(runtime, npc, user,
        [new NpcCommandInfo { CommandCode = 40 }, new NpcCommandInfo { CommandCode = 41 },
            new NpcCommandInfo { CommandCode = 42 }], whileCode: 40, endWhileCode: 42)), whileBodyFailure),
    "WHILE-body built-in action exception propagates unchanged");
Check(host.Logs.SequenceEqual([("Action", 41, "@test")]),
    "registered WHILE-body action failure follows Delphi's logging catch");

host.Logs.Clear();
host.ActionHookException = new InvalidOperationException("while-body plugin");
runtime.RegisterAction(43, (_, _) => { });
Check(ReferenceEquals(Expect<InvalidOperationException>(() => RunActions(runtime, npc, user,
        [new NpcCommandInfo { CommandCode = 43 },
            new NpcCommandInfo { CommandCode = NpcCommandRuntime.MaxNpcCommandCode },
            new NpcCommandInfo { CommandCode = 42 }], whileCode: 43, endWhileCode: 42)), host.ActionHookException),
    "WHILE-body plugin exception propagates unchanged");
Check(host.Logs.Count == 0 && host.ActionHookCalls == 1,
    "WHILE-body plugin exception bypasses the built-in-handler logging catch");

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "HandleNpcCmds.pas"));
Check(ConditionHookIsOutsideHandlerCatch(delphi, "function QuestCheckConditionOr", "function QuestCheckCondition("),
    "Delphi OR condition plugin hook follows the built-in handler exception block");
Check(ConditionHookIsOutsideHandlerCatch(delphi, "function QuestCheckCondition(", "function QuestActionProcess("),
    "Delphi AND condition plugin hook follows the built-in handler exception block");
string actionRoutine = Between(delphi, "function QuestActionProcess(", "initialization");
int whileHeaderCall = actionRoutine.IndexOf("ActionCmdArray[QuestActionInfo.nCMDCode](Npc, BaseObject, PlayObject, QuestActionInfo, boSendNpcSay, boBreakWhile)", StringComparison.Ordinal);
int bodyTry = actionRoutine.IndexOf("try", whileHeaderCall, StringComparison.Ordinal);
int whileBodyCall = actionRoutine.IndexOf("ActionCmdArray[QuestActionInfo.nCMDCode](", bodyTry, StringComparison.Ordinal);
Check(whileHeaderCall >= 0 && bodyTry > whileHeaderCall && whileBodyCall > bodyTry,
    "Delphi WHILE header invocation is outside the action catch and loop-body invocation is inside it");

Console.WriteLine("Wave37/011 HandleNpcCmds exception-boundary checks passed.");

static bool ConditionHookIsOutsideHandlerCatch(string source, string start, string end)
{
    string routine = Between(source, start, end);
    int handlerCall = routine.IndexOf("ConditionCmdArray[QuestConditionInfo.nCMDCode]", StringComparison.Ordinal);
    int hookCall = routine.IndexOf("HookNpcConditionProcess", StringComparison.Ordinal);
    int exceptionLog = routine.IndexOf("Condition脚本异常", StringComparison.Ordinal);
    return handlerCall >= 0 && hookCall > handlerCall && exceptionLog > handlerCall && exceptionLog < hookCall;
}

static string Between(string source, string start, string end)
{
    int startIndex = source.LastIndexOf(start, StringComparison.Ordinal);
    int endIndex = source.IndexOf(end, startIndex + start.Length, StringComparison.Ordinal);
    Check(startIndex >= 0 && endIndex > startIndex, $"source range for {start} exists");
    return source[startIndex..endIndex];
}

static bool RunAction(NpcCommandRuntime runtime, object npc, object user, int code) =>
    RunActions(runtime, npc, user, [new NpcCommandInfo { CommandCode = code }]);

static bool RunActions(NpcCommandRuntime runtime, object npc, object user, IReadOnlyList<NpcCommandInfo> actions,
    int whileCode = 90, int endWhileCode = 91)
{
    bool sendNpcSay = false;
    return runtime.ExecuteActions(npc, "@test", user, actions, ref sendNpcSay, whileCode, endWhileCode, gotoLimit: 10);
}

static TException Expect<TException>(Func<bool> action) where TException : Exception
{
    try
    {
        _ = action();
    }
    catch (TException exception)
    {
        return exception;
    }
    throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

sealed class ExceptionBoundaryHost : INpcCommandHost
{
    public List<(string Kind, int CommandCode, string Label)> Logs { get; } = new();
    public int ConditionHookCalls { get; set; }
    public int ActionHookCalls { get; set; }
    public Exception? ConditionHookException { get; set; }
    public Exception? ActionHookException { get; set; }
    public object? ResolveConditionTarget(object npc, object user, NpcCommandInfo command) => user;
    public object? ResolveActionTarget(object npc, object user, NpcCommandInfo command) => user;
    public bool IsPlayerObject(object candidate) => true;
    public bool ResolveRawVariable(object playObject, string rawText, ref string text, ref int number) => false;
    public void ResolveVariable(object playObject, string expression, ref string text, ref int number) { }
    public bool HookCondition(NpcCommandContext context)
    {
        ConditionHookCalls++;
        if (ConditionHookException is not null)
            throw ConditionHookException;
        return false;
    }
    public void HookAction(NpcCommandContext context, ActionControl control)
    {
        ActionHookCalls++;
        if (ActionHookException is not null)
            throw ActionHookException;
    }
    public void LogScriptException(string kind, Exception exception, object npc, NpcCommandInfo command, string label = "") =>
        Logs.Add((kind, command.CommandCode, label));
    public void LogInfiniteLoop(object npc, NpcCommandInfo command) { }
}
