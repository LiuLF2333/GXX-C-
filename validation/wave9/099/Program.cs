using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
using GameOfGeeM2.CSharp.M2Engine;
using System.Text.RegularExpressions;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

int handlerCalls = 0;
int hookCalls = 0;
bool Handler() { handlerCalls++; return false; }
bool Hook() { hookCalls++; return false; }

// The isolated policy preserves the result passed for a valid unassigned slot;
// the OR caller supplies its false accumulator.
Check(Wave9_099_NpcConditionDispatchPolicy.Dispatch(17, 1000, false, true, true, Handler, Hook),
    "valid unassigned command preserves current condition result");
Check(handlerCalls == 0 && hookCalls == 0, "valid unassigned command invokes neither callback");

Check(!Wave9_099_NpcConditionDispatchPolicy.Dispatch(17, 1000, true, true, true, Handler, Hook),
    "assigned built-in command result is used");
Check(handlerCalls == 1 && hookCalls == 0, "assigned built-in takes precedence over plugin hook");

Check(!Wave9_099_NpcConditionDispatchPolicy.Dispatch(0, 1000, false, true, true, Handler, Hook),
    "out-of-range code dispatches to plugin hook");
Check(handlerCalls == 1 && hookCalls == 1, "invalid code invokes hook once");

Check(Wave9_099_NpcConditionDispatchPolicy.Dispatch(1000, 1000, false, false, true, Handler, null),
    "invalid code without plugin preserves current result");
Check(hookCalls == 1, "missing plugin does not invoke hook");

var host = new DispatchTestHost();
var runtime = new NpcCommandRuntime(host);
var npc = new object();
var user = new object();

var validUnassignedOr = new NpcConditionList { Type = NpcConditionListType.Or };
validUnassignedOr.Items.Add(new NpcCommandInfo { CommandCode = 17 });
Check(!runtime.CheckConditions(npc, user, validUnassignedOr),
    "OR caller treats a valid unassigned command as false");
Check(host.HookCalls == 0, "OR caller does not route valid unassigned command to plugin");

var negatedValidUnassignedOr = new NpcConditionList { Type = NpcConditionListType.Or };
negatedValidUnassignedOr.Items.Add(new NpcCommandInfo { CommandCode = 17, Negate = true });
Check(runtime.CheckConditions(npc, user, negatedValidUnassignedOr),
    "OR caller negates the false result of a valid unassigned command");
Check(host.HookCalls == 0, "negated valid unassigned command still avoids plugin hook");

var pluginOr = new NpcConditionList { Type = NpcConditionListType.Or };
pluginOr.Items.Add(new NpcCommandInfo { CommandCode = 1000 });
host.HookResult = true;
Check(runtime.CheckConditions(npc, user, pluginOr), "OR caller uses plugin result for out-of-range command");
Check(host.HookCalls == 1, "out-of-range OR command invokes plugin once");

runtime.RegisterCondition(17, _ => true);
var assignedOr = new NpcConditionList { Type = NpcConditionListType.Or };
assignedOr.Items.Add(new NpcCommandInfo { CommandCode = 17 });
Check(runtime.CheckConditions(npc, user, assignedOr), "OR caller uses an assigned built-in handler");
Check(host.HookCalls == 1, "assigned built-in OR command does not invoke plugin");

// The separate minimum-true-count path intentionally differs in Delphi: an
// in-range unassigned code reaches the plugin there when a plugin manager exists.
var minTrueAssignedness = new NpcConditionList();
minTrueAssignedness.Items.Add(new NpcCommandInfo { CommandCode = 18 });
Check(runtime.CheckConditions(npc, user, minTrueAssignedness),
    "minimum-true-count path keeps its plugin fallback for valid unassigned commands");
Check(host.HookCalls == 2, "minimum-true-count path invokes plugin for valid unassigned command");

// Without a plugin manager, Delphi leaves Result unchanged in the AND/min-true
// branch too. Starting from true lets this unassigned item satisfy the quota.
host.HasPluginManager = false;
runtime.RegisterCondition(19, _ => false);
var minTrueNoPlugin = new NpcConditionList { TrueCount = 1 };
minTrueNoPlugin.Items.Add(new NpcCommandInfo { CommandCode = 18 });
minTrueNoPlugin.Items.Add(new NpcCommandInfo { CommandCode = 19 });
Check(runtime.CheckConditions(npc, user, minTrueNoPlugin),
    "minimum-true-count path preserves current true result for valid unassigned command without plugin");
Check(host.HookCalls == 2, "no-plugin minimum-true-count path does not invoke hook");

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "HandleNpcCmds.pas"));
int orStart = delphi.IndexOf("function QuestCheckConditionOr", StringComparison.Ordinal);
int andStart = delphi.IndexOf("function QuestCheckCondition(", orStart, StringComparison.Ordinal);
int actionStart = delphi.IndexOf("function QuestActionProcess(", andStart, StringComparison.Ordinal);
Check(orStart >= 0 && andStart > orStart && actionStart > andStart,
    "Delphi condition routines can be isolated for dispatch checks");
string orRoutine = delphi[orStart..andStart];
string andRoutine = delphi[andStart..actionStart];
Check(Regex.IsMatch(orRoutine,
        @"if\s*\(QuestConditionInfo\.nCMDCode\s*>=\s*1\)\s*and\s*\(QuestConditionInfo\.nCMDCode\s*<\s*MAXNPCCMDCODE\)\s*then\s*begin\s*if\s+Assigned\(ConditionCmdArray\[QuestConditionInfo\.nCMDCode\]\)\s*then") &&
      Regex.IsMatch(orRoutine, @"end\s*else if\s*\(g_PluginManager\s*<>\s*nil\)\s*then"),
    "Delphi OR path leaves valid unassigned codes untouched and hooks out-of-range codes");
Check(Regex.IsMatch(andRoutine,
        @"if\s*\(QuestConditionInfo\.nCMDCode\s*>=\s*1\)\s*//\s*and\s*\(QuestConditionInfo\.nCMDCode\s*<\s*MAXNPCCMDCODE\)\s*//\s*and\s+Assigned\(ConditionCmdArray\[QuestConditionInfo\.nCMDCode\]\)\s*then") &&
      Regex.IsMatch(andRoutine, @"else if\s+g_PluginManager\s*<>\s*nil\s+then"),
    "Delphi minimum-true-count path hooks valid unassigned codes");

Console.WriteLine("Wave9/099 NPC condition dispatch checks passed.");

sealed class DispatchTestHost : INpcCommandHost
{
    public int HookCalls { get; private set; }
    public bool HookResult { get; set; }
    public bool HasPluginManager { get; set; } = true;

    public object? ResolveConditionTarget(object npc, object user, NpcCommandInfo command) => new object();
    public object? ResolveActionTarget(object npc, object user, NpcCommandInfo command) => new object();
    public bool IsPlayerObject(object candidate) => false;
    public bool ResolveRawVariable(object playObject, string rawText, ref string text, ref int number) => false;
    public void ResolveVariable(object playObject, string expression, ref string text, ref int number) { }
    public bool HookCondition(NpcCommandContext context)
    {
        HookCalls++;
        return HookResult;
    }
    public void HookAction(NpcCommandContext context, ActionControl control) { }
    public void LogScriptException(string kind, Exception exception, object npc, NpcCommandInfo command, string label = "") { }
    public void LogInfiniteLoop(object npc, NpcCommandInfo command) { }
}
