using System;
using System.Collections.Generic;
using System.Linq;
using GameOfGeeM2.CSharp.M2Engine;
using static GameOfGeeM2.CSharp.M2Engine.NpcConditionListType;

CheckSourceAnchors();
CheckConstructionAndCapacity();
CheckConditionDispatchAndLists();
CheckParameterExpansion();
CheckActionDispatch();
CheckWhileExecution();
CheckTextAndDiagnostics();

Console.WriteLine("Wave39/018 HandleNpcCmds checks passed.");

static void CheckSourceAnchors()
{
    string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "HandleNpcCmds.pas"));
    Check(source.Contains("MAXNPCCMDCODE = 1000;", StringComparison.Ordinal),
        "Delphi command code limit");
    Check(source.Contains("array [1 .. MAXNPCCMDCODE - 1]", StringComparison.Ordinal),
        "Delphi condition/action arrays use the 1..999 slots");
    Check(source.Contains("g_sNpcParam0 := '';", StringComparison.Ordinal) &&
          source.Contains("g_sNpcParam9 := '';", StringComparison.Ordinal),
        "Delphi action entry clears all string parameter slots to empty strings");
    Check(source.Contains("g_nNpcParam0 := 0;", StringComparison.Ordinal) &&
          source.Contains("g_nNpcParam9 := 0;", StringComparison.Ordinal),
        "Delphi action entry clears all numeric parameter slots");
    Check(source.Contains("ClearBatchList;", StringComparison.Ordinal),
        "Delphi action entry clears the batch list");
    Check(source.Contains("if ConditionList.Count <= ConditionList.TrueCount then", StringComparison.Ordinal),
        "Delphi true-count reset boundary");
    Check(source.Contains("for I := 0 to ConditionList.Count - 1 do", StringComparison.Ordinal),
        "Delphi condition loops capture the count before iteration");
    Check(source.Contains(
            "ActionCmdArray[QuestActionInfo.nCMDCode](Npc, BaseObject, PlayObject, QuestActionInfo, boSendNpcSay, boBreakWhile);",
            StringComparison.Ordinal),
        "Delphi WHILE header is a direct registered-callback invocation");
    Check(source.Contains("boBreakWhile := False;", StringComparison.Ordinal) &&
          source.Contains("ActionCmdArray[QuestActionInfo.nCMDCode](Npc, BaseObject, PlayObject, QuestActionInfo, boSendNpcSay, boBreakWhile);", StringComparison.Ordinal),
        "Delphi WHILE loop passes the shared break-while variable");
    Check(source.Contains("if nRunWhileCount > Max(g_Config.nLimitScriptGotoCount * 5, 1000) then", StringComparison.Ordinal),
        "Delphi WHILE loop guard threshold");
}

static void CheckConstructionAndCapacity()
{
    var state = new MemoryState();
    var host = new FakeNpcHost(state);
    var runtime = new NpcCommandRuntime(host);

    Check(runtime.StringParameters.Length == 10, "runtime has ten string parameter slots");
    Check(runtime.NumericParameters.Length == 10, "runtime has ten numeric parameter slots");
    Check(runtime.StringParameters.All(value => value == string.Empty),
        "runtime string parameter slots start as empty strings, not null");
    Check(runtime.NumericParameters.All(value => value == 0),
        "runtime numeric parameter slots start at zero");

    var command = new NpcCommandInfo();
    Check(command.CommandLine == string.Empty && command.CommandCode == 0 && !command.Negate,
        "default command record uses Delphi empty/zero defaults");
    Check(command.Parameters.Length == 10, "command record has ten fixed parameter slots");
    Check(command.Parameters.All(parameter =>
            parameter.RawText == string.Empty && parameter.Text == string.Empty &&
            parameter.Number == 0 && parameter.VariableAttribute == 0),
        "unused command parameter slots start as empty strings and zero values");

    runtime.RegisterCondition(1, _ => true);
    runtime.RegisterCondition(999, _ => false);
    runtime.RegisterAction(1, (_, _) => { });
    runtime.RegisterAction(999, (_, _) => { });
    Expect<ArgumentOutOfRangeException>(() => runtime.RegisterCondition(0, _ => true));
    Expect<ArgumentOutOfRangeException>(() => runtime.RegisterCondition(1000, _ => true));
    Expect<ArgumentOutOfRangeException>(() => runtime.RegisterAction(0, (_, _) => { }));
    Expect<ArgumentOutOfRangeException>(() => runtime.RegisterAction(1000, (_, _) => { }));
    Expect<ArgumentNullException>(() => runtime.RegisterCondition(2, null!));
    Expect<ArgumentNullException>(() => runtime.RegisterAction(2, null!));

    var batch = new BatchMoveInfo(" 地图 😀 ", -1, 7, 250);
    runtime.AddBatchMove(batch);
    Check(runtime.BatchMoves.SequenceEqual([batch]),
        "batch move records retain strings without trimming or transcoding");
}

static void CheckConditionDispatchAndLists()
{
    object npc = new();
    object user = new();

    {
        var runtime = new NpcCommandRuntime(new FakeNpcHost(new MemoryState()));
        Check(runtime.CheckConditions(npc, user, new NpcConditionList()),
            "empty AND condition list preserves Delphi's initial true result");
        Check(!runtime.CheckConditions(npc, user, Conditions(NpcConditionListType.Or)),
            "empty OR condition list preserves Delphi's initial false result");
    }

    {
        var runtime = new NpcCommandRuntime(new FakeNpcHost(new MemoryState()));
        int falseCalls = 0;
        int trueCalls = 0;
        runtime.RegisterCondition(10, _ =>
        {
            falseCalls++;
            return false;
        });
        runtime.RegisterCondition(11, _ =>
        {
            trueCalls++;
            return true;
        });

        NpcConditionList reset = Conditions(NpcConditionListType.And, 2, MakeCommand(10), MakeCommand(11));
        Check(!runtime.CheckConditions(npc, user, reset),
            "TrueCount equal to item count resets to zero and applies ordinary AND");
        Check(reset.TrueCount == 0 && falseCalls == 1 && trueCalls == 0,
            "TrueCount reset is written before evaluation and a failed ordinary AND short-circuits");

        falseCalls = 0;
        trueCalls = 0;
        NpcConditionList quota = Conditions(NpcConditionListType.And, 1, MakeCommand(10), MakeCommand(11));
        Check(runtime.CheckConditions(npc, user, quota),
            "minimum-true-count succeeds when the quota is reached");
        Check(quota.TrueCount == 1 && falseCalls == 1 && trueCalls == 1,
            "a positive quota continues past a false result and preserves an in-range TrueCount");

        falseCalls = 0;
        trueCalls = 0;
        NpcConditionList allRequired = Conditions(NpcConditionListType.And, 0, MakeCommand(10), MakeCommand(11));
        Check(!runtime.CheckConditions(npc, user, allRequired) && falseCalls == 1 && trueCalls == 0,
            "ordinary AND still short-circuits on the first false result");
    }

    {
        var host = new FakeNpcHost(new MemoryState()) { ConditionHookResult = true };
        var runtime = new NpcCommandRuntime(host);
        Check(runtime.CheckConditions(npc, user, Conditions(And, 0, MakeCommand(0))),
            "AND path routes command code zero to a plugin manager");
        Check(runtime.CheckConditions(npc, user, Conditions(And, 0, MakeCommand(1000))),
            "AND path routes command code 1000 to a plugin manager");
        Check(runtime.CheckConditions(npc, user, Conditions(And, 0, MakeCommand(77))),
            "AND path routes a valid unassigned code to a plugin manager");
        Check(host.ConditionHookCalls == 3, "AND plugin fallback invokes the hook for all three codes");

        runtime.RegisterCondition(78, _ => false);
        Check(!runtime.CheckConditions(npc, user, Conditions(And, 0, MakeCommand(78))) &&
              host.ConditionHookCalls == 3,
            "an assigned AND handler takes precedence over the plugin manager");

        host.HasPluginManager = false;
        Check(runtime.CheckConditions(npc, user, Conditions(And, 0, MakeCommand(79))),
            "AND path without a plugin preserves the current true accumulator");
        Check(runtime.CheckConditions(npc, user, Conditions(And, 0, MakeCommand(1000))),
            "out-of-range AND condition without a plugin preserves the current result");
        Check(host.ConditionHookCalls == 3, "missing plugin manager suppresses fallback hooks");
    }

    {
        var host = new FakeNpcHost(new MemoryState()) { ConditionHookResult = true };
        var runtime = new NpcCommandRuntime(host);
        Check(!runtime.CheckConditions(npc, user, Conditions(Or, 0, MakeCommand(77))),
            "OR path leaves an in-range unassigned slot at false");
        Check(runtime.CheckConditions(npc, user, Conditions(Or, 0, MakeNegated(77))),
            "OR path negates the preserved false result for an unassigned slot");
        Check(host.ConditionHookCalls == 0,
            "OR path does not send a valid unassigned slot to the plugin manager");

        Check(runtime.CheckConditions(npc, user, Conditions(Or, 0, MakeCommand(1000))),
            "OR path routes an out-of-range code to the plugin manager");
        Check(host.ConditionHookCalls == 1, "out-of-range OR plugin hook runs exactly once");

        runtime.RegisterCondition(12, _ => true);
        Check(runtime.CheckConditions(npc, user, Conditions(Or, 0, MakeCommand(12))) &&
              host.ConditionHookCalls == 1,
            "assigned OR handler takes precedence over the plugin manager");

        host.HasPluginManager = false;
        Check(!runtime.CheckConditions(npc, user, Conditions(Or, 0, MakeCommand(1000))) &&
              host.ConditionHookCalls == 1,
            "out-of-range OR code without a plugin preserves false");
    }

    {
        var state = new MemoryState();
        var host = new FakeNpcHost(state);
        var runtime = new NpcCommandRuntime(host);
        host.ConditionTargetResolver = (_, _, _) => null;
        int handlerCalls = 0;
        runtime.RegisterCondition(5, _ =>
        {
            handlerCalls++;
            return true;
        });

        NpcConditionList negated = Conditions(And, 0, MakeNegated(5));
        Check(runtime.CheckConditions(npc, user, negated) && handlerCalls == 0,
            "missing AND target returns boNot directly and skips dispatch");
        Check(!runtime.CheckConditions(npc, user, Conditions(Or, 0, MakeCommand(5))) && handlerCalls == 0,
            "missing OR target returns false for a non-negated condition");
        Check(runtime.CheckConditions(npc, user, Conditions(Or, 0, MakeNegated(5))) && handlerCalls == 0,
            "missing OR target returns true for a negated condition");
        Check(!runtime.CheckConditions(npc, user,
                Conditions(And, 1, MakeNegated(5), MakeCommand(5))) && handlerCalls == 0,
            "positive TrueCount still overwrites a missing-target boNot result after the loop breaks");
    }

    {
        var state = new MemoryState();
        var host = new FakeNpcHost(state);
        var runtime = new NpcCommandRuntime(host);
        int secondCalls = 0;
        var andItems = new List<NpcCommandInfo> { MakeCommand(10), MakeCommand(11) };
        runtime.RegisterCondition(10, _ =>
        {
            andItems.Add(MakeCommand(12));
            return true;
        });
        runtime.RegisterCondition(11, _ =>
        {
            secondCalls++;
            return true;
        });
        runtime.RegisterCondition(12, _ =>
        {
            throw new CheckFailedException("condition appended during AND iteration must not execute");
        });
        var andList = new NpcConditionList();
        andList.Items.AddRange(andItems);
        Check(runtime.CheckConditions(npc, user, andList) && secondCalls == 1,
            "AND loop uses the initial item count while indexing the live list");

        secondCalls = 0;
        var orItems = new List<NpcCommandInfo> { MakeCommand(20), MakeCommand(22) };
        runtime.RegisterCondition(20, _ =>
        {
            orItems.Add(MakeCommand(21));
            return false;
        });
        runtime.RegisterCondition(22, _ =>
        {
            secondCalls++;
            return true;
        });
        runtime.RegisterCondition(21, _ =>
        {
            throw new CheckFailedException("condition appended during OR iteration must not execute");
        });
        var orList = new NpcConditionList { Type = Or };
        orList.Items.AddRange(orItems);
        Check(runtime.CheckConditions(npc, user, orList) && secondCalls == 1,
            "OR loop uses the initial item count while indexing the live list");
    }

    {
        var host = new FakeNpcHost(new MemoryState());
        var runtime = new NpcCommandRuntime(host);
        Exception andFailure = new InvalidOperationException("AND handler");
        runtime.RegisterCondition(20, _ => throw andFailure);
        Check(ReferenceEquals(Expect<InvalidOperationException>(() =>
                runtime.CheckConditions(npc, user, Conditions(And, 0, MakeCommand(20)))), andFailure),
            "AND registered condition exception propagates unchanged");
        Check(host.ScriptLogs.SequenceEqual([("Condition", 20, string.Empty)]),
            "AND registered condition exception is logged once without an action label");

        host.ScriptLogs.Clear();
        Exception hookFailure = new InvalidOperationException("condition hook");
        host.ConditionHookOverride = _ => throw hookFailure;
        Check(ReferenceEquals(Expect<InvalidOperationException>(() =>
                runtime.CheckConditions(npc, user, Conditions(And, 0, MakeCommand(77)))), hookFailure),
            "AND plugin condition exception propagates unchanged");
        Check(host.ScriptLogs.Count == 0, "AND plugin condition exception bypasses handler logging");

        host.ConditionHookOverride = null;
        Exception orFailure = new InvalidOperationException("OR handler");
        runtime.RegisterCondition(21, _ => throw orFailure);
        Check(ReferenceEquals(Expect<InvalidOperationException>(() =>
                runtime.CheckConditions(npc, user, Conditions(Or, 0, MakeCommand(21)))), orFailure),
            "OR registered condition exception propagates unchanged");
        Check(host.ScriptLogs.SequenceEqual([("Condition", 21, string.Empty)]),
            "OR registered condition exception is logged once");

        host.ScriptLogs.Clear();
        host.ConditionHookOverride = _ => throw hookFailure;
        Check(ReferenceEquals(Expect<InvalidOperationException>(() =>
                runtime.CheckConditions(npc, user, Conditions(Or, 0, MakeCommand(1000)))), hookFailure),
            "OR plugin condition exception propagates unchanged");
        Check(host.ScriptLogs.Count == 0, "OR plugin condition exception bypasses handler logging");

        host.ConditionHookOverride = null;
        host.ScriptLogs.Clear();
        Exception targetFailure = new InvalidOperationException("condition target");
        host.ConditionTargetResolver = (_, _, _) => throw targetFailure;
        Check(ReferenceEquals(Expect<InvalidOperationException>(() =>
                runtime.CheckConditions(npc, user, Conditions(And, 0, MakeCommand(22)))), targetFailure),
            "condition target resolver exception propagates unchanged");
        Check(host.ScriptLogs.Count == 0, "condition target resolver failure is not logged as a handler error");
    }
}

static void CheckParameterExpansion()
{
    object npc = new();
    object user = new();

    {
        var state = new MemoryState();
        var host = new FakeNpcHost(state);
        var runtime = new NpcCommandRuntime(host);
        object play = new();
        host.ConditionTargetResolver = (_, _, _) => play;
        host.PlayerPredicate = candidate => ReferenceEquals(candidate, play);
        for (int i = 0; i < 10; i++)
        {
            runtime.StringParameters[i] = "sentinel-s" + i;
            runtime.NumericParameters[i] = 500 + i;
        }

        int rawCalls = 0;
        int variableCalls = 0;
        host.RawVariableResolver = (object playObject, string rawText, ref string text, ref int number) =>
        {
            rawCalls++;
            Check(ReferenceEquals(playObject, play), "condition raw expansion uses selected PlayObject");
            state.Events.Add("raw:" + rawText);
            if (rawText == "<$RAW0>")
            {
                text = "<expanded>";
                number = 11;
                return false;
            }
            if (rawText == "literal")
            {
                text = "literal-out";
                number = 22;
                return true;
            }
            throw new CheckFailedException("unexpected raw parameter " + rawText);
        };
        host.VariableResolver = (object playObject, string expression, ref string text, ref int number) =>
        {
            variableCalls++;
            Check(ReferenceEquals(playObject, play), "condition second-stage expansion uses selected PlayObject");
            state.Events.Add("var:" + expression);
            text = "final";
            number = 33;
        };

        var command = MakeCommand(10,
            VariableParameter("<$RAW0>", 1, "old", -1),
            VariableParameter("literal", 2, "initial", -2),
            VariableParameter("keep", 0, "keep-text", 42));
        runtime.RegisterCondition(10, context =>
        {
            NpcCommandInfo dispatched = context.Command;
            Check(dispatched.Parameters[0].RawText == "<$RAW0>" &&
                  dispatched.Parameters[0].Text == "final" &&
                  dispatched.Parameters[0].Number == 33,
                "condition slot one is expanded in place from raw text");
            Check(dispatched.Parameters[1].RawText == "literal" &&
                  dispatched.Parameters[1].Text == "literal-out" &&
                  dispatched.Parameters[1].Number == 22,
                "condition slot two stops after the raw pass when requested");
            Check(dispatched.Parameters[2].Text == "keep-text" &&
                  dispatched.Parameters[2].Number == 42,
                "condition slot with VariableAttribute zero is not expanded");
            return true;
        });

        Check(runtime.CheckConditions(npc, user, Conditions(And, 0, command)),
            "condition parameter expansion reaches the handler");
        Check(rawCalls == 2 && variableCalls == 1, "condition expansion call counts follow stop-parsing flags");
        Check(state.Events.SequenceEqual(["raw:<$RAW0>", "var:<expanded>", "raw:literal"]),
            "condition expansion performs raw then second-stage calls in slot order");
        Check(runtime.StringParameters.SequenceEqual(Enumerable.Range(0, 10).Select(i => "sentinel-s" + i)),
            "condition expansion does not populate the action-global string parameter slots");
        Check(runtime.NumericParameters.SequenceEqual(Enumerable.Range(500, 10)),
            "condition expansion does not populate the action-global numeric parameter slots");
    }

    {
        var host = new FakeNpcHost(new MemoryState());
        var runtime = new NpcCommandRuntime(host);
        int rawCalls = 0;
        int variableCalls = 0;
        host.RawVariableResolver = (object _, string rawText, ref string text, ref int number) =>
        {
            rawCalls++;
            text = rawCalls == 1 ? "first" : "second";
            number = rawCalls;
            return rawCalls == 2;
        };
        host.VariableResolver = (object _, string expression, ref string text, ref int number) =>
        {
            variableCalls++;
            text = "final-" + expression;
            number += 10;
        };
        var command = MakeCommand(1, VariableParameter("$RAW", 1));
        runtime.RegisterCondition(1, _ => true);
        Check(runtime.CheckConditions(npc, user, Conditions(And, 0, command)),
            "first repeated condition expansion completes");
        Check(command.Parameters[0].Text == "final-first" && command.Parameters[0].Number == 11,
            "first repeated expansion stores its final value");
        Check(runtime.CheckConditions(npc, user, Conditions(And, 0, command)),
            "second repeated condition expansion completes");
        Check(command.Parameters[0].RawText == "$RAW" &&
              command.Parameters[0].Text == "second" &&
              command.Parameters[0].Number == 2,
            "repeated expansion restarts from RawText rather than the previous Text");
        Check(rawCalls == 2 && variableCalls == 1,
            "repeated expansion again honors stop parsing after raw resolution");
    }

    {
        var host = new FakeNpcHost(new MemoryState());
        var runtime = new NpcCommandRuntime(host);
        Exception rawFailure = new InvalidOperationException("raw variable");
        host.RawVariableResolver = (object _, string rawText, ref string text, ref int number) =>
        {
            text = "partial-raw";
            number = 5;
            throw rawFailure;
        };
        var rawCommand = MakeCommand(10, VariableParameter("raw", 1));
        Check(ReferenceEquals(Expect<InvalidOperationException>(() =>
                runtime.CheckConditions(npc, user, Conditions(And, 0, rawCommand))), rawFailure),
            "raw variable exception propagates unchanged from condition processing");
        Check(rawCommand.Parameters[0].Text == "partial-raw" && rawCommand.Parameters[0].Number == 5,
            "raw variable ref mutations persist when the host throws");
        Check(host.ScriptLogs.Count == 0, "raw variable exception is not logged as a handler error");

        Exception variableFailure = new InvalidOperationException("second-stage variable");
        host.RawVariableResolver = (object _, string rawText, ref string text, ref int number) =>
        {
            text = "step-one";
            number = 6;
            return false;
        };
        host.VariableResolver = (object _, string expression, ref string text, ref int number) =>
        {
            text = "step-two";
            number = 7;
            throw variableFailure;
        };
        var variableCommand = MakeCommand(11, VariableParameter("raw2", 1));
        Check(ReferenceEquals(Expect<InvalidOperationException>(() =>
                runtime.CheckConditions(npc, user, Conditions(And, 0, variableCommand))), variableFailure),
            "second-stage variable exception propagates unchanged from condition processing");
        Check(variableCommand.Parameters[0].Text == "step-two" && variableCommand.Parameters[0].Number == 7,
            "second-stage variable ref mutations persist when the host throws");
        Check(host.ScriptLogs.Count == 0, "second-stage variable exception is not logged as a handler error");
    }

    {
        var host = new FakeNpcHost(new MemoryState());
        var runtime = new NpcCommandRuntime(host);
        object nonPlayer = new();
        object player = new();
        host.ConditionTargetResolver = (_, _, command) => command.CommandCode == 31 ? player : nonPlayer;
        host.PlayerPredicate = candidate => ReferenceEquals(candidate, player);
        bool? nonPlayerIsUser = null;
        bool? playerIsBase = null;
        runtime.RegisterCondition(30, context =>
        {
            nonPlayerIsUser = ReferenceEquals(context.PlayObject, user) &&
                              ReferenceEquals(context.BaseObject, nonPlayer);
            return true;
        });
        runtime.RegisterCondition(31, context =>
        {
            playerIsBase = ReferenceEquals(context.PlayObject, player) &&
                           ReferenceEquals(context.BaseObject, player);
            return true;
        });
        Check(runtime.CheckConditions(npc, user,
                Conditions(And, 0, MakeCommand(30), MakeCommand(31))) &&
              nonPlayerIsUser == true && playerIsBase == true,
            "condition PlayObject is target only for player-race targets, otherwise UserObject");
    }
}

static void CheckActionDispatch()
{
    object npc = new();
    object user = new();

    {
        var runtime = new NpcCommandRuntime(new FakeNpcHost(new MemoryState()));
        for (int i = 0; i < 10; i++)
        {
            runtime.StringParameters[i] = "old-" + i;
            runtime.NumericParameters[i] = 90 + i;
        }
        runtime.AddBatchMove(new BatchMoveInfo("old-map", 1, 2, 3));
        bool sendNpcSay = true;
        bool result = runtime.ExecuteActions(npc, " @empty ", user, Array.Empty<NpcCommandInfo>(),
            ref sendNpcSay, 90, 91, 10);
        Check(result, "empty action list returns true");
        Check(sendNpcSay, "empty action list leaves caller sendNpcSay untouched");
        Check(runtime.BatchMoves.Count == 0, "action entry clears pre-existing batch moves");
        Check(runtime.StringParameters.All(value => value == string.Empty),
            "action entry resets string parameter globals to empty strings rather than null");
        Check(runtime.NumericParameters.All(value => value == 0),
            "action entry resets numeric parameter globals to zero");
    }

    {
        var host = new FakeNpcHost(new MemoryState());
        var runtime = new NpcCommandRuntime(host);
        object player = new();
        object other = new();
        host.ActionTargetResolver = (_, _, command) => command.CommandCode == 10 ? player : other;
        host.PlayerPredicate = candidate => ReferenceEquals(candidate, player);
        bool playerContext = false;
        bool nonPlayerContext = false;
        runtime.RegisterAction(10, (context, _) =>
        {
            playerContext = ReferenceEquals(context.BaseObject, player) &&
                            ReferenceEquals(context.PlayObject, player);
        });
        runtime.RegisterAction(11, (context, _) =>
        {
            nonPlayerContext = ReferenceEquals(context.BaseObject, other) &&
                               ReferenceEquals(context.PlayObject, user);
        });
        bool send = false;
        Check(runtime.ExecuteActions(npc, "@targets", user,
                [MakeCommand(10), MakeCommand(11)], ref send, 90, 91, 10) &&
              playerContext && nonPlayerContext,
            "ordinary actions resolve each target and select PlayObject from the target race");
    }

    {
        var host = new FakeNpcHost(new MemoryState());
        var runtime = new NpcCommandRuntime(host);
        int nextCalls = 0;
        host.ActionTargetResolver = (_, _, command) => command.CommandCode == 10 ? null : new object();
        runtime.RegisterAction(11, (_, _) => nextCalls++);
        bool send = false;
        Check(!runtime.ExecuteActions(npc, "@null", user,
                [MakeCommand(10), MakeCommand(11)], ref send, 90, 91, 10) && nextCalls == 1,
            "missing ordinary target sets result false but continues with the next action");
    }

    {
        var host = new FakeNpcHost(new MemoryState());
        var runtime = new NpcCommandRuntime(host);
        int rawCalls = 0;
        int variableCalls = 0;
        host.RawVariableResolver = (object _, string rawText, ref string text, ref int number) =>
        {
            rawCalls++;
            int index = int.Parse(rawText.AsSpan(1), System.Globalization.CultureInfo.InvariantCulture);
            text = rawText + "-raw";
            number = index;
            return false;
        };
        host.VariableResolver = (object _, string expression, ref string text, ref int number) =>
        {
            variableCalls++;
            text = expression + "-var";
            number += 100;
        };
        var command = new NpcCommandInfo { CommandCode = 10 };
        for (int i = 0; i < 10; i++)
            command.Parameters[i] = VariableParameter("r" + i, 1);
        runtime.RegisterAction(10, (context, _) =>
        {
            for (int i = 0; i < 10; i++)
            {
                NpcCommandParameter parameter = context.Command.Parameters[i];
                Check(parameter.RawText == "r" + i &&
                      parameter.Text == "r" + i + "-raw-var" &&
                      parameter.Number == 100 + i,
                    "all ten action parameters are expanded in place: slot " + i);
            }
            Check(runtime.StringParameters.All(value => value == string.Empty),
                "action parameter expansion does not auto-populate global string parameter slots");
            Check(runtime.NumericParameters.All(value => value == 0),
                "action parameter expansion does not auto-populate global numeric parameter slots");
        });
        bool send = false;
        Check(runtime.ExecuteActions(npc, "@ten", user, [command], ref send, 90, 91, 10) &&
              rawCalls == 10 && variableCalls == 10,
            "all ten action parameter slots run raw and second-stage expansion");
    }

    {
        var host = new FakeNpcHost(new MemoryState());
        var runtime = new NpcCommandRuntime(host);
        int registeredCalls = 0;
        int hookCalls = 0;
        runtime.RegisterAction(20, (_, _) => registeredCalls++);
        host.ActionHookHandler = (_, control) =>
        {
            hookCalls++;
            control.SendNpcSay = true;
        };
        bool send = false;
        Check(runtime.ExecuteActions(npc, "@registered", user,
                [MakeCommand(20), MakeCommand(21), MakeCommand(1000)], ref send, 90, 91, 10) &&
              registeredCalls == 1 && hookCalls == 2 && send,
            "registered action wins; valid-unassigned and out-of-range actions use the plugin");

        host.HasPluginManager = false;
        int hooksBefore = hookCalls;
        Check(runtime.ExecuteActions(npc, "@no-plugin", user,
                [MakeCommand(21), MakeCommand(1000)], ref send, 90, 91, 10) &&
              hookCalls == hooksBefore,
            "unassigned actions without a plugin are ignored and return true");
    }

    {
        var host = new FakeNpcHost(new MemoryState());
        var runtime = new NpcCommandRuntime(host);
        int afterIgnoredBreakWhile = 0;
        runtime.RegisterAction(30, (_, control) => control.BreakWhile = true);
        runtime.RegisterAction(31, (_, _) => afterIgnoredBreakWhile++);
        bool send = false;
        Check(runtime.ExecuteActions(npc, "@breakwhile", user,
                [MakeCommand(30), MakeCommand(31)], ref send, 90, 91, 10) &&
              afterIgnoredBreakWhile == 1,
            "ordinary action ignores BreakWhile and continues");

        int afterBreak = 0;
        runtime.RegisterAction(32, (_, control) =>
        {
            control.SendNpcSay = true;
            control.Break = true;
        });
        runtime.RegisterAction(33, (_, _) => afterBreak++);
        send = false;
        Check(!runtime.ExecuteActions(npc, "@break", user,
                [MakeCommand(32), MakeCommand(33)], ref send, 90, 91, 10) &&
              afterBreak == 0 && send,
            "ordinary Break returns false, stops later actions, and preserves SendNpcSay");
    }

    {
        var host = new FakeNpcHost(new MemoryState());
        var runtime = new NpcCommandRuntime(host);
        var actions = new List<NpcCommandInfo> { MakeCommand(1), MakeCommand(2) };
        var state = new MemoryState();
        host.State = state;
        runtime.RegisterAction(1, (_, _) =>
        {
            state.Events.Add("1");
            actions.Add(MakeCommand(3));
        });
        runtime.RegisterAction(2, (_, _) => state.Events.Add("2"));
        runtime.RegisterAction(3, (_, _) => state.Events.Add("3"));
        bool send = false;
        Check(runtime.ExecuteActions(npc, "@mutable", user, actions, ref send, 90, 91, 10) &&
              state.Events.SequenceEqual(["1", "2", "3"]),
            "action loop observes Count dynamically and executes an appended action");
    }

    {
        var host = new FakeNpcHost(new MemoryState());
        var runtime = new NpcCommandRuntime(host);
        runtime.AddBatchMove(new BatchMoveInfo("old", 0, 0, 0));
        bool sawClearedBatch = false;
        runtime.RegisterAction(1, (_, _) =>
        {
            sawClearedBatch = runtime.BatchMoves.Count == 0;
            runtime.AddBatchMove(new BatchMoveInfo("new", 1, 2, 3));
        });
        Exception failure = new InvalidOperationException("action after batch");
        runtime.RegisterAction(2, (_, _) => throw failure);
        bool send = false;
        Check(ReferenceEquals(Expect<InvalidOperationException>(() =>
                runtime.ExecuteActions(npc, "@batch", user,
                    [MakeCommand(1), MakeCommand(2)], ref send, 90, 91, 10)), failure),
            "registered action failure propagates unchanged");
        Check(sawClearedBatch, "batch list is cleared once at action entry before first handler");
        Check(runtime.BatchMoves.Count == 1 && runtime.BatchMoves[0].MapName == "new",
            "batch entries added during execution are not cleared per action or by an exception");
        Check(host.ScriptLogs.SequenceEqual([("Action", 2, "@batch")]),
            "registered action failure logs kind, code, and supplied label");
        Check(runtime.ExecuteActions(npc, "@next", user, Array.Empty<NpcCommandInfo>(),
                  ref send, 90, 91, 10) && runtime.BatchMoves.Count == 0,
            "the next action invocation clears batch state left by an earlier failure");
    }

    {
        var host = new FakeNpcHost(new MemoryState());
        var runtime = new NpcCommandRuntime(host);
        Exception handlerFailure = new InvalidOperationException("registered action sends then fails");
        runtime.RegisterAction(40, (_, control) =>
        {
            control.SendNpcSay = true;
            control.Break = true;
            throw handlerFailure;
        });
        bool send = false;
        Check(ReferenceEquals(Expect<InvalidOperationException>(() =>
                runtime.ExecuteActions(npc, "@throw", user, [MakeCommand(40)],
                    ref send, 90, 91, 10)), handlerFailure),
            "registered action exception propagates unchanged");
        Check(send, "SendNpcSay set by a registered handler persists when the handler throws");
        Check(host.ScriptLogs.SequenceEqual([("Action", 40, "@throw")]),
            "registered action exception is logged after retaining ref state");

        host.ScriptLogs.Clear();
        Exception pluginFailure = new InvalidOperationException("plugin action sends then fails");
        host.ActionHookHandler = (_, control) =>
        {
            control.SendNpcSay = true;
            control.Break = true;
            throw pluginFailure;
        };
        send = false;
        Check(ReferenceEquals(Expect<InvalidOperationException>(() =>
                runtime.ExecuteActions(npc, "@plugin", user, [MakeCommand(41)],
                    ref send, 90, 91, 10)), pluginFailure),
            "plugin action exception propagates unchanged");
        Check(!send, "plugin hook receives a local flag copy and exception does not update caller sendNpcSay");
        Check(host.ScriptLogs.Count == 0, "plugin action exception bypasses registered-handler logging");

        host.ActionHookHandler = (_, control) =>
        {
            control.SendNpcSay = true;
            control.Break = true;
        };
        int afterPluginBreak = 0;
        runtime.RegisterAction(43, (_, _) => afterPluginBreak++);
        send = false;
        Check(!runtime.ExecuteActions(npc, "@plugin-break", user,
                [MakeCommand(41), MakeCommand(43)], ref send, 90, 91, 10) &&
              send && afterPluginBreak == 0,
            "successful plugin Break returns false and commits SendNpcSay");
    }

    {
        var host = new FakeNpcHost(new MemoryState());
        var runtime = new NpcCommandRuntime(host);
        Exception expansionFailure = new InvalidOperationException("action parameter expansion");
        host.RawVariableResolver = (object _, string rawText, ref string text, ref int number) =>
        {
            text = "partial-action";
            number = 8;
            throw expansionFailure;
        };
        var command = MakeCommand(50, VariableParameter("raw", 1));
        bool send = false;
        Check(ReferenceEquals(Expect<InvalidOperationException>(() =>
                runtime.ExecuteActions(npc, "@expand", user, [command],
                    ref send, 90, 91, 10)), expansionFailure),
            "action parameter exception propagates unchanged");
        Check(command.Parameters[0].Text == "partial-action" && command.Parameters[0].Number == 8,
            "action parameter ref mutations persist when the host throws");
        Check(host.ScriptLogs.Count == 0,
            "action parameter exception occurs outside the registered-handler catch");
    }
}

static void CheckWhileExecution()
{
    object npc = new();
    object user = new();

    {
        var state = new MemoryState();
        var host = new FakeNpcHost(state);
        var runtime = new NpcCommandRuntime(host);
        object firstTarget = new();
        object secondTarget = new();
        object afterTarget = new();
        int headerResolutions = 0;
        int headers = 0;
        int bodies = 0;
        int after = 0;
        var seenHeaderTargets = new List<object>();
        var seenBodyTargets = new List<object>();
        host.ActionTargetResolver = (_, _, command) =>
        {
            if (command.CommandCode == 30)
                return afterTarget;
            headerResolutions++;
            return headerResolutions % 2 == 1 ? firstTarget : secondTarget;
        };
        host.PlayerPredicate = candidate =>
            ReferenceEquals(candidate, firstTarget) || ReferenceEquals(candidate, secondTarget);

        runtime.RegisterAction(90, (context, control) =>
        {
            headers++;
            seenHeaderTargets.Add(context.BaseObject);
            Check(ReferenceEquals(context.BaseObject, context.PlayObject),
                "player-race WHILE header target is also PlayObject");
            if (headers == 3)
                control.BreakWhile = true;
        });
        runtime.RegisterAction(20, (context, control) =>
        {
            bodies++;
            seenBodyTargets.Add(context.BaseObject);
            Check(ReferenceEquals(context.BaseObject, context.PlayObject),
                "WHILE body inherits the header's selected PlayObject");
            if (bodies == 2)
                control.SendNpcSay = true;
        });
        runtime.RegisterAction(30, (context, _) =>
        {
            after++;
            Check(ReferenceEquals(context.BaseObject, afterTarget) &&
                  ReferenceEquals(context.PlayObject, user),
                "action after ENDWHILE resolves its own target and resets PlayObject to user for non-player");
        });

        bool send = false;
        bool result = runtime.ExecuteActions(npc, "@while", user,
            [MakeCommand(90), MakeCommand(20), MakeCommand(91), MakeCommand(30)],
            ref send, 90, 91, 10);
        Check(result && headers == 3 && bodies == 2 && after == 1 && send,
            "WHILE header BreakWhile exits loop, persists SendNpcSay, and resumes after ENDWHILE");
        Check(state.ActionTargetCodes.SequenceEqual([90, 90, 90, 30]),
            "WHILE resolves its header every iteration and never resolves body targets separately");
        Check(seenHeaderTargets.Count == 3 &&
              ReferenceEquals(seenHeaderTargets[0], firstTarget) &&
              ReferenceEquals(seenHeaderTargets[1], secondTarget) &&
              ReferenceEquals(seenHeaderTargets[2], firstTarget),
            "WHILE header target is recomputed on each outer-loop pass");
        Check(seenBodyTargets.Count == 2 &&
              ReferenceEquals(seenBodyTargets[0], firstTarget) &&
              ReferenceEquals(seenBodyTargets[1], secondTarget),
            "WHILE body reuses the target resolved for its current header pass");
    }

    {
        var host = new FakeNpcHost(new MemoryState());
        var runtime = new NpcCommandRuntime(host);
        int headers = 0;
        int breakBodyCalls = 0;
        int skippedBodyCalls = 0;
        int after = 0;
        runtime.RegisterAction(90, (_, control) =>
        {
            headers++;
            if (headers == 3)
                control.Break = true;
        });
        runtime.RegisterAction(20, (_, control) =>
        {
            breakBodyCalls++;
            if (breakBodyCalls == 1)
                control.Break = true;
            else
                control.BreakWhile = true;
        });
        runtime.RegisterAction(21, (_, _) => skippedBodyCalls++);
        runtime.RegisterAction(30, (_, _) => after++);
        bool send = false;
        Check(runtime.ExecuteActions(npc, "@while-break", user,
                [MakeCommand(90), MakeCommand(20), MakeCommand(21), MakeCommand(91), MakeCommand(30)],
                ref send, 90, 91, 10) &&
              headers == 3 && breakBodyCalls == 2 && skippedBodyCalls == 0 && after == 1,
            "WHILE header Break exits the loop; body Break/BreakWhile restart at the header without stopping later actions");
    }

    {
        var host = new FakeNpcHost(new MemoryState());
        var runtime = new NpcCommandRuntime(host);
        int headers = 0;
        int bodyCalls = 0;
        runtime.RegisterAction(90, (_, control) =>
        {
            headers++;
            if (headers == 2)
                control.Break = true;
        });
        runtime.RegisterAction(20, (_, _) => bodyCalls++);
        bool send = false;
        Check(runtime.ExecuteActions(npc, "@unterminated", user,
                [MakeCommand(90), MakeCommand(20)], ref send, 90, 91, 10) &&
              headers == 2 && bodyCalls == 1 && host.LoopLogs.Count == 0,
            "unterminated WHILE scans to the list end and exits through the header flag");
    }

    {
        var host = new FakeNpcHost(new MemoryState());
        var runtime = new NpcCommandRuntime(host);
        int headers = 0;
        int after = 0;
        runtime.RegisterAction(90, (_, _) => headers++);
        runtime.RegisterAction(30, (_, _) => after++);
        bool send = false;
        bool result = runtime.ExecuteActions(npc, "@guard", user,
            [MakeCommand(90), MakeCommand(91), MakeCommand(30)], ref send, 90, 91, 201);
        Check(result && headers == 1006 && after == 1 &&
              host.LoopLogs.Count == 1 && host.LoopLogs[0].CommandCode == 90,
            "WHILE guard uses strict greater-than against gotoLimit * 5");

        headers = 0;
        after = 0;
        host.LoopLogs.Clear();
        result = runtime.ExecuteActions(npc, "@guard-floor", user,
            [MakeCommand(90), MakeCommand(91), MakeCommand(30)], ref send, 90, 91, 0);
        Check(result && headers == 1001 && after == 1 && host.LoopLogs.Count == 1,
            "WHILE guard has the Delphi floor of 1000");
    }

    {
        var state = new MemoryState();
        var host = new FakeNpcHost(state);
        var runtime = new NpcCommandRuntime(host);
        host.ActionTargetResolver = (_, _, _) => null;
        int bodyCalls = 0;
        int afterCalls = 0;
        runtime.RegisterAction(20, (_, _) => bodyCalls++);
        runtime.RegisterAction(30, (_, _) => afterCalls++);
        bool send = false;
        bool result = runtime.ExecuteActions(npc, "@missing", user,
            [MakeCommand(90), MakeCommand(20), MakeCommand(91), MakeCommand(30)],
            ref send, 90, 91, 10);
        Check(!result && state.ActionTargetCodes.SequenceEqual([90]) &&
              host.LoopLogs.Count == 1 && host.LoopLogs[0].CommandCode == 90 &&
              bodyCalls == 0 && afterCalls == 0,
            "missing WHILE target fails closed once with a loop diagnostic instead of reproducing Delphi's spin");
    }

    {
        var state = new MemoryState();
        var host = new FakeNpcHost(state) { HasPluginManager = true };
        var runtime = new NpcCommandRuntime(host);
        int rawCalls = 0;
        host.RawVariableResolver = (object _, string rawText, ref string text, ref int number) =>
        {
            rawCalls++;
            text = rawText;
            number = 1;
            return true;
        };
        int afterCalls = 0;
        runtime.RegisterAction(30, (_, _) => afterCalls++);
        var header = MakeCommand(90, VariableParameter("header-param", 1));
        bool send = false;
        InvalidOperationException exception = Expect<InvalidOperationException>(() =>
                runtime.ExecuteActions(npc, "@unregistered-while", user,
                    [header, MakeCommand(91), MakeCommand(30)], ref send, 90, 91, 10));
        Check(exception.Message.Contains("90", StringComparison.Ordinal) &&
              host.ActionHookCalls == 0 && host.ScriptLogs.Count == 0 &&
              host.LoopLogs.Count == 0 && rawCalls == 1 && afterCalls == 0 && !send,
            "WHILE header requires its registered callback and never falls back to the plugin hook");
    }

    {
        var host = new FakeNpcHost(new MemoryState());
        var runtime = new NpcCommandRuntime(host);
        Exception headerFailure = new InvalidOperationException("while header");
        runtime.RegisterAction(90, (_, control) =>
        {
            control.SendNpcSay = true;
            throw headerFailure;
        });
        bool send = false;
        Check(ReferenceEquals(Expect<InvalidOperationException>(() =>
                runtime.ExecuteActions(npc, "@while-header-throw", user,
                    [MakeCommand(90), MakeCommand(91)], ref send, 90, 91, 10)), headerFailure),
            "WHILE header handler exception propagates unchanged");
        Check(send && host.ScriptLogs.Count == 0,
            "WHILE header exception commits ref send state but bypasses the handler logging catch");

        host = new FakeNpcHost(new MemoryState());
        runtime = new NpcCommandRuntime(host);
        Exception bodyFailure = new InvalidOperationException("while body");
        runtime.RegisterAction(90, (_, _) => { });
        runtime.RegisterAction(20, (_, _) => throw bodyFailure);
        send = false;
        Check(ReferenceEquals(Expect<InvalidOperationException>(() =>
                runtime.ExecuteActions(npc, "@while-body-throw", user,
                    [MakeCommand(90), MakeCommand(20), MakeCommand(91)], ref send, 90, 91, 10)), bodyFailure),
            "WHILE body registered handler exception propagates unchanged");
        Check(host.ScriptLogs.SequenceEqual([("Action", 20, "@while-body-throw")]),
            "WHILE body registered handler exception is logged inside the body catch");

        host = new FakeNpcHost(new MemoryState()) { HasPluginManager = true };
        runtime = new NpcCommandRuntime(host);
        Exception pluginFailure = new InvalidOperationException("while body plugin");
        runtime.RegisterAction(90, (_, _) => { });
        host.ActionHookHandler = (_, _) => throw pluginFailure;
        send = false;
        Check(ReferenceEquals(Expect<InvalidOperationException>(() =>
                runtime.ExecuteActions(npc, "@while-plugin-throw", user,
                    [MakeCommand(90), MakeCommand(1000), MakeCommand(91)],
                    ref send, 90, 91, 10)), pluginFailure),
            "WHILE body plugin exception propagates unchanged");
        Check(host.ActionHookCalls == 1 && host.ScriptLogs.Count == 0,
            "WHILE body plugin exception bypasses registered-handler logging");
    }

    {
        var host = new FakeNpcHost(new MemoryState()) { HasPluginManager = true };
        var runtime = new NpcCommandRuntime(host);
        int headers = 0;
        int bodyHooks = 0;
        int skippedBodyCalls = 0;
        int after = 0;
        runtime.RegisterAction(90, (_, control) =>
        {
            headers++;
            if (headers == 2)
                control.Break = true;
        });
        runtime.RegisterAction(21, (_, _) => skippedBodyCalls++);
        runtime.RegisterAction(30, (_, _) => after++);
        host.ActionHookHandler = (context, control) =>
        {
            if (context.Command.CommandCode == 20)
            {
                bodyHooks++;
                control.Break = true;
            }
        };
        bool send = false;
        Check(runtime.ExecuteActions(npc, "@while-plugin-break", user,
                [MakeCommand(90), MakeCommand(20), MakeCommand(21), MakeCommand(91), MakeCommand(30)],
                ref send, 90, 91, 10) &&
              headers == 2 && bodyHooks == 1 && skippedBodyCalls == 0 && after == 1,
            "a WHILE body plugin Break restarts at the header and later actions resume after ENDWHILE");
    }
}

static void CheckTextAndDiagnostics()
{
    object npc = new();
    object user = new();
    string label = "  @标签\t😀  ";
    string commandLine = "\t命令  原样 😀\t";
    string raw = "  原样\t😀  ";
    var state = new MemoryState();
    var host = new FakeNpcHost(state);
    var runtime = new NpcCommandRuntime(host);
    int rawCalls = 0;
    host.RawVariableResolver = (object playObject, string rawText, ref string text, ref int number) =>
    {
        rawCalls++;
        Check(ReferenceEquals(playObject, user), "ordinary action defaults to user as PlayObject");
        Check(rawText == raw, "raw parameter whitespace and Unicode flow to the host unchanged");
        text = rawText;
        number = 0;
        return true;
    };

    var command = new NpcCommandInfo { CommandCode = 60, CommandLine = commandLine };
    command.Parameters[0] = VariableParameter(raw, 1);
    command.Parameters[1] = VariableParameter(" x ", 0, "initial\t", 9);
    Exception failure = new InvalidOperationException("diagnostic");
    runtime.RegisterAction(60, (context, _) =>
    {
        Check(context.Command.CommandLine == commandLine,
            "CommandLine is preserved without trimming or transcoding");
        Check(context.Command.Parameters[0].RawText == raw &&
              context.Command.Parameters[0].Text == raw,
            "expanded Unicode/whitespace parameter is preserved without trimming");
        Check(context.Command.Parameters[1].RawText == " x " &&
              context.Command.Parameters[1].Text == "initial\t" &&
              context.Command.Parameters[1].Number == 9,
            "VariableAttribute zero parameter is preserved verbatim");
        throw failure;
    });

    bool send = false;
    Check(ReferenceEquals(Expect<InvalidOperationException>(() =>
            runtime.ExecuteActions(npc, label, user, [command], ref send, 90, 91, 10)), failure),
        "Unicode diagnostic action failure propagates unchanged");
    Check(rawCalls == 1 && host.ScriptLogs.Count == 1 &&
          host.ScriptLogs[0].Kind == "Action" &&
          host.ScriptLogs[0].CommandCode == 60 &&
          host.ScriptLogs[0].Label == label,
        "runtime forwards label, command line, and parameters without local normalization");
}

static NpcConditionList Conditions(NpcConditionListType type, int trueCount = 0,
    params NpcCommandInfo[] commands)
{
    var list = new NpcConditionList { Type = type, TrueCount = trueCount };
    list.Items.AddRange(commands);
    return list;
}

static NpcCommandInfo MakeCommand(int code, params NpcCommandParameter[] parameters) =>
    MakeCommandCore(code, false, parameters);

static NpcCommandInfo MakeNegated(int code, params NpcCommandParameter[] parameters) =>
    MakeCommandCore(code, true, parameters);

static NpcCommandInfo MakeCommandCore(int code, bool negate, params NpcCommandParameter[] parameters)
{
    var command = new NpcCommandInfo { CommandCode = code, Negate = negate };
    for (int i = 0; i < parameters.Length; i++)
        command.Parameters[i] = parameters[i];
    return command;
}

static NpcCommandParameter VariableParameter(string rawText, int variableAttribute,
    string text = "", int number = 0)
{
    return new NpcCommandParameter
    {
        RawText = rawText,
        Text = text,
        Number = number,
        VariableAttribute = variableAttribute
    };
}

static TException Expect<TException>(Action action) where TException : Exception
{
    try
    {
        action();
    }
    catch (TException exception)
    {
        return exception;
    }
    catch (Exception exception)
    {
        throw new CheckFailedException(
            $"Expected {typeof(TException).Name}, got {exception.GetType().Name}: {exception.Message}");
    }
    throw new CheckFailedException($"Expected {typeof(TException).Name}, but no exception was thrown.");
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new CheckFailedException(message);
}

sealed class CheckFailedException(string message) : Exception(message);

sealed class MemoryState
{
    public List<string> Events { get; } = new();
    public List<int> ConditionTargetCodes { get; } = new();
    public List<int> ActionTargetCodes { get; } = new();
}

sealed class FakeNpcHost : INpcCommandHost
{
    public FakeNpcHost(MemoryState state)
    {
        State = state;
        ConditionTargetResolver = (_, user, _) => user;
        ActionTargetResolver = (_, user, _) => user;
        PlayerPredicate = _ => true;
        RawVariableResolver = (object _, string rawText, ref string text, ref int number) =>
        {
            text = rawText;
            number = 0;
            return false;
        };
        VariableResolver = (object _, string expression, ref string text, ref int number) =>
        {
            text = expression;
            number = 0;
        };
    }

    public MemoryState State { get; set; }
    public bool HasPluginManager { get; set; } = true;
    public Func<object, object, NpcCommandInfo, object?> ConditionTargetResolver { get; set; }
    public Func<object, object, NpcCommandInfo, object?> ActionTargetResolver { get; set; }
    public Func<object, bool> PlayerPredicate { get; set; }
    public RawVariableResolver RawVariableResolver { get; set; }
    public VariableResolver VariableResolver { get; set; }
    public Func<NpcCommandContext, bool>? ConditionHookOverride { get; set; }
    public bool ConditionHookResult { get; set; }
    public Action<NpcCommandContext, ActionControl>? ActionHookHandler { get; set; }
    public int ConditionHookCalls { get; private set; }
    public int ActionHookCalls { get; private set; }
    public List<(string Kind, int CommandCode, string Label)> ScriptLogs { get; } = new();
    public List<NpcCommandInfo> LoopLogs { get; } = new();

    public object? ResolveConditionTarget(object npc, object user, NpcCommandInfo command)
    {
        State.ConditionTargetCodes.Add(command.CommandCode);
        return ConditionTargetResolver(npc, user, command);
    }

    public object? ResolveActionTarget(object npc, object user, NpcCommandInfo command)
    {
        State.ActionTargetCodes.Add(command.CommandCode);
        return ActionTargetResolver(npc, user, command);
    }

    public bool IsPlayerObject(object candidate) => PlayerPredicate(candidate);

    public bool ResolveRawVariable(object playObject, string rawText, ref string text, ref int number) =>
        RawVariableResolver(playObject, rawText, ref text, ref number);

    public void ResolveVariable(object playObject, string expression, ref string text, ref int number) =>
        VariableResolver(playObject, expression, ref text, ref number);

    public bool HookCondition(NpcCommandContext context)
    {
        ConditionHookCalls++;
        return ConditionHookOverride is null
            ? ConditionHookResult
            : ConditionHookOverride(context);
    }

    public void HookAction(NpcCommandContext context, ActionControl control)
    {
        ActionHookCalls++;
        ActionHookHandler?.Invoke(context, control);
    }

    public void LogScriptException(string kind, Exception exception, object npc,
        NpcCommandInfo command, string label = "")
    {
        ScriptLogs.Add((kind, command.CommandCode, label));
    }

    public void LogInfiniteLoop(object npc, NpcCommandInfo command) => LoopLogs.Add(command);
}

delegate bool RawVariableResolver(object playObject, string rawText, ref string text, ref int number);

delegate void VariableResolver(object playObject, string expression, ref string text, ref int number);
