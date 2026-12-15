using System;
using System.Globalization;
using System.Linq;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Converts the small, reviewed set of registered NPC commands whose operands
/// are literals into <see cref="NpcCommandInfo"/>. This is a syntax compiler,
/// not an execution host: an executor must still register real handlers for the
/// returned command codes. Unknown, transformed, variable-based, target-prefixed,
/// licensed, and plugin-defined commands are rejected rather than assigned a
/// guessed or success-returning handler.
/// </summary>
public sealed class NpcLiteralScriptCommandCompiler : INpcScriptCommandCompiler
{
    private static readonly string[] VariableOrFormatMarkers = ["$", "<", ">"];

    public bool TryCompile(NpcScriptCommandSyntax syntax, out NpcCommandInfo? command, out string? error)
    {
        ArgumentNullException.ThrowIfNull(syntax);
        command = null;

        if (syntax.SourceLine <= 0)
            return Fail("Source line must be positive.", out error);
        if (syntax.Negate && syntax.Kind != NpcScriptCommandKind.Condition)
            return Fail("NOT is only valid for condition commands.", out error);
        if (string.IsNullOrWhiteSpace(syntax.Name) || syntax.Name.Any(c => c <= ' '))
            return Fail("Command name must be one registered identifier without whitespace.", out error);
        if (syntax.Parameters is null || syntax.Parameters.Count > 10)
            return Fail("Delphi command records support at most ten operands.", out error);

        string name = syntax.Name.ToUpperInvariant();
        if (syntax.Kind == NpcScriptCommandKind.Condition)
        {
            if (!NpcCommon.TryGetConditionCode(name, out int code))
                return Fail($"Condition '{name}' is not in the Delphi command registry.", out error);
            if (!TryCompileCondition(name, code, syntax.Parameters, syntax.CommandLine, syntax.Negate,
                    out command, out error))
                return false;
        }
        else
        {
            if (!NpcCommon.TryGetActionCode(name, out int code))
                return Fail($"Action '{name}' is not in the Delphi command registry.", out error);
            if (!TryCompileAction(name, code, syntax.Parameters, syntax.CommandLine,
                    out command, out error))
                return false;
        }

        error = null;
        return true;
    }

    private static bool TryCompileCondition(string name, int code, IReadOnlyList<string> operands,
        string commandLine, bool negate,
        out NpcCommandInfo? command, out string? error)
    {
        command = null;
        int requiredCount = name switch
        {
            "ISSYSOP" or "ISADMIN" => 0,
            "RANDOMEX" => 2,
            "RANDOM" or "GENDER" or "CHECKLEVEL" or "CHECKJOB" or "CHECKGOLD" => 1,
            _ => -1
        };
        if (requiredCount < 0)
            return Fail($"Condition '{name}' has no migrated literal handler; its registry entry alone is insufficient.", out error);
        if (operands.Count != requiredCount)
            return Fail($"Condition '{name}' requires exactly {requiredCount} literal operand(s).", out error);

        if (name == "GENDER" && !operands[0].Equals("MAN", StringComparison.OrdinalIgnoreCase))
            return Fail("Only GENDER MAN is in the reviewed literal subset; other gender spellings need a documented source token.", out error);

        if (name == "CHECKJOB" && !IsSupportedJob(operands[0]))
            return Fail("CHECKJOB requires a literal WAR/WIZ/TAO prefix or the exact Chinese job name.", out error);

        var numericOperands = new int[operands.Count];
        for (int index = 0; index < operands.Count; index++)
        {
            if (ContainsVariableOrFormat(operands[index]))
                return Fail($"Condition '{name}' operand {index + 1} uses variable/format expansion, which is not implemented by this compiler.", out error);

            if (name is "RANDOM" or "RANDOMEX" or "CHECKLEVEL" or "CHECKGOLD")
            {
                if (!TryParseInt32Literal(operands[index], out numericOperands[index]))
                    return Fail($"Condition '{name}' operand {index + 1} must be a signed 32-bit decimal literal.", out error);
            }
        }

        if (name == "RANDOM" && numericOperands[0] <= 0)
            return Fail("RANDOM requires a positive bound; RANDOM(0) relies on Delphi-specific unbounded random semantics.", out error);
        if (name == "RANDOMEX" && numericOperands[1] <= 0)
            return Fail("RANDOMEX requires a positive upper bound.", out error);

        command = CreateCommand(code, operands, numericOperands, commandLine, negate);
        error = null;
        return true;
    }

    private static bool TryCompileAction(string name, int code, IReadOnlyList<string> operands,
        string commandLine,
        out NpcCommandInfo? command, out string? error)
    {
        command = null;
        int requiredCount = name switch
        {
            "BREAK" => 0,
            "GOTO" => 1,
            _ => -1
        };
        if (requiredCount < 0)
            return Fail($"Action '{name}' has no migrated literal handler; its registry entry alone is insufficient.", out error);
        if (operands.Count != requiredCount)
            return Fail($"Action '{name}' requires exactly {requiredCount} literal operand(s).", out error);

        if (name == "GOTO")
        {
            string label = operands[0];
            if (label.Length < 2 || label[0] != '@' ||
                label.Contains('(') || label.Contains(')') || label.Contains('.') ||
                label.Contains(',') || label.Contains('|') || label.Any(c => c <= ' ') ||
                ContainsVariableOrFormat(label))
                return Fail("GOTO literal subset requires a static @label without parameters, target prefixes, or expansion.", out error);
        }

        if (operands.Any(ContainsVariableOrFormat))
            return Fail($"Action '{name}' operands cannot use variable or format expansion in the literal subset.", out error);

        command = CreateCommand(code, operands, numericValues: null, commandLine, negate: false);
        error = null;
        return true;
    }

    private static NpcCommandInfo CreateCommand(int code, IReadOnlyList<string> operands, int[]? numericValues,
        string? commandLine, bool negate)
    {
        var command = new NpcCommandInfo
        {
            CommandCode = code,
            Negate = negate,
            CommandLine = commandLine ?? string.Empty
        };
        for (int index = 0; index < operands.Count; index++)
        {
            string value = operands[index];
            int number = numericValues is not null
                ? numericValues[index]
                : TryParseInt32Literal(value, out int parsed) ? parsed : 0;
            command.Parameters[index] = new NpcCommandParameter
            {
                RawText = value,
                Text = value,
                Number = number,
                // NpcVariableAttribute.None is zero in the migrated model. Literal
                // compiler output never asks ProcessParameters to expand a value.
                VariableAttribute = 0
            };
        }
        return command;
    }

    private static bool IsSupportedJob(string value) =>
        value.StartsWith("WAR", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("WIZ", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("TAO", StringComparison.OrdinalIgnoreCase) ||
        value is "战士" or "法师" or "道士";

    private static bool ContainsVariableOrFormat(string value) =>
        value.Contains('.') || VariableOrFormatMarkers.Any(value.Contains);

    private static bool TryParseInt32Literal(string text, out int value)
    {
        if (text.Length == 0 || text.Any(character => character is not (>= '0' and <= '9') && character is not '+' and not '-'))
        {
            value = 0;
            return false;
        }
        if (text.Count(character => character is '+' or '-') > 1 ||
            (text[0] is not ('+' or '-') && text.Any(character => character is '+' or '-')))
        {
            value = 0;
            return false;
        }
        return int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    private static bool Fail(string message, out string? error)
    {
        error = message;
        return false;
    }
}
