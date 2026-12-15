using System;
using System.Collections.Generic;
using System.Linq;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Executes the parsed label/procedure model used by TNormNpc.GotoLable.
/// This is a script-block executor, not a TMerchant replacement: script loading,
/// object selection, parameter expansion, variable rendering and game-specific
/// commands remain required host services.
/// </summary>
public sealed class NpcScriptExecutor
{
    private readonly NpcCommandRuntime _commands;
    private readonly INpcCommandHost _commandHost;
    private readonly INpcScriptExecutionHost _executionHost;
    private readonly NpcScriptExecutionOptions _options;
    private readonly HashSet<int> _conditionCodes = new();
    private readonly HashSet<int> _actionCodes = new();

    public NpcScriptExecutor(INpcCommandHost commandHost,
        INpcScriptExecutionHost executionHost,
        NpcScriptExecutionOptions options)
    {
        _commandHost = commandHost ?? throw new ArgumentNullException(nameof(commandHost));
        _executionHost = executionHost ?? throw new ArgumentNullException(nameof(executionHost));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _commands = new NpcCommandRuntime(_commandHost);
    }

    /// <summary>Registers one implemented condition handler. Unregistered command codes fail preflight.</summary>
    public void RegisterCondition(int commandCode, Func<NpcCommandContext, bool> handler)
    {
        _commands.RegisterCondition(commandCode, handler);
        _conditionCodes.Add(commandCode);
    }

    /// <summary>Registers one implemented action handler. Unregistered command codes fail preflight.</summary>
    public void RegisterAction(int commandCode, Action<NpcCommandContext, ActionControl> handler)
    {
        _commands.RegisterAction(commandCode, handler);
        _actionCodes.Add(commandCode);
    }

    /// <summary>
    /// Implements Delphi JmpToLable's per-player counter check before dispatching
    /// to GotoLable. GotoLabel itself does not increment this counter.
    /// </summary>
    public NpcScriptExecutionResult JumpToLabel(NpcScriptDocument document, object npc, object user,
        INpcScriptExecutionState state, string label, bool externalJump = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.ScriptGotoCount = unchecked(state.ScriptGotoCount + 1);
        if (state.ScriptGotoCount > _options.ScriptGotoLimit)
            return new NpcScriptExecutionResult(NpcScriptExecutionOutcome.GotoCountLimit, false, null, 0);
        return GotoLabel(document, npc, user, state, label, externalJump);
    }

    /// <summary>
    /// Dispatches a label, preserving the Delphi return rule: an existing label
    /// returns true even when an external jump is denied; the rapid-repeat guard
    /// returns false. Label parameters are not yet modeled by the staged parser.
    /// </summary>
    public NpcScriptExecutionResult GotoLabel(NpcScriptDocument document, object npc, object user,
        INpcScriptExecutionState state, string label, bool externalJump = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(npc);
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentException.ThrowIfNullOrWhiteSpace(label);

        if (label.Contains('(') || label.Contains(')'))
            throw new NotSupportedException("NPC label parameters are not represented by the current script document model.");

        NpcScriptLabel? record = document.Labels.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, label, StringComparison.OrdinalIgnoreCase));

        if (IsRapidRepeat(state, label, _executionHost.TickCount))
        {
            state.OneLabelGotoCount = unchecked(state.OneLabelGotoCount + 1);
            int repeatLimit = Math.Max(unchecked(_options.ScriptGotoLimit * 5), 1000);
            if (state.OneLabelGotoCount > repeatLimit)
            {
                state.OneLabelGotoCount = 0;
                _executionHost.LogRepeatedLabelLimit(npc, user, label);
                return new NpcScriptExecutionResult(NpcScriptExecutionOutcome.RepeatedLabelLimit, false, record?.Name, 0);
            }
        }
        else
        {
            state.OneLabelGotoCount = 0;
            state.LastGotoLabel = label;
        }
        state.LastGotoLabelTick = _executionHost.TickCount;

        if (record is null)
            return new NpcScriptExecutionResult(NpcScriptExecutionOutcome.LabelNotFound, false, null, 0);

        if (externalJump && !record.AllowExternalJump)
            return new NpcScriptExecutionResult(NpcScriptExecutionOutcome.ExternalJumpDenied, true, record.Name, 0);

        // Check every branch before evaluating any condition or executing a
        // command, so a partially migrated block cannot mutate game state first.
        ValidateLabelCommands(record);

        string accumulatedSay = string.Empty;
        int executedProcedureCount = 0;
        bool stoppedByAction = false;
        foreach (NpcScriptProcedure procedure in record.Procedures)
        {
            bool branchSelected = _commands.CheckConditions(npc, user, procedure.Conditions);
            IReadOnlyList<NpcCommandInfo> actions;
            if (branchSelected)
            {
                accumulatedSay += procedure.SayText;
                actions = procedure.Actions;
            }
            else
            {
                accumulatedSay += procedure.ElseSayText;
                actions = procedure.ElseActions;
            }

            bool sendNpcSay = false;
            bool actionsSucceeded = _commands.ExecuteActions(npc, record.Name, user, actions,
                ref sendNpcSay, _options.WhileCommandCode, _options.EndWhileCommandCode,
                _options.ScriptGotoLimit);
            executedProcedureCount++;

            if (!actionsSucceeded)
            {
                stoppedByAction = true;
                break;
            }

            if (sendNpcSay)
                _executionHost.SendMerchantSay(npc, user, accumulatedSay, firstMessage: true);
        }

        if (accumulatedSay.Length > 0)
            _executionHost.SendMerchantSay(npc, user, accumulatedSay, firstMessage: false);

        return new NpcScriptExecutionResult(
            stoppedByAction ? NpcScriptExecutionOutcome.ActionProcessStopped : NpcScriptExecutionOutcome.Executed,
            true, record.Name, executedProcedureCount);
    }

    private void ValidateLabelCommands(NpcScriptLabel label)
    {
        foreach (NpcScriptProcedure procedure in label.Procedures)
        {
            foreach (NpcCommandInfo condition in procedure.Conditions.Items)
            {
                if (!_conditionCodes.Contains(condition.CommandCode))
                    throw Unsupported(label, condition, "condition");
            }
            ValidateActions(label, procedure.Actions);
            ValidateActions(label, procedure.ElseActions);
        }
    }

    private void ValidateActions(NpcScriptLabel label, IReadOnlyList<NpcCommandInfo> actions)
    {
        int openWhileIndex = -1;
        for (int index = 0; index < actions.Count; index++)
        {
            NpcCommandInfo action = actions[index];
            if (action.CommandCode == _options.EndWhileCommandCode)
            {
                if (openWhileIndex < 0)
                    throw new NpcScriptExecutionException(
                        $"Label '{label.Name}' has ENDWHILE without WHILE at '{action.CommandLine}'.");
                openWhileIndex = -1;
                continue;
            }

            if (action.CommandCode == _options.WhileCommandCode)
            {
                if (openWhileIndex >= 0)
                    throw new NpcScriptExecutionException(
                        $"Label '{label.Name}' contains nested WHILE blocks, which the current action runtime does not support.");
                openWhileIndex = index;
            }

            if (!_actionCodes.Contains(action.CommandCode))
                throw Unsupported(label, action, "action");
        }

        if (openWhileIndex >= 0)
            throw new NpcScriptExecutionException($"Label '{label.Name}' has WHILE without ENDWHILE.");
    }

    private static NpcScriptExecutionException Unsupported(NpcScriptLabel label,
        NpcCommandInfo command, string kind) => new(
        $"Label '{label.Name}' uses an unregistered {kind} command code {command.CommandCode}: {command.CommandLine}");

    private static bool IsRapidRepeat(INpcScriptExecutionState state, string label, uint now)
    {
        uint elapsed = TickDiff(state.LastGotoLabelTick, now);
        return elapsed <= 80 && string.Equals(label, state.LastGotoLabel, StringComparison.OrdinalIgnoreCase);
    }

    // Deliberately mirrors M2Share.tick_diff, including its historical wrap
    // arithmetic (High(Cardinal) - start + end, without an extra +1).
    private static uint TickDiff(uint start, uint end) => end >= start
        ? end - start
        : unchecked(uint.MaxValue - start + end);
}

public sealed record NpcScriptExecutionOptions
{
    public int ScriptGotoLimit { get; }
    public int WhileCommandCode { get; }
    public int EndWhileCommandCode { get; }

    public NpcScriptExecutionOptions(int scriptGotoLimit, int whileCommandCode, int endWhileCommandCode)
    {
        if (scriptGotoLimit < 0)
            throw new ArgumentOutOfRangeException(nameof(scriptGotoLimit));
        if (whileCommandCode <= 0 || whileCommandCode >= NpcCommandRuntime.MaxNpcCommandCode)
            throw new ArgumentOutOfRangeException(nameof(whileCommandCode));
        if (endWhileCommandCode <= 0 || endWhileCommandCode >= NpcCommandRuntime.MaxNpcCommandCode ||
            endWhileCommandCode == whileCommandCode)
            throw new ArgumentOutOfRangeException(nameof(endWhileCommandCode));

        ScriptGotoLimit = scriptGotoLimit;
        WhileCommandCode = whileCommandCode;
        EndWhileCommandCode = endWhileCommandCode;
    }
}

public interface INpcScriptExecutionState
{
    int ScriptGotoCount { get; set; }
    string LastGotoLabel { get; set; }
    uint LastGotoLabelTick { get; set; }
    int OneLabelGotoCount { get; set; }
}

/// <summary>Required bridge for rendered NPC dialogue and loop diagnostics.</summary>
public interface INpcScriptExecutionHost
{
    uint TickCount { get; }
    void SendMerchantSay(object npc, object player, string message, bool firstMessage);
    void LogRepeatedLabelLimit(object npc, object player, string label);
}

public enum NpcScriptExecutionOutcome
{
    Executed,
    LabelNotFound,
    ExternalJumpDenied,
    GotoCountLimit,
    RepeatedLabelLimit,
    ActionProcessStopped
}

/// <summary>The bool return from Delphi GotoLable plus explicit execution status for the host.</summary>
public sealed record NpcScriptExecutionResult(
    NpcScriptExecutionOutcome Outcome,
    bool ReturnValue,
    string? MatchedLabel,
    int ExecutedProcedureCount);

public sealed class NpcScriptExecutionException(string message) : InvalidOperationException(message);
