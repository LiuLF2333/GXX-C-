using GameOfGeeM2.CSharp.M2Engine;

var compiler = new NpcLiteralScriptCommandCompiler();

Check(Compile(NpcScriptCommandKind.Condition, "ISADMIN").CommandCode == NpcCommon.nNC_ISADMIN,
    "zero-operand ISADMIN maps to its registered Delphi code");
Check(Compile(NpcScriptCommandKind.Condition, "ISSYSOP").CommandCode == NpcCommon.nNC_ISSYSOP,
    "zero-operand ISSYSOP maps to its registered Delphi code");

NpcCommandInfo checkLevel = Compile(NpcScriptCommandKind.Condition, "CHECKLEVEL", "-12");
Check(checkLevel.CommandCode == NpcCommon.nNC_CHECKLEVEL &&
      checkLevel.Parameters[0].Number == -12 && checkLevel.Parameters[0].Text == "-12" &&
      checkLevel.Parameters[0].RawText == "-12" && checkLevel.Parameters[0].VariableAttribute == 0,
    "signed decimal CHECKLEVEL literal preserves raw, text and numeric forms");
Check(Compile(NpcScriptCommandKind.Condition, "RANDOM", "17").CommandCode == NpcCommon.nNC_RANDOM,
    "RANDOM maps through the exact registry entry");
Check(Compile(NpcScriptCommandKind.Condition, "RANDOMEX", "1", "8").CommandCode == NpcCommon.nNC_RANDOMEX,
    "RANDOMEX maps through the exact registry entry");
Check(Compile(NpcScriptCommandKind.Condition, "GENDER", "MAN").Parameters[0].Text == "MAN",
    "the canonical MAN gender literal is preserved");
Check(Compile(NpcScriptCommandKind.Condition, "CHECKJOB", "战士").Parameters[0].Text == "战士" &&
      Compile(NpcScriptCommandKind.Condition, "CHECKJOB", "WIZARD").Parameters[0].Text == "WIZARD",
    "supported Chinese and source-prefix job literals are retained");

NpcScriptCommandSyntax negated = MakeSyntax(NpcScriptCommandKind.Condition, "ISADMIN", Array.Empty<string>(), negate: true);
Check(compiler.TryCompile(negated, out NpcCommandInfo? negatedCommand, out _) && negatedCommand!.Negate,
    "condition NOT becomes NpcCommandInfo.Negate");
ExpectFailure(MakeSyntax(NpcScriptCommandKind.Action, "BREAK", Array.Empty<string>(), negate: true), "NOT is condition-only");

Check(Compile(NpcScriptCommandKind.Action, "BREAK").CommandCode == NpcCommon.nNA_BREAK,
    "zero-operand BREAK maps to its registered Delphi code");
NpcCommandInfo goTo = Compile(NpcScriptCommandKind.Action, "GOTO", "@next");
Check(goTo.CommandCode == NpcCommon.nNA_GOTO && goTo.Parameters[0].RawText == "@next" &&
      goTo.Parameters[0].VariableAttribute == 0,
    "static single-label GOTO is emitted as a literal command");

ExpectFailure(Syntax(NpcScriptCommandKind.Condition, "UNKNOWN", "1"), "unknown registry identifier");
ExpectFailure(Syntax(NpcScriptCommandKind.Condition, "HERO.CHECKLEVEL", "1"), "target-prefixed condition");
ExpectFailure(Syntax(NpcScriptCommandKind.Condition, "CHECKLEVEL", "$GLOBAL(1)"), "dynamic condition operand");
ExpectFailure(Syntax(NpcScriptCommandKind.Condition, "GENDER", "<$H.GENDER>"), "format expression");
ExpectFailure(Syntax(NpcScriptCommandKind.Condition, "CHECKLEVEL", "2147483648"), "numeric overflow");
ExpectFailure(Syntax(NpcScriptCommandKind.Condition, "RANDOM", "0"), "unbounded RANDOM zero");
ExpectFailure(Syntax(NpcScriptCommandKind.Condition, "RANDOMEX", "1", "0"), "nonpositive RANDOMEX bound");
ExpectFailure(Syntax(NpcScriptCommandKind.Condition, "GENDER", "FEMALE"), "unverified gender token");
ExpectFailure(Syntax(NpcScriptCommandKind.Condition, "CHECKJOB", "NOCLASS"), "unmatched CHECKJOB literal");
ExpectFailure(Syntax(NpcScriptCommandKind.Condition, "ISADMIN", "extra"), "wrong zero-argument arity");
ExpectFailure(Syntax(NpcScriptCommandKind.Condition, "RANDOM", "1", "2"), "wrong one-argument arity");
ExpectFailure(Syntax(NpcScriptCommandKind.Action, "GOTO", "@next(1)"), "parameterized GOTO");
ExpectFailure(Syntax(NpcScriptCommandKind.Action, "GOTO", "next"), "GOTO without a static label marker");
ExpectFailure(Syntax(NpcScriptCommandKind.Action, "SET", "[1]", "5"), "special SET bracket transform");
ExpectFailure(Syntax(NpcScriptCommandKind.Action, "RESET", "[1]", "3"), "special RESET bracket transform");
ExpectFailure(Syntax(NpcScriptCommandKind.Action, "CLOSE"), "object-handle-dependent CLOSE");
ExpectFailure(Syntax(NpcScriptCommandKind.Action, "CANCELHEROFORCEPEACEMODE"), "licensed action");

NpcScriptParseResult parsed = new NpcScriptParser(compiler).Parse("""
[@main]
#IF
NOT ISADMIN
#ACT
BREAK
""", "literal.txt");
Check(parsed.Success && parsed.Document!.Labels.Single().Procedures.Single().Conditions.Items.Single().Negate &&
      parsed.Document.Labels.Single().Procedures.Single().Actions.Single().CommandCode == NpcCommon.nNA_BREAK,
    "parser and production literal compiler connect to NpcCommandInfo structures");

NpcScriptParseResult quoted = new NpcScriptParser(compiler).Parse("""
[@main]
#ACT
GOTO "@next"
""", "quoted.txt");
Check(quoted.Success && quoted.Document!.Labels.Single().Procedures.Single().Actions.Single()
        .Parameters[0].RawText == "@next",
    "quoted static labels are unquoted by parser then compiled as literal GOTO operands");

NpcScriptParseResult unsupported = new NpcScriptParser(compiler).Parse("[@main]\n#ACT\nSET [1] 2", "unsupported.txt");
Check(!unsupported.Success && unsupported.Document is null && unsupported.Diagnostics.Any(d => d.Code == "NPCP018"),
    "special preprocessing rejection fails the document closed with a source diagnostic");

Console.WriteLine("NPC literal command compiler checks passed.");

NpcCommandInfo Compile(NpcScriptCommandKind kind, string name, params string[] operands)
{
    Check(compiler.TryCompile(Syntax(kind, name, operands), out NpcCommandInfo? command, out string? error),
        $"{name} should compile: {error}");
    return command!;
}

NpcScriptCommandSyntax Syntax(NpcScriptCommandKind kind, string name,
    params string[] operands) => MakeSyntax(kind, name, operands);

NpcScriptCommandSyntax MakeSyntax(NpcScriptCommandKind kind, string name,
    string[] operands, bool negate = false) => new(kind, name, name + " " + string.Join(' ', operands),
        Array.AsReadOnly(operands), "compiler-test.txt", 1, negate);

void ExpectFailure(NpcScriptCommandSyntax syntax, string scenario)
{
    Check(!compiler.TryCompile(syntax, out NpcCommandInfo? command, out string? error) &&
          command is null && !string.IsNullOrWhiteSpace(error),
        $"{scenario} is rejected with an explicit error");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
