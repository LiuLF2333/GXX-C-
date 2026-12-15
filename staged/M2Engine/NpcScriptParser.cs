using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Parses the plain-text, single-file NPC script subset that can be translated
/// without loading LocalDB globals or fabricating NPC command handlers.
/// Include/call/define, quest metadata, merchant data, and encrypted scripts are
/// rejected with source diagnostics. A successful parse does not execute a script.
/// </summary>
public sealed class NpcScriptParser
{
    public const string EncryptedLineScriptMarker = ";+++++++****+++++++";
    public const string EncryptedFileScriptMarker = ";-------****-------";

    private static readonly string[] UnsupportedDirectivePrefixes =
    [
        "#CALL", "#INCLUDE", "#DEFINE", "#ADEFINE", "#SETHOME", "#RAND",
        "#QUEST", "#GOQUEST", "#ENDQUEST"
    ];

    private readonly INpcScriptCommandCompiler _commandCompiler;

    public NpcScriptParser(INpcScriptCommandCompiler commandCompiler) =>
        _commandCompiler = commandCompiler ?? throw new ArgumentNullException(nameof(commandCompiler));

    /// <summary>Parses a complete, unencrypted plain-text script.</summary>
    public NpcScriptParseResult Parse(string text, string sourceName = "&lt;memory&gt;")
    {
        ArgumentNullException.ThrowIfNull(text);
        return ParseLines(ToLines(text), NormalizeSourceName(sourceName), allowBlockDelimiters: false);
    }

    /// <summary>
    /// Extracts one existing [label]...} block from an in-memory call-file and
    /// parses that block. This mirrors LocalDB.LoadCallScript's label extraction;
    /// it does not read files, resolve #CALL chains, or decrypt data.
    /// </summary>
    public NpcScriptParseResult ParseLabelBlock(string text, string requestedLabel,
        string sourceName = "&lt;call-file&gt;")
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(requestedLabel);

        string normalizedLabel = DelphiTrim(requestedLabel);
        if (normalizedLabel.Length == 0 || normalizedLabel.Contains('[') || normalizedLabel.Contains(']'))
            return Failure(NormalizeSourceName(sourceName), 1, "NPCP003", "Requested label must be a plain label name.");

        string normalizedSource = NormalizeSourceName(sourceName);
        IReadOnlyList<NpcScriptSourceLine> lines = ToLines(text);
        string header = "[" + normalizedLabel + "]";
        int start = -1;
        for (int index = 0; index < lines.Count; index++)
        {
            string candidate = DelphiTrim(lines[index].Text);
            int close = candidate.IndexOf(']');
            if (candidate.Length > 0 && candidate[0] == '[' && close >= 0 &&
                string.Equals(candidate[..(close + 1)], header, StringComparison.OrdinalIgnoreCase))
            {
                start = index;
                break;
            }
        }
        if (start < 0)
            return Failure(normalizedSource, 1, "NPCP004", $"Call-file label [{normalizedLabel}] was not found.");

        var block = new List<NpcScriptSourceLine>();
        bool ended = false;
        for (int index = start; index < lines.Count; index++)
        {
            NpcScriptSourceLine line = lines[index];
            string trimmed = DelphiTrim(line.Text);
            if (index > start && trimmed.StartsWith("}", StringComparison.Ordinal))
            {
                ended = true;
                break;
            }
            if (trimmed == "{")
                continue;
            block.Add(line);
        }
        if (!ended)
            return Failure(normalizedSource, lines[start].Number, "NPCP005", "Call-file label block has no closing '}' line.");

        return ParseLines(block, normalizedSource, allowBlockDelimiters: true);
    }

    private NpcScriptParseResult ParseLines(IReadOnlyList<NpcScriptSourceLine> sourceLines,
        string sourceName, bool allowBlockDelimiters)
    {
        var diagnostics = new List<NpcScriptDiagnostic>();
        if (sourceLines.Count > 0 && IsEncryptedMarker(DelphiTrim(sourceLines[0].Text)))
        {
            AddError(diagnostics, sourceName, sourceLines[0].Number, "NPCP001",
                "Encrypted script marker is present; the Delphi decrypt plugin hook is unavailable.");
            return new NpcScriptParseResult(null, diagnostics);
        }

        List<NpcScriptSourceLine> expandedLines = ExpandInlineSectionMarkers(sourceLines, sourceName, diagnostics);
        if (diagnostics.Count != 0)
            return new NpcScriptParseResult(null, diagnostics);

        var labelBuilders = new List<LabelBuilder>();
        var labelNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        LabelBuilder? currentLabel = null;

        foreach (NpcScriptSourceLine sourceLine in expandedLines)
        {
            string line = DelphiTrim(sourceLine.Text);
            if (line.Length == 0 || line[0] is ';' or '/')
                continue;

            if (allowBlockDelimiters && line == "{")
                continue;
            if (line.StartsWith("}", StringComparison.Ordinal))
            {
                AddError(diagnostics, sourceName, sourceLine.Number, "NPCP006",
                    "A closing brace is only valid as the terminator consumed by ParseLabelBlock.");
                continue;
            }

            if (line[0] == '[')
            {
                if (!TryParseLabelHeader(line, out string? labelName, out bool allowExternal,
                        out string? headerError))
                {
                    AddError(diagnostics, sourceName, sourceLine.Number, "NPCP007", headerError!);
                    currentLabel = null;
                    continue;
                }
                if (!labelNames.Add(labelName!))
                {
                    AddError(diagnostics, sourceName, sourceLine.Number, "NPCP008",
                        $"Duplicate NPC label [{labelName}] is ambiguous.");
                    currentLabel = null;
                    continue;
                }

                currentLabel = new LabelBuilder(labelName!, allowExternal, sourceLine.Number);
                labelBuilders.Add(currentLabel);
                continue;
            }

            if (currentLabel is null)
            {
                if (line[0] == '{' || line.StartsWith("#", StringComparison.Ordinal))
                    AddError(diagnostics, sourceName, sourceLine.Number, "NPCP009",
                        "Script content before the first [label] is unsupported.");
                else
                    AddError(diagnostics, sourceName, sourceLine.Number, "NPCP010",
                        "Non-comment content before the first [label] is not executable script data.");
                continue;
            }

            if (line[0] == '#')
            {
                ApplyDirective(line, sourceName, sourceLine.Number, currentLabel, diagnostics);
                continue;
            }

            if (line[0] == '{')
            {
                AddError(diagnostics, sourceName, sourceLine.Number, "NPCP011",
                    line.StartsWith("{Quest", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("{~Quest", StringComparison.OrdinalIgnoreCase)
                        ? "Quest metadata blocks are not migrated."
                        : "Merchant goods/configuration blocks are not migrated.");
                continue;
            }

            CompileStatement(line, sourceName, sourceLine.Number, currentLabel, diagnostics);
        }

        if (labelBuilders.Count == 0 && diagnostics.Count == 0)
            AddError(diagnostics, sourceName, 1, "NPCP002", "The script contains no [label] records.");

        if (diagnostics.Count != 0)
            return new NpcScriptParseResult(null, diagnostics);

        // Delphi calls NPC.DoSort before the label binary search is used.
        NpcScriptLabel[] sorted = labelBuilders
            .Select(label => label.Freeze())
            .OrderBy(label => label.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(label => label.SourceLine)
            .ToArray();
        return new NpcScriptParseResult(new NpcScriptDocument(sourceName, Array.AsReadOnly(sorted)), diagnostics);
    }

    private void ApplyDirective(string line, string sourceName, int sourceLine,
        LabelBuilder label, List<NpcScriptDiagnostic> diagnostics)
    {
        int separator = line.IndexOfAny([' ', '\t', '(']);
        string directive = separator < 0 ? line.ToUpperInvariant() : line[..separator].ToUpperInvariant();
        string remainder = separator < 0 ? string.Empty : DelphiTrim(line[separator..]);

        if (UnsupportedDirectivePrefixes.Any(prefix =>
                line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                (line.Length == prefix.Length || line[prefix.Length] <= ' ' || line[prefix.Length] == '[')))
        {
            string unsupported = UnsupportedDirectivePrefixes.First(prefix =>
                line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            AddError(diagnostics, sourceName, sourceLine, "NPCP012",
                $"{unsupported} preprocessing is not implemented; refusing to skip it.");
            return;
        }

        switch (directive)
        {
            case "#IF":
            case "#OR":
            {
                int trueCount = 0;
                if (directive == "#IF" && remainder.Length > 0)
                {
                    if (remainder.Length < 3 || remainder[0] != '(' || remainder[^1] != ')' ||
                        !int.TryParse(DelphiTrim(remainder[1..^1]), NumberStyles.Integer,
                            CultureInfo.InvariantCulture, out trueCount) || trueCount is < 0 or > byte.MaxValue)
                    {
                        AddError(diagnostics, sourceName, sourceLine, "NPCP013",
                            "#IF supports only an optional integer true-count form: #IF (N), where 0 <= N <= 255.");
                        return;
                    }
                }
                else if (remainder.Length != 0)
                {
                    AddError(diagnostics, sourceName, sourceLine, "NPCP014",
                        $"{directive} is a section marker and cannot contain trailing text.");
                    return;
                }

                // LocalDB sets TrueCount on the current procedure before deciding
                // whether the marker starts a fresh procedure. Preserve that order.
                if (directive == "#IF" && remainder.Length > 0)
                    label.Current.TrueCount = trueCount;

                NpcScriptProcedureBuilder current = label.Current;
                if (current.Conditions.Count > 0 || current.SayText.Length > 0 ||
                    current.Actions.Count > 0)
                    current = label.StartProcedure();

                current.ConditionType = directive == "#OR" ? NpcConditionListType.Or : NpcConditionListType.And;
                label.Section = ScriptSection.Conditions;
                return;
            }
            case "#ACT":
                SetEmptySection(remainder, directive, sourceName, sourceLine, diagnostics);
                label.Section = ScriptSection.Actions;
                return;
            case "#SAY":
                SetEmptySection(remainder, directive, sourceName, sourceLine, diagnostics);
                label.Section = ScriptSection.Say;
                return;
            case "#ELSEACT":
                SetEmptySection(remainder, directive, sourceName, sourceLine, diagnostics);
                label.Section = ScriptSection.ElseActions;
                return;
            case "#ELSESAY":
                SetEmptySection(remainder, directive, sourceName, sourceLine, diagnostics);
                label.Section = ScriptSection.ElseSay;
                return;
            default:
                AddError(diagnostics, sourceName, sourceLine, "NPCP015",
                    $"Unsupported or malformed NPC script directive '{directive}'.");
                return;
        }
    }

    private void CompileStatement(string line, string sourceName, int sourceLine,
        LabelBuilder label, List<NpcScriptDiagnostic> diagnostics)
    {
        if (label.Section is ScriptSection.Say or ScriptSection.ElseSay)
        {
            if (label.Section == ScriptSection.Say)
                label.Current.SayText.Append(line);
            else
                label.Current.ElseSayText.Append(line);
            return;
        }

        if (!TryParseCommand(line, out string? commandName, out string[]? parameters, out string? parseError))
        {
            AddError(diagnostics, sourceName, sourceLine, "NPCP016", parseError!);
            return;
        }
        bool negate = false;
        if (label.Section == ScriptSection.Conditions && commandName!.Equals("NOT", StringComparison.OrdinalIgnoreCase))
        {
            if (parameters!.Length == 0)
            {
                AddError(diagnostics, sourceName, sourceLine, "NPCP023",
                    "NOT must be followed by a registered condition command.");
                return;
            }
            negate = true;
            commandName = parameters[0].ToUpperInvariant();
            parameters = parameters.Skip(1).ToArray();
        }

        if (parameters!.Length > 10)
        {
            AddError(diagnostics, sourceName, sourceLine, "NPCP017",
                "Delphi command records hold at most ten parameters.");
            return;
        }

        var syntax = new NpcScriptCommandSyntax(label.Section == ScriptSection.Conditions
                ? NpcScriptCommandKind.Condition
                : NpcScriptCommandKind.Action,
            commandName!, line, Array.AsReadOnly(parameters), sourceName, sourceLine, negate);
        if (!_commandCompiler.TryCompile(syntax, out NpcCommandInfo? command, out string? compilerError) || command is null)
        {
            AddError(diagnostics, sourceName, sourceLine, "NPCP018",
                compilerError ?? $"Command '{commandName}' is not supported by the configured command compiler.");
            return;
        }

        if (command.Parameters.Length < parameters.Length)
        {
            AddError(diagnostics, sourceName, sourceLine, "NPCP019",
                "The configured compiler returned a command record smaller than the parsed parameter list.");
            return;
        }

        if (label.Section == ScriptSection.Conditions)
            label.Current.Conditions.Add(command);
        else if (label.Section == ScriptSection.Actions)
            label.Current.Actions.Add(command);
        else if (label.Section == ScriptSection.ElseActions)
            label.Current.ElseActions.Add(command);
        else
            AddError(diagnostics, sourceName, sourceLine, "NPCP020", "Invalid internal section state.");
    }

    private static bool TryParseCommand(string line, out string? name,
        out string[]? parameters, out string? error)
    {
        var tokens = new List<string>();
        int cursor = 0;
        while (cursor < line.Length)
        {
            while (cursor < line.Length && line[cursor] <= ' ')
                cursor++;
            if (cursor == line.Length)
                break;

            if (line[cursor] == '"')
            {
                int close = line.IndexOf('"', cursor + 1);
                if (close < 0)
                {
                    name = null;
                    parameters = null;
                    error = "Quoted script command token has no closing double-quote.";
                    return false;
                }
                tokens.Add(line[(cursor + 1)..close]);
                cursor = close + 1;
                if (cursor < line.Length && line[cursor] > ' ')
                {
                    name = null;
                    parameters = null;
                    error = "A quoted command token must be followed by a space or tab.";
                    return false;
                }
            }
            else
            {
                int start = cursor;
                while (cursor < line.Length && line[cursor] is not (' ' or '\t'))
                    cursor++;
                tokens.Add(line[start..cursor]);
            }
        }

        if (tokens.Count == 0)
        {
            name = null;
            parameters = null;
            error = "Script command is empty.";
            return false;
        }

        name = tokens[0].ToUpperInvariant();
        parameters = tokens.Skip(1).ToArray();
        error = null;
        return true;
    }

    private static bool TryParseLabelHeader(string line, out string? label, out bool allowExternal,
        out string? error)
    {
        label = null;
        allowExternal = false;
        error = null;
        int close = line.IndexOf(']');
        if (close < 0)
        {
            error = "Label header has no closing ']' character.";
            return false;
        }
        int secondOpen = line.IndexOf('[', 1);
        if (secondOpen >= 0 && secondOpen < close)
        {
            error = "Nested '[' characters are unsupported in a label header.";
            return false;
        }

        string content = DelphiTrim(line[1..close]);
        int tokenEnd = content.IndexOfAny([' ', '\t']);
        label = DelphiTrim(tokenEnd < 0 ? content : content[..tokenEnd]);
        if (label.Length == 0)
        {
            error = "Label header name is empty.";
            return false;
        }

        string option = tokenEnd < 0 ? string.Empty : DelphiTrim(content[tokenEnd..]);
        if (option.Length > 0)
        {
            if (!option.Equals("TRUE", StringComparison.OrdinalIgnoreCase) &&
                !option.Equals("FALSE", StringComparison.OrdinalIgnoreCase))
            {
                error = "Label header's optional external-jump flag must be TRUE or FALSE.";
                return false;
            }
            allowExternal = option.Equals("TRUE", StringComparison.OrdinalIgnoreCase);
        }

        if (DelphiTrim(line[(close + 1)..]).Length > 0)
        {
            error = "Unexpected content follows the label header.";
            return false;
        }
        return true;
    }

    private static void SetEmptySection(string remainder, string directive,
        string sourceName, int sourceLine, List<NpcScriptDiagnostic> diagnostics)
    {
        if (remainder.Length > 0)
            AddError(diagnostics, sourceName, sourceLine, "NPCP021",
                $"{directive} is a section marker and cannot contain trailing text.");
    }

    private static List<NpcScriptSourceLine> ExpandInlineSectionMarkers(
        IReadOnlyList<NpcScriptSourceLine> sourceLines, string sourceName,
        List<NpcScriptDiagnostic> diagnostics)
    {
        var output = new List<NpcScriptSourceLine>();
        foreach (NpcScriptSourceLine line in sourceLines)
        {
            string trimmed = DelphiTrim(line.Text);
            if (!trimmed.StartsWith('#') || trimmed.IndexOf('#', 1) < 0)
            {
                output.Add(line);
                continue;
            }

            string[] parts = trimmed.Split('#', StringSplitOptions.RemoveEmptyEntries);
            bool recognized = parts.Length >= 2 && parts.All(part =>
            {
                string candidate = "#" + part.TrimStart();
                string name = GetDirectiveName(candidate);
                return name is "#IF" or "#OR" or "#ACT" or "#SAY" or "#ELSEACT" or "#ELSESAY";
            });
            if (!recognized)
            {
                AddError(diagnostics, sourceName, line.Number, "NPCP022",
                    "Combined '#' directives contain a marker outside the supported plain-text subset.");
                continue;
            }

            foreach (string part in parts)
                output.Add(new NpcScriptSourceLine("#" + DelphiTrimStart(part), line.Number));
        }
        return output;
    }

    private static string GetDirectiveName(string line)
    {
        int index = line.IndexOfAny([' ', '\t', '(']);
        return index < 0 ? line.ToUpperInvariant() : line[..index].ToUpperInvariant();
    }

    private static bool IsEncryptedMarker(string line) =>
        line.Equals(EncryptedLineScriptMarker, StringComparison.Ordinal) ||
        line.Equals(EncryptedFileScriptMarker, StringComparison.Ordinal);

    private static string NormalizeSourceName(string? sourceName) =>
        string.IsNullOrWhiteSpace(sourceName) ? "<memory>" : sourceName;

    private static string DelphiTrim(string value)
    {
        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= ' ') start++;
        while (end >= start && value[end] <= ' ') end--;
        return start == 0 && end == value.Length - 1 ? value :
            start > end ? string.Empty : value[start..(end + 1)];
    }

    private static string DelphiTrimStart(string value)
    {
        int start = 0;
        while (start < value.Length && value[start] <= ' ') start++;
        return start == 0 ? value : value[start..];
    }

    private static IReadOnlyList<NpcScriptSourceLine> ToLines(string text)
    {
        string normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        string[] lines = normalized.Split('\n');
        return Array.AsReadOnly(lines.Select((line, index) => new NpcScriptSourceLine(line, index + 1)).ToArray());
    }

    private static NpcScriptParseResult Failure(string sourceName, int line, string code, string message)
    {
        var diagnostics = new List<NpcScriptDiagnostic>();
        AddError(diagnostics, sourceName, line, code, message);
        return new NpcScriptParseResult(null, diagnostics);
    }

    private static void AddError(List<NpcScriptDiagnostic> diagnostics, string sourceName,
        int line, string code, string message) => diagnostics.Add(new NpcScriptDiagnostic(sourceName, line, code, message));

    private enum ScriptSection { Say, Conditions, Actions, ElseActions, ElseSay }

    private sealed class LabelBuilder(string name, bool allowExternalJump, int sourceLine)
    {
        public string Name { get; } = name;
        public bool AllowExternalJump { get; } = allowExternalJump;
        public int SourceLine { get; } = sourceLine;
        public List<NpcScriptProcedureBuilder> Procedures { get; } = [new NpcScriptProcedureBuilder()];
        public ScriptSection Section { get; set; } = ScriptSection.Say;
        public NpcScriptProcedureBuilder Current => Procedures[^1];
        public NpcScriptProcedureBuilder StartProcedure()
        {
            var procedure = new NpcScriptProcedureBuilder();
            Procedures.Add(procedure);
            return procedure;
        }

        public NpcScriptLabel Freeze() => new(Name, AllowExternalJump, SourceLine,
            Array.AsReadOnly(Procedures.Select(procedure => procedure.Freeze()).ToArray()));
    }

    private sealed class NpcScriptProcedureBuilder
    {
        public NpcConditionListType ConditionType { get; set; } = NpcConditionListType.And;
        public int TrueCount { get; set; }
        public List<NpcCommandInfo> Conditions { get; } = new();
        public List<NpcCommandInfo> Actions { get; } = new();
        public List<NpcCommandInfo> ElseActions { get; } = new();
        public StringBuilder SayText { get; } = new();
        public StringBuilder ElseSayText { get; } = new();
        public NpcScriptProcedure Freeze()
        {
            var conditions = new NpcConditionList { Type = ConditionType, TrueCount = TrueCount };
            conditions.Items.AddRange(Conditions);
            return new NpcScriptProcedure(conditions, Array.AsReadOnly(Actions.ToArray()),
                Array.AsReadOnly(ElseActions.ToArray()), SayText.ToString(), ElseSayText.ToString());
        }
    }

    private readonly record struct NpcScriptSourceLine(string Text, int Number);
}

public enum NpcScriptCommandKind { Condition, Action }

public sealed record NpcScriptCommandSyntax(
    NpcScriptCommandKind Kind,
    string Name,
    string CommandLine,
    IReadOnlyList<string> Parameters,
    string SourceName,
    int SourceLine,
    bool Negate);

/// <summary>
/// Supplies only real command compilation. Implementations must reject unknown
/// handlers, variable syntaxes, target expressions, and command-specific forms
/// they cannot represent in NpcCommandInfo.
/// </summary>
public interface INpcScriptCommandCompiler
{
    bool TryCompile(NpcScriptCommandSyntax syntax, out NpcCommandInfo? command, out string? error);
}

public sealed record NpcScriptDiagnostic(string SourceName, int Line, string Code, string Message)
{
    public override string ToString() => $"{SourceName}({Line}): {Code}: {Message}";
}

public sealed class NpcScriptParseResult
{
    public NpcScriptParseResult(NpcScriptDocument? document, IReadOnlyList<NpcScriptDiagnostic> diagnostics)
    {
        Document = document;
        Diagnostics = Array.AsReadOnly(diagnostics.ToArray());
    }

    public bool Success => Document is not null && Diagnostics.Count == 0;
    public NpcScriptDocument? Document { get; }
    public IReadOnlyList<NpcScriptDiagnostic> Diagnostics { get; }
}

public sealed record NpcScriptDocument(string SourceName, IReadOnlyList<NpcScriptLabel> Labels);

public sealed class NpcScriptLabel
{
    internal NpcScriptLabel(string name, bool allowExternalJump, int sourceLine,
        IReadOnlyList<NpcScriptProcedure> procedures)
    {
        Name = name;
        AllowExternalJump = allowExternalJump;
        SourceLine = sourceLine;
        Procedures = Array.AsReadOnly(procedures.ToArray());
    }

    public string Name { get; }
    public bool AllowExternalJump { get; }
    public int SourceLine { get; }
    public IReadOnlyList<NpcScriptProcedure> Procedures { get; }
}

public sealed record NpcScriptProcedure(
    NpcConditionList Conditions,
    IReadOnlyList<NpcCommandInfo> Actions,
    IReadOnlyList<NpcCommandInfo> ElseActions,
    string SayText,
    string ElseSayText);
