using GameOfGeeM2.CSharp.M2Engine;

var compiler = new ProbeCompiler();
var parser = new NpcScriptParser(compiler);

const string script = """
; top comment
[@main TRUE]
#IF (2)
ISADMIN
#ACT
SET G1 7
#SAY
Hello
world
#OR
RANDOM 3
#ACT
GOTO @done
#ELSEACT
SET G1 0
#ELSESAY
Denied
[@next FALSE]
#IF
NOT ISADMIN
#SAY
Welcome
""";

NpcScriptParseResult parsed = parser.Parse(script, "test.txt");
Check(parsed.Success, JoinDiagnostics(parsed));
NpcScriptDocument document = parsed.Document!;
Check(document.SourceName == "test.txt" && document.Labels.Count == 2, "source name and label count");
Check(document.Labels[0].Name == "@main" && document.Labels[0].AllowExternalJump,
    "labels are sorted and TRUE permits external jump");
Check(document.Labels[1].Name == "@next" && !document.Labels[1].AllowExternalJump,
    "FALSE external-jump option is retained");

NpcScriptLabel main = document.Labels[0];
Check(main.Procedures.Count == 2, "#IF then #OR follows Delphi procedure partitioning");
Check(main.Procedures[0].Conditions.TrueCount == 2 &&
      main.Procedures[0].Conditions.Items.Single().CommandCode == NpcCommon.nNC_ISADMIN &&
      main.Procedures[0].Actions.Single().CommandCode == NpcCommon.nNA_SET &&
      main.Procedures[0].SayText == "Helloworld",
    "#IF threshold, condition/action commands, and SAY concatenation are preserved");
Check(main.Procedures[1].Conditions.Type == NpcConditionListType.Or &&
      main.Procedures[1].Conditions.Items.Single().CommandCode == NpcCommon.nNC_RANDOM &&
      main.Procedures[1].Actions.Single().CommandCode == NpcCommon.nNA_GOTO,
    "#OR begins the source-compatible OR procedure and #ACT compiles");
Check(main.Procedures[1].ElseActions.Single().CommandCode == NpcCommon.nNA_SET &&
      main.Procedures[1].ElseSayText == "Denied",
    "ELSE action and ELSE say are attached to the current procedure");
Check(document.Labels[1].Procedures.Single().Conditions.Items.Single().Negate,
    "condition prefix NOT maps to NpcCommandInfo.Negate");

NpcScriptParseResult inline = parser.Parse("[@x]\n#IF#ACT\nSET G1 1", "inline.txt");
Check(inline.Success && inline.Document!.Labels.Single().Procedures.Single().Actions.Count == 1,
    "recognized section markers split on a shared line like ProcessCommandText");

NpcScriptParseResult quoted = parser.Parse("[@q]\n#ACT\nSET T1 \"hello world\"", "quoted.txt");
Check(quoted.Success && quoted.Document!.Labels.Single().Procedures.Single().Actions.Single()
        .Parameters[1].RawText == "hello world",
    "quoted command arguments preserve spaces while removing Delphi quotes");

NpcScriptParseResult block = parser.ParseLabelBlock(
    "[@before]\n#SAY\nskip\n[@target]\n{\n#SAY\ninside\n}\n[@after]\n#SAY\nignore",
    "@target", "calls.txt");
Check(block.Success && block.Document!.Labels.Count == 1 &&
      block.Document.Labels[0].Name == "@target" &&
      block.Document.Labels[0].Procedures.Single().SayText == "inside",
    "in-memory call-label extraction takes only the requested brace-delimited label");

ExpectFailure("[@x]\n#ACT\n#CALL[child.txt] @child", "NPCP012", "#CALL requires unsupported preprocessing");
ExpectFailure(NpcScriptParser.EncryptedLineScriptMarker + "\n[@x]\n#SAY\nsecret", "NPCP001",
    "encrypted script marker is rejected");
ExpectFailure("[@x]\n{Quest 10}\n#SAY\ntext", "NPCP011", "quest metadata is rejected");
ExpectFailure("[@x]\n#ACT\nSET G1 1\n}", "NPCP006", "ordinary parser rejects unbounded closing braces");
ExpectFailure("not a label", "NPCP010", "executable text outside labels is rejected");
ExpectFailure("[@x]\n#IF\nNOT", "NPCP023", "incomplete NOT is diagnosed");
ExpectFailure("[@x]\n#ACT\nSET G1 1 2 3 4 5 6 7 8 9 10 11", "NPCP017",
    "more than ten parameters is rejected before compilation");
ExpectFailure("[@x]\n#ACT\nUNMAPPED value", "NPCP018", "unknown command compilation is rejected");

NpcScriptParseResult duplicate = parser.Parse("[@x]\n#SAY\na\n[@X]\n#SAY\nb", "duplicate.txt");
Check(!duplicate.Success && duplicate.Document is null && duplicate.Diagnostics.Any(d => d.Code == "NPCP008"),
    "duplicate case-insensitive labels fail closed with no executable partial document");

Console.WriteLine("NPC script parser subset checks passed.");

void ExpectFailure(string text, string code, string message)
{
    NpcScriptParseResult failure = parser.Parse(text, "failure.txt");
    Check(!failure.Success && failure.Document is null && failure.Diagnostics.Any(d => d.Code == code),
        message + ": " + JoinDiagnostics(failure));
}

static string JoinDiagnostics(NpcScriptParseResult result) =>
    string.Join(Environment.NewLine, result.Diagnostics.Select(d => d.ToString()));

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class ProbeCompiler : INpcScriptCommandCompiler
{
    public bool TryCompile(NpcScriptCommandSyntax syntax, out NpcCommandInfo? command, out string? error)
    {
        int code = 0;
        bool registered = syntax.Kind switch
        {
            NpcScriptCommandKind.Condition => NpcCommon.TryGetConditionCode(syntax.Name, out code),
            NpcScriptCommandKind.Action => NpcCommon.TryGetActionCode(syntax.Name, out code),
            _ => false
        };
        if (!registered || syntax.Name is not ("ISADMIN" or "RANDOM" or "SET" or "GOTO"))
        {
            command = null;
            error = $"Probe compiler does not provide a concrete handler for {syntax.Kind} '{syntax.Name}'.";
            return false;
        }

        command = new NpcCommandInfo
        {
            CommandCode = code,
            Negate = syntax.Negate,
            CommandLine = syntax.CommandLine
        };
        for (int index = 0; index < syntax.Parameters.Count; index++)
        {
            string parameter = syntax.Parameters[index];
            if (parameter.Contains('$') || parameter.Contains('<') || parameter.Contains('>'))
            {
                command = null;
                error = "Probe compiler rejects variable and format expressions without a real M2 variable host.";
                return false;
            }

            command.Parameters[index] = new NpcCommandParameter
            {
                RawText = parameter,
                Text = parameter,
                Number = int.TryParse(parameter, out int value) ? value : 0,
                VariableAttribute = 0
            };
        }

        error = null;
        return true;
    }
}
