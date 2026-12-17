using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// C# port of the command-dispatch and execution flow in HandleNpcCmds.pas.
/// Game-state lookups and the actual 1..999 condition/action implementations remain
/// host responsibilities because they depend on ObjNpc, ObjBase, ObjPlayer and M2Share.
/// </summary>
public sealed class NpcCommandRuntime
{
    public const int MaxNpcCommandCode = 1000;

    private readonly Func<NpcCommandContext, bool>?[] _conditionCommands = new Func<NpcCommandContext, bool>?[MaxNpcCommandCode];
    private readonly Action<NpcCommandContext, ActionControl>?[] _actionCommands = new Action<NpcCommandContext, ActionControl>?[MaxNpcCommandCode];
    private readonly INpcCommandHost _host;
    private readonly List<BatchMoveInfo> _batchMoves = new();

    public NpcCommandRuntime(INpcCommandHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Array.Fill(StringParameters, string.Empty);
    }

    public string[] StringParameters { get; } = new string[10];
    public int[] NumericParameters { get; } = new int[10];
    public IReadOnlyList<BatchMoveInfo> BatchMoves => _batchMoves;

    public void RegisterCondition(int commandCode, Func<NpcCommandContext, bool> handler)
    {
        ValidateCommandCode(commandCode);
        _conditionCommands[commandCode] = handler ?? throw new ArgumentNullException(nameof(handler));
    }

    public void RegisterAction(int commandCode, Action<NpcCommandContext, ActionControl> handler)
    {
        ValidateCommandCode(commandCode);
        _actionCommands[commandCode] = handler ?? throw new ArgumentNullException(nameof(handler));
    }

    public void AddBatchMove(BatchMoveInfo move) => _batchMoves.Add(move);

    public void ClearBatchMoves() => _batchMoves.Clear();

    /// <summary>
    /// Matches the source's AND, OR, and minimum-true-count condition-list behavior.
    /// Parameter expansion, target selection, and plugin callbacks are supplied by host.
    /// </summary>
    public bool CheckConditions(object npc, object user, NpcConditionList conditions)
    {
        ArgumentNullException.ThrowIfNull(conditions);
        if (conditions.Type == NpcConditionListType.Or)
            return CheckConditionsOr(npc, user, conditions.Items);

        if (conditions.Items.Count <= conditions.TrueCount)
            conditions.TrueCount = 0;

        List<NpcCommandInfo> items = conditions.Items;
        int itemCount = items.Count;
        bool result = true;
        int trueCount = 0;
        for (int i = 0; i < itemCount; i++)
        {
            NpcCommandInfo command = items[i];
            NpcCommandContext? context = CreateConditionContext(npc, user, command);
            if (context is null)
            {
                result = command.Negate;
                break;
            }

            ProcessParameters(command, context.PlayObject);
            if (command.CommandCode is > 0 and < MaxNpcCommandCode && _conditionCommands[command.CommandCode] is { } handler)
                result = InvokeConditionHandler(handler, context, npc, command);
            else if (_host.HasPluginManager)
                result = _host.HookCondition(context);

            if (command.Negate)
                result = !result;

            if (result)
                trueCount++;
            if (!result && conditions.TrueCount <= 0)
                return false;
        }

        if (conditions.TrueCount > 0)
            result = trueCount >= conditions.TrueCount;
        return result;
    }

    private bool CheckConditionsOr(object npc, object user, IReadOnlyList<NpcCommandInfo> commands)
    {
        int commandCount = commands.Count;
        for (int i = 0; i < commandCount; i++)
        {
            NpcCommandInfo command = commands[i];
            NpcCommandContext? context = CreateConditionContext(npc, user, command);
            if (context is null)
                return command.Negate;

            ProcessParameters(command, context.PlayObject);
            bool result = false;
            Func<NpcCommandContext, bool>? handler = command.CommandCode is > 0 and < MaxNpcCommandCode
                ? _conditionCommands[command.CommandCode]
                : null;
            result = RecoveredSlices.Wave9_099_NpcConditionDispatchPolicy.Dispatch(
                command.CommandCode,
                MaxNpcCommandCode,
                handlerAssigned: handler is not null,
                pluginAvailable: _host.HasPluginManager,
                currentResult: result,
                handler: handler is null ? null : () => InvokeConditionHandler(handler, context, npc, command),
                pluginHook: () => _host.HookCondition(context));

            if (command.Negate)
                result = !result;
            if (result)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Executes an action list, including WHILE/ENDWHILE rescans and the source's
    /// bounded-loop guard. The WHILE and ENDWHILE numeric command codes are provided
    /// by the host because they are defined in the omitted M2Definition unit.
    /// </summary>
    public bool ExecuteActions(object npc, string label, object user, IReadOnlyList<NpcCommandInfo> actions,
        ref bool sendNpcSay, int whileCommandCode, int endWhileCommandCode, int gotoLimit)
    {
        ArgumentNullException.ThrowIfNull(actions);
        _batchMoves.Clear();
        Array.Fill(StringParameters, string.Empty);
        Array.Clear(NumericParameters);

        bool result = true;
        object playObject = user;
        int index = 0;

        while (index < actions.Count)
        {
            NpcCommandInfo command = actions[index];
            if (command.CommandCode == whileCommandCode)
            {
                int whileStart = index;
                int whileEnd = index + 1;
                int runWhileCount = 0;
                while (whileEnd < actions.Count)
                {
                    if (actions[whileEnd].CommandCode == endWhileCommandCode)
                    {
                        whileEnd++;
                        break;
                    }
                    whileEnd++;
                }

                while (true)
                {
                    index = whileStart;
                    command = actions[index];
                    NpcCommandContext? whileContext = CreateActionContext(npc, user, command);
                    if (whileContext is null)
                    {
                        // A missing target cannot supply the WHILE condition.
                        // The Delphi loop retries the same header forever here
                        // because it resets index to whileStart on every pass.
                        // Fail closed and stop this action list instead of
                        // spinning or running the loop body without a target.
                        result = false;
                        _host.LogInfiniteLoop(npc, command);
                        return false;
                    }
                    playObject = whileContext.PlayObject;
                    ProcessParameters(command, playObject);

                    // Delphi passes the single boBreakWhile variable to both the
                    // header and body handlers. A BREAK there restarts or exits
                    // the loop without terminating the whole action list.
                    bool ignoredBreak;
                    bool breakWhile;
                    InvokeAction(command, whileContext, ref sendNpcSay, out ignoredBreak, out breakWhile, npc, label,
                        logHandlerExceptions: false, requireRegisteredHandler: true);
                    if (breakWhile)
                    {
                        index = whileEnd;
                        break;
                    }

                    runWhileCount++;
                    if (runWhileCount > Math.Max(gotoLimit * 5, 1000))
                    {
                        _host.LogInfiniteLoop(npc, command);
                        index = whileEnd;
                        break;
                    }

                    index++;
                    while (index < actions.Count)
                    {
                        command = actions[index];
                        if (command.CommandCode == endWhileCommandCode)
                        {
                            index++;
                            break;
                        }

                        ProcessParameters(command, playObject);
                        NpcCommandContext nestedContext = new(npc, user, whileContext.BaseObject, playObject, command);
                        InvokeAction(command, nestedContext, ref sendNpcSay, out ignoredBreak, out breakWhile, npc, label);
                        if (breakWhile)
                            break;
                        index++;
                    }
                }
                continue;
            }

            NpcCommandContext? actionContext = CreateActionContext(npc, user, command);
            if (actionContext is null)
            {
                result = false;
                index++;
                continue;
            }

            playObject = actionContext.PlayObject;
            ProcessParameters(command, playObject);
            bool breakAction;
            bool ignoredBreakWhile;
            InvokeAction(command, actionContext, ref sendNpcSay, out breakAction, out ignoredBreakWhile, npc, label);
            if (breakAction)
            {
                result = false;
                break;
            }
            index++;
        }
        return result;
    }

    private NpcCommandContext? CreateConditionContext(object npc, object user, NpcCommandInfo command)
    {
        object? baseObject = _host.ResolveConditionTarget(npc, user, command);
        if (baseObject is null)
            return null;
        object playObject = _host.IsPlayerObject(baseObject) ? baseObject : user;
        return new NpcCommandContext(npc, user, baseObject, playObject, command);
    }

    private NpcCommandContext? CreateActionContext(object npc, object user, NpcCommandInfo command)
    {
        object? baseObject = _host.ResolveActionTarget(npc, user, command);
        if (baseObject is null)
            return null;
        object playObject = _host.IsPlayerObject(baseObject) ? baseObject : user;
        return new NpcCommandContext(npc, user, baseObject, playObject, command);
    }

    private bool InvokeConditionHandler(Func<NpcCommandContext, bool> handler, NpcCommandContext context,
        object npc, NpcCommandInfo command)
    {
        try
        {
            return handler(context);
        }
        catch (Exception ex)
        {
            _host.LogScriptException("Condition", ex, npc, command);
            throw;
        }
    }

    private void ProcessParameters(NpcCommandInfo command, object playObject)
    {
        for (int i = 0; i < command.Parameters.Length; i++)
        {
            ref NpcCommandParameter parameter = ref command.Parameters[i];
            if (parameter.VariableAttribute <= 0)
                continue;

            bool stopParsing = _host.ResolveRawVariable(playObject, parameter.RawText,
                ref parameter.Text, ref parameter.Number);
            if (!stopParsing)
            {
                string expression = parameter.Text;
                _host.ResolveVariable(playObject, expression, ref parameter.Text, ref parameter.Number);
            }
        }
    }

    private void InvokeAction(NpcCommandInfo command, NpcCommandContext context, ref bool sendNpcSay,
        out bool breakFlag, out bool breakWhile, object npc, string label,
        bool logHandlerExceptions = true, bool requireRegisteredHandler = false)
    {
        ActionControl control = new(sendNpcSay, false);
        if (command.CommandCode is > 0 and < MaxNpcCommandCode && _actionCommands[command.CommandCode] is { } handler)
        {
            try
            {
                if (logHandlerExceptions)
                {
                    try
                    {
                        handler(context, control);
                    }
                    catch (Exception ex)
                    {
                        // Delphi passes boSendNpcSay by reference, so state set before
                        // a registered handler throws remains visible to the caller.
                        sendNpcSay = control.SendNpcSay;
                        _host.LogScriptException("Action", ex, npc, command, label);
                        throw;
                    }
                }
                else
                    handler(context, control);
            }
            finally
            {
                sendNpcSay = control.SendNpcSay;
            }
            breakFlag = control.Break;
            breakWhile = control.Break || control.BreakWhile;
        }
        else if (requireRegisteredHandler)
        {
            throw new InvalidOperationException(
                $"NPC action command code {command.CommandCode} must be registered before it can run as WHILE.");
        }
        else if (_host.HasPluginManager)
        {
            _host.HookAction(context, control);
            sendNpcSay = control.SendNpcSay;
            breakFlag = control.Break;
            breakWhile = control.Break || control.BreakWhile;
        }
        else
        {
            breakFlag = false;
            breakWhile = false;
        }
    }

    private static void ValidateCommandCode(int commandCode)
    {
        if (commandCode is <= 0 or >= MaxNpcCommandCode)
            throw new ArgumentOutOfRangeException(nameof(commandCode), "NPC command codes must be in [1, 999].");
    }
}

public sealed class NpcConditionList
{
    public NpcConditionListType Type { get; init; }
    public List<NpcCommandInfo> Items { get; } = new();
    public int TrueCount { get; set; }
}

public enum NpcConditionListType { And, Or }

public sealed class NpcCommandInfo
{
    public NpcCommandInfo()
    {
        for (int i = 0; i < Parameters.Length; i++)
        {
            Parameters[i] = new NpcCommandParameter
            {
                RawText = string.Empty,
                Text = string.Empty
            };
        }
    }

    public int CommandCode { get; init; }
    public bool Negate { get; init; }
    public string CommandLine { get; init; } = string.Empty;
    public NpcCommandParameter[] Parameters { get; } = new NpcCommandParameter[10];
}

public struct NpcCommandParameter
{
    public string RawText;
    public string Text;
    public int Number;
    public int VariableAttribute;
}

public readonly record struct BatchMoveInfo(string MapName, int MoveX, int MoveY, uint MoveDelay);

public sealed class NpcCommandContext(object npc, object userObject, object baseObject, object playObject, NpcCommandInfo command)
{
    public object Npc { get; } = npc;
    public object UserObject { get; } = userObject;
    public object BaseObject { get; } = baseObject;
    public object PlayObject { get; } = playObject;
    public NpcCommandInfo Command { get; } = command;
}

public sealed class ActionControl(bool sendNpcSay, bool shouldBreak)
{
    public bool SendNpcSay { get; set; } = sendNpcSay;
    public bool Break { get; set; } = shouldBreak;
    public bool BreakWhile { get; set; }
}

/// <summary>
/// Adapter surface for Delphi-owned world objects, variable expansion, plugin hooks,
/// script diagnostics and the command-specific game behavior.
/// </summary>
public interface INpcCommandHost
{
    object? ResolveConditionTarget(object npc, object user, NpcCommandInfo command);
    object? ResolveActionTarget(object npc, object user, NpcCommandInfo command);
    bool IsPlayerObject(object candidate);
    bool ResolveRawVariable(object playObject, string rawText, ref string text, ref int number);
    void ResolveVariable(object playObject, string expression, ref string text, ref int number);
    bool HasPluginManager => true;
    bool HookCondition(NpcCommandContext context);
    void HookAction(NpcCommandContext context, ActionControl control);
    void LogScriptException(string kind, Exception exception, object npc, NpcCommandInfo command, string label = "");
    void LogInfiniteLoop(object npc, NpcCommandInfo command);
}
