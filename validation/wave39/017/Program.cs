using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static string Escape(string value)
{
    var text = new StringBuilder(value.Length + 8);
    foreach (char character in value)
    {
        text.Append(character switch
        {
            '\0' => "\\0",
            '\t' => "\\t",
            '\r' => "\\r",
            '\n' => "\\n",
            '\\' => "\\\\",
            '"' => "\\\"",
            '\'' => "\\'",
            >= ' ' and <= '~' => character.ToString(),
            _ => $"\\u{(int)character:X4}"
        });
    }
    return text.ToString();
}

static string Normalize(string source) =>
    string.Join(' ', source.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

static string ReadNormalized(string fileName) =>
    Normalize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, fileName)));

static int RequireIndex(string text, string value, string message, int startIndex = 0)
{
    int index = text.IndexOf(value, startIndex, StringComparison.Ordinal);
    Check(index >= 0, message + ": missing " + value);
    return index;
}

static void CheckCalls(RecordingHost host, params string[] expected)
{
    Check(host.Calls.SequenceEqual(expected),
        $"call order expected [{string.Join(", ", expected)}], got [{string.Join(", ", host.Calls)}]");
}

static string[] Append(string value, params string[] items)
{
    var result = new string[items.Length + 1];
    Array.Copy(items, result, items.Length);
    result[^1] = value;
    return result;
}

CheckSourceAnchors();
CheckTokenizerAgainstDelphiOracle();
CheckNamedTokenBoundaries();
CheckCommandNameComparison();
CheckRoutingOrderAndScriptGlobals();
CheckGmRedMessageContext();
CheckExceptionContainment();
CheckHostBoundaryPayloads();
Console.WriteLine("Wave 39/017 HandleCommands parser, routing, and host-boundary checks passed.");

static void CheckSourceAnchors()
{
    string commands = ReadNormalized("HandleCommands.pas");
    int processStart = RequireIndex(commands, "procedure ProcessUserLineMsg(", "Delphi ProcessUserLineMsg anchor");
    int processEnd = commands.IndexOf("end.", processStart, StringComparison.Ordinal);
    Check(processEnd > processStart, "Delphi ProcessUserLineMsg reaches the end of the unit");
    string process = commands[processStart..processEnd];

    int emptyCheck = RequireIndex(process, "if sData = '' then Exit;", "Delphi empty-input guard");
    int pendingCheck = RequireIndex(process, "if m_boSetStoragePwd then", "Delphi pending-password check", emptyCheck);
    Check(emptyCheck < pendingCheck, "Delphi empty input returns before pending-password state is inspected");

    int atCheck = RequireIndex(process, "if sData[1] <> '@' then", "Delphi chat check", pendingCheck);
    int sayCall = RequireIndex(process, "ProcessSayMsg(sData);", "Delphi chat dispatch", atCheck);
    int parseStart = RequireIndex(process, "SC := Copy(sData, 2, Length(sData) - 1);", "Delphi @ removal", sayCall);
    RequireIndex(process, "SC := GetValidStr3(SC, sCmd, [' ', ':', ',', #9]);", "Delphi command tokenization", parseStart);
    RequireIndex(process, "sTemp := SC;", "Delphi raw-tail capture", parseStart);
    for (int parameter = 1; parameter <= 7; parameter++)
    {
        RequireIndex(process,
            $"SC := GetValidStr3(SC, sParam{parameter}, [' ', ':', ',', #9]);",
            $"Delphi sParam{parameter} tokenization",
            parseStart);
    }

    int globalsStart = RequireIndex(process, "g_sInputParam0 := sCmd;", "Delphi input-global assignment");
    int globalsEnd = RequireIndex(process, "g_sInputParams := sTemp;", "Delphi raw-global assignment", globalsStart);
    string globals = process[globalsStart..(globalsEnd + "g_sInputParams := sTemp;".Length)];
    Check(globals.Contains("g_sInputParam6 := sParam6;", StringComparison.Ordinal) &&
          !globals.Contains("g_sInputParam7", StringComparison.Ordinal) &&
          !globals.Contains("sParam7", StringComparison.Ordinal),
        "Delphi stores sCmd plus sParam1..sParam6 in g_sInputParam0..6 and excludes sParam7");

    int gmStart = RequireIndex(process, "if (m_btPermission >= 2) and (Length(sData) > 2) then", "Delphi GM red branch");
    int gmCopy = RequireIndex(process, "sData := Copy(sData, 3, Length(sData) - 2);", "Delphi GM red strip", gmStart);
    int gmTrim = RequireIndex(process, "sData := Copy(sData, 1, g_Config.nSayRedMsgMaxLen);", "Delphi GM red truncation", gmCopy);
    RequireIndex(process, "Exit;", "Delphi GM red unconditional exit", gmTrim);

    int topChat = RequireIndex(process, "sParam1 := sTemp;", "Delphi SendTopChatBoardMsg raw-tail use");
    RequireIndex(process, "CmdSendTopChatBoardMsg(", "Delphi SendTopChatBoardMsg dispatch", topChat);

    int userCmd = RequireIndex(process, "g_UserCmds.GotoLable(PlayObject, sCmd)", "Delphi UserCmd dispatch");
    int userExit = RequireIndex(process, "Exit;", "Delphi UserCmd exit", userCmd);
    string clearBlock = process[userCmd..userExit];
    Check(clearBlock.Contains("g_sInputParam0 := '';", StringComparison.Ordinal) &&
          clearBlock.Contains("g_sInputParam6 := '';", StringComparison.Ordinal) &&
          clearBlock.Contains("g_sInputParams := '';", StringComparison.Ordinal) &&
          !clearBlock.Contains("g_sInputParam7", StringComparison.Ordinal) &&
          !clearBlock.Contains("sParam7", StringComparison.Ordinal),
        "Delphi clears only the seven globals and raw tail after a successful UserCmd script");

    int plugin = RequireIndex(process, "g_PluginManager.HookUserCommand(", "Delphi plugin hook");
    string pluginBlock = process[plugin..(plugin + 500)];
    Check(pluginBlock.Contains("PAnsiChar(AnsiString(sCmd))", StringComparison.Ordinal) &&
          pluginBlock.Contains("PAnsiChar(AnsiString(sParam7))", StringComparison.Ordinal),
        "Delphi plugin hook passes original command text and sParam1..sParam7 as AnsiString PChars");

    int denied = RequireIndex(process, "g_sGameCommandPermissionTooLow", "Delphi permission-denied response");
    int except = RequireIndex(process, "except", "Delphi exception handler", denied);
    string catchBlock = process[except..];
    Check(catchBlock.Contains("MainOutMessage(Format(sExceptionMsg, [sData]));", StringComparison.Ordinal) &&
          catchBlock.Contains("MainOutMessage(E.Message);", StringComparison.Ordinal),
        "Delphi catch logs both the current local sData and E.Message");
    Check(process.Contains("CompareText(sCmd,", StringComparison.Ordinal) &&
          process.Contains("SameText(sCmd, 'GetVersion')", StringComparison.Ordinal),
        "Delphi command dispatch uses CompareText/SameText");
    Check(process.Contains("StrToIntDef(", StringComparison.Ordinal) &&
          process.Contains("StrToInt64Def(", StringComparison.Ordinal),
        "Delphi built-in call sites own integer and Int64 parsing");

    string util = ReadNormalized("HUtil32.pas");
    const string unicodeSignature =
        "function GetValidStr3(Str: string; var Dest: string; const Divider: array of Char): string;";
    int utilStart = util.LastIndexOf(unicodeSignature, StringComparison.Ordinal);
    int utilEnd = util.IndexOf("function GetValidStr3(Str: AnsiString", utilStart + 1, StringComparison.Ordinal);
    Check(utilStart >= 0 && utilEnd > utilStart, "active Unicode HUtil32.GetValidStr3 anchor");
    string getValid = util[utilStart..utilEnd];
    Check(getValid.Contains("Dest := Str; Result := '';", StringComparison.Ordinal) &&
          getValid.Contains("Dest := Copy(Str, StartIndex, I - StartIndex);", StringComparison.Ordinal) &&
          getValid.Contains("Result := Copy(Str, I + 1, Len - I);", StringComparison.Ordinal) &&
          getValid.Contains("Dest := Copy(Str, StartIndex, Len - StartIndex + 1);", StringComparison.Ordinal),
        "active GetValidStr3 copies the original string, skips leading dividers, and preserves an all-divider Dest");

    string shared = ReadNormalized("M2Share.pas");
    Check(shared.Contains("g_GMRedMsgCmd: Char = '!';", StringComparison.Ordinal) &&
          shared.Contains("g_sInputParam0: string = '';", StringComparison.Ordinal) &&
          shared.Contains("g_sInputParam6: string = '';", StringComparison.Ordinal) &&
          shared.Contains("g_sInputParams: string = '';", StringComparison.Ordinal),
        "Delphi defaults and global-input declarations are present");

    string npc = ReadNormalized("ObjNpc.pas");
    Check(npc.Contains("nNVN_Param0: sText := g_sInputParam0;", StringComparison.Ordinal) &&
          npc.Contains("nNVN_Param6: sText := g_sInputParam6;", StringComparison.Ordinal) &&
          npc.Contains("nNVN_Params: sText := g_sInputParams;", StringComparison.Ordinal),
        "Delphi NPC script variables expose Param0..Param6 and Params only");

    string player = ReadNormalized("ObjPlayer.pas");
    Check(player.Contains("ProcessUserLineMsg(Self, '@' + g_GameCommand.UnLock.sCmd);", StringComparison.Ordinal) &&
          player.Contains("if ProcessMsg.sMsg <> '' then begin ProcessUserLineMsg(Self, ProcessMsg.sMsg); end;",
              StringComparison.Ordinal),
        "ObjPlayer callers feed synthetic unlock commands and nonempty chat lines into ProcessUserLineMsg");

    string npcAction = ReadNormalized("NpcActionCmd.pas");
    Check(npcAction.Contains("sData := Format('@%s %s %s %s %s %s', [sParam1, sParam2, sParam3, sParam4, sParam5, sParam6]);",
              StringComparison.Ordinal) &&
          npcAction.Contains("ProcessUserLineMsg(PlayObject, sData);", StringComparison.Ordinal) &&
          npcAction.Contains("finally PlayObject.m_btPermission := btOldPermission; PlayObject.m_boFromGmExecute := False; end;",
              StringComparison.Ordinal),
        "GmExecute formats six parameters, calls synchronously, and restores player flags in finally");
}

static void CheckTokenizerAgainstDelphiOracle()
{
    char[] dividers = [' ', ':', ',', '\t'];
    char[] alphabet = ['a', 'B', ' ', ':', ',', '\t', '\0', '@'];

    static void Walk(
        string suffix,
        int remaining,
        char[] alphabet,
        char[] dividers)
    {
        string input = "@" + suffix;
        ParsedFields expected = ParseWithDelphiOracle(input, dividers);
        ParsedUserCommand actual = HandleCommands.ParseCommand(input);

        Check(actual.OriginalInput == input, "exact OriginalInput for " + Escape(input));
        Check(actual.Name == expected.Name, "oracle Name mismatch for " + Escape(input));
        Check(actual.Parameters.SequenceEqual(expected.Parameters),
            "oracle Parameters mismatch for " + Escape(input));
        Check(actual.RawParameters == expected.RawParameters,
            "oracle RawParameters mismatch for " + Escape(input));
        Check(actual.ScriptInputParameters.SequenceEqual(
                [expected.Name, expected.Parameters[0], expected.Parameters[1],
                 expected.Parameters[2], expected.Parameters[3], expected.Parameters[4],
                 expected.Parameters[5]]),
            "Global projection mismatch for " + Escape(input));

        if (remaining == 0) return;
        foreach (char character in alphabet)
            Walk(suffix + character, remaining - 1, alphabet, dividers);
    }

    Walk(string.Empty, 5, alphabet, dividers);
}

static ParsedFields ParseWithDelphiOracle(string input, char[] dividers)
{
    string source = input[1..];
    (string name, source) = DelphiGetValidStr3Oracle(source, dividers);
    string rawParameters = source;
    var parameters = new string[7];
    Array.Fill(parameters, string.Empty);
    for (int index = 0; index < parameters.Length && source.Length != 0; index++)
    {
        (parameters[index], source) = DelphiGetValidStr3Oracle(source, dividers);
    }
    return new ParsedFields(name, parameters, rawParameters);
}

static (string Destination, string Remainder) DelphiGetValidStr3Oracle(string source, char[] dividers)
{
    string destination = source;
    string remainder = string.Empty;
    int length = source.Length;
    if (length == 0 || dividers.Length == 0) return (destination, remainder);

    bool isStart = false;
    int startIndex = 0;
    for (int index = 0; index < length; index++)
    {
        char character = source[index];
        bool isFound = false;
        foreach (char divider in dividers)
        {
            if (character == divider)
            {
                isFound = true;
                break;
            }
        }

        if (isFound)
        {
            if (isStart)
            {
                destination = source[startIndex..index];
                remainder = source[(index + 1)..];
                return (destination, remainder);
            }
        }
        else if (!isStart)
        {
            isStart = true;
            startIndex = index;
        }
    }

    if (startIndex > 0) destination = source[startIndex..];
    return (destination, remainder);
}

static void ExpectParsed(
    string input,
    string name,
    string[] expectedParameters,
    string rawParameters,
    string message)
{
    Check(expectedParameters.Length == 7, message + ": oracle must provide seven parameters");
    ParsedUserCommand parsed = HandleCommands.ParseCommand(input);
    Check(parsed.Name == name, message + ": Name was " + Escape(parsed.Name));
    Check(parsed.Parameters.SequenceEqual(expectedParameters),
        message + ": Parameters were [" + string.Join(", ", parsed.Parameters.Select(Escape)) + "]");
    Check(parsed.RawParameters == rawParameters,
        message + ": RawParameters was " + Escape(parsed.RawParameters));
    Check(parsed.OriginalInput == input, message + ": OriginalInput must be unmodified");
}

static void CheckNamedTokenBoundaries()
{
    ExpectParsed(
        "@SendTopChatBoardMsg  hello,wide text:tail\tlast",
        "SendTopChatBoardMsg",
        ["hello", "wide", "text", "tail", "last", "", ""],
        " hello,wide text:tail\tlast",
        "space/colon/comma/tab field order");

    ExpectParsed(
        "@  \t:Name  one,, two",
        "Name",
        ["one", "two", "", "", "", "", ""],
        " one,, two",
        "leading and repeated separators");

    ExpectParsed(
        "@cmd   ",
        "cmd",
        ["  ", "", "", "", "", "", ""],
        "  ",
        "trailing separators retain Dest after the first delimiter is consumed");

    ExpectParsed(
        "@   ",
        "   ",
        ["", "", "", "", "", "", ""],
        "",
        "all-separator text after @ is retained as sCmd");

    ExpectParsed(
        "@   cmd",
        "cmd",
        ["", "", "", "", "", "", ""],
        "",
        "leading separators are discarded when the command reaches end of line");

    ExpectParsed(
        "@cmd :  ",
        "cmd",
        [":  ", "", "", "", "", "", ""],
        ":  ",
        "an all-separator parameter remains intact");

    ExpectParsed(
        "@cmd:foo\tbar\r\nbaz",
        "cmd",
        ["foo", "bar\r\nbaz", "", "", "", "", ""],
        "foo\tbar\r\nbaz",
        "CR and LF are token data, not separators");

    ExpectParsed(
        "@cmd \u00A0x\u3000y \vz",
        "cmd",
        ["\u00A0x\u3000y", "\vz", "", "", "", "", ""],
        "\u00A0x\u3000y \vz",
        "NBSP, ideographic space, and vertical tab are preserved without Trim");

    ExpectParsed(
        "@cmd 1 2 3 4 5 6 7 8",
        "cmd",
        ["1", "2", "3", "4", "5", "6", "7"],
        "1 2 3 4 5 6 7 8",
        "only seven positional fields are extracted; the eighth remains raw");

    ExpectParsed(
        "@@cmd",
        "@cmd",
        ["", "", "", "", "", "", ""],
        "",
        "an extra @ is ordinary command-name data");

    ExpectParsed(
        "@",
        "",
        ["", "", "", "", "", "", ""],
        "",
        "bare @ has empty command and parameters");

    ExpectParsed(
        "@cmd a\0b c",
        "cmd",
        ["a\0b", "c", "", "", "", "", ""],
        "a\0b c",
        "embedded NUL is retained inside parameters");

    ExpectParsed(
        "@cmd\0tail arg",
        "cmd\0tail",
        ["arg", "", "", "", "", "", ""],
        "arg",
        "embedded NUL is retained inside the command name");

    string longArgument = new('x', 25_000);
    ExpectParsed(
        "@LongCommand " + longArgument + " next",
        "LongCommand",
        [longArgument, "next", "", "", "", "", ""],
        longArgument + " next",
        "active GetValidStr3 has no legacy 20480-byte limit");

    ExpectParsed(
        "@cmd \U0001F600x y",
        "cmd",
        ["\U0001F600x", "y", "", "", "", "", ""],
        "\U0001F600x y",
        "UTF-16 surrogate pairs are not treated as separators");

    bool invalidRejected = false;
    try { HandleCommands.ParseCommand("cmd"); }
    catch (ArgumentException) { invalidRejected = true; }
    Check(invalidRejected, "public ParseCommand rejects input without a leading @");
}

static void CheckCommandNameComparison()
{
    Check(HandleCommands.CommandNamesEqual("GetVersion", "gEtVeRsIoN"),
        "ASCII CompareText/SameText matching is case-insensitive");
    Check(!HandleCommands.CommandNamesEqual("GetVersion", "GetVersions"),
        "command comparison is length-sensitive");
    Check(!HandleCommands.CommandNamesEqual("\u00C9cho", "\u00E9cho"),
        "CompareText does not fold non-ASCII accented letters");
    Check(!HandleCommands.CommandNamesEqual("K", "\u212A"),
        "CompareText does not use Unicode Kelvin-sign folding");
    Check(!HandleCommands.CommandNamesEqual("Stra\u00DFe", "STRASSE"),
        "CompareText does not perform multi-character Unicode case folding");
    Check(HandleCommands.CommandNamesEqual("A\0b", "a\0B"),
        "CompareText compares embedded NUL by length and folds surrounding ASCII");
    Check(!HandleCommands.CommandNamesEqual("Get\0Version", "GetVersion"),
        "embedded NUL does not terminate command-name comparison");
}

static void CheckRoutingOrderAndScriptGlobals()
{
    object player = new();
    var host = new ContextRecordingHost();

    host.Reset();
    host.PendingResult = true;
    HandleCommands.ProcessUserLineMsg(player, string.Empty, host);
    HandleCommands.ProcessUserLineMsg(player, null, host);
    Check(host.Calls.Count == 0, "empty and null input return before password pending hook");

    host.Reset();
    host.PendingResult = true;
    HandleCommands.ProcessUserLineMsg(player, "   ", host);
    CheckCalls(host, "pending");
    Check(host.PendingInputs.SequenceEqual(["   "]), "pending password receives whitespace unchanged");

    host.Reset();
    HandleCommands.ProcessUserLineMsg(player, "hello there", host);
    CheckCalls(host, "pending", "say");
    Check(host.SayMessages.SequenceEqual(["hello there"]), "chat reaches ProcessSayMsg unchanged");

    host.Reset();
    HandleCommands.ProcessUserLineMsg(player, "\0", host);
    CheckCalls(host, "pending", "say");
    Check(host.SayMessages.SequenceEqual(["\0"]), "NUL-only chat is nonempty and preserved");

    host.Reset();
    host.PendingResult = true;
    HandleCommands.ProcessUserLineMsg(player, "@Alias 1", host);
    CheckCalls(host, "pending");
    Check(host.PendingInputs.SequenceEqual(["@Alias 1"]),
        "pending password intercepts @ lines before command parsing");

    const string routeInput = "@Alias 1 2 3 4 5 6 7 8";
    host.Reset();
    HandleCommands.ProcessUserLineMsg(player, routeInput, host);
    CheckCalls(host, "pending", "set", "builtin", "user", "plugin", "denied");
    ParsedUserCommand setCommand = host.LastSetCommand
        ?? throw new InvalidOperationException("FAILED: SetInputParameters was not called");
    Check(setCommand.Name == "Alias" && setCommand.RawParameters == "1 2 3 4 5 6 7 8",
        "SetInputParameters receives parsed sCmd and sTemp");
    Check(setCommand.ScriptInputParameters.SequenceEqual(["Alias", "1", "2", "3", "4", "5", "6"]),
        "global parameter projection is Name plus Parameter1..Parameter6");
    Check(setCommand.Parameter7 == "7",
        "Parameter7 remains available for built-ins/plugins but is not a script global");
    Check(host.ScriptGlobals is not null &&
          host.ScriptGlobals.SequenceEqual(["Alias", "1", "2", "3", "4", "5", "6"]) &&
          host.RawGlobals == "1 2 3 4 5 6 7 8",
        "failed routing leaves assigned globals intact");
    Check(host.DeniedNames.SequenceEqual(["Alias"]), "permission denial receives original command name");

    host.Reset();
    host.BuiltInResult = true;
    HandleCommands.ProcessUserLineMsg(player, "@gEtVeRsIoN arg", host);
    CheckCalls(host, "pending", "set", "builtin");
    Check(host.BuiltInCommands.Count == 1 && host.BuiltInCommands[0].Name == "gEtVeRsIoN",
        "built-in dispatch receives the original command spelling and consumes the line");
    Check(host.ScriptGlobals is not null, "built-in dispatch does not clear input globals");

    host.Reset();
    host.UserResult = true;
    HandleCommands.ProcessUserLineMsg(player, "@Alias 1 2 3 4 5 6 7", host);
    CheckCalls(host, "pending", "set", "builtin", "user", "clear");
    Check(host.UserCommandNames.SequenceEqual(["Alias"]), "UserCmd lookup receives original command spelling");
    Check(host.ScriptGlobals is null && host.RawGlobals is null,
        "successful UserCmd dispatch clears all input globals");

    host.Reset();
    host.UserAliasName = "Go";
    host.UserResult = true;
    HandleCommands.ProcessUserLineMsg(player, "@gO 1 2", host);
    CheckCalls(host, "pending", "set", "builtin", "user", "clear");
    Check(host.LastSetCommand is { Name: "gO" } && host.UserCommandNames.SequenceEqual(["gO"]),
        "ASCII-insensitive UserCmd match preserves original case");

    host.Reset();
    host.PluginResult = true;
    HandleCommands.ProcessUserLineMsg(player, "@plugin one two", host);
    CheckCalls(host, "pending", "set", "builtin", "user", "plugin");
    Check(host.PluginCommands.Count == 1 && host.PluginCommands[0].Name == "plugin" &&
          host.PluginCommands[0].Parameter1 == "one" && host.PluginCommands[0].Parameter2 == "two",
        "plugin hook receives parsed command and parameters after UserCmd misses");
    Check(host.ScriptGlobals is not null, "plugin-consumed command does not clear input globals");

    host.Reset();
    host.BuiltInName = "\u00C9cho";
    host.BuiltInResult = true;
    HandleCommands.ProcessUserLineMsg(player, "@\u00E9cho x", host);
    CheckCalls(host, "pending", "set", "builtin", "user", "plugin", "denied");
    Check(host.DeniedNames.SequenceEqual(["\u00E9cho"]),
        "non-ASCII case variant does not match built-in and original spelling reaches denial");

    host.Reset();
    HandleCommands.ProcessUserLineMsg(player, "@", host);
    CheckCalls(host, "pending", "set", "builtin", "user", "plugin", "denied");
    Check(host.LastSetCommand is { Name: "", RawParameters: "" } &&
          host.DeniedNames.SequenceEqual([""]),
        "bare @ still traverses built-in, UserCmd, plugin, and denial stages");

    host.Reset();
    HandleCommands.ProcessUserLineMsg(player, "@   ", host);
    CheckCalls(host, "pending", "set", "builtin", "user", "plugin", "denied");
    Check(host.LastSetCommand is { Name: "   ", RawParameters: "" } &&
          host.LastSetCommand.Parameters.All(static value => value.Length == 0) &&
          host.DeniedNames.SequenceEqual(["   "]),
        "all-separator command name follows the GetValidStr3 quirk through routing");
}

static void CheckGmRedMessageContext()
{
    object player = new();
    var host = new ContextRecordingHost();
    host.Reset();
    host.GmRedMarker = '!';
    host.GmPermission = 6;
    host.GmMaxLength = 100;
    host.GmAllowBroadcast = true;

    const string redInput = "@!  Visible text";
    HandleCommands.ProcessUserLineMsg(player, redInput, host);
    CheckCalls(host, "pending", "set", "builtin");
    Check(host.GmBroadcasts.SequenceEqual(["  Visible text"]),
        "GM red branch sends sData after stripping only @ and its marker");
    Check(host.BuiltInCommands[0].OriginalInput == redInput &&
          host.BuiltInCommands[0].RawParameters == " Visible text",
        "OriginalInput retains the delimiter removed from RawParameters");
    Check(host.BuiltInCommands[0].Parameters.SequenceEqual(
            ["Visible", "text", "", "", "", "", ""]),
        "GM red line is tokenized normally before the host branch exits");

    host.Reset();
    host.GmRedMarker = '?';
    host.GmPermission = 6;
    host.GmMaxLength = 100;
    host.GmAllowBroadcast = true;
    HandleCommands.ProcessUserLineMsg(player, "@? hi", host);
    CheckCalls(host, "pending", "set", "builtin");
    Check(host.GmBroadcasts.SequenceEqual([" hi"]), "GM red marker is configurable from OriginalInput");

    host.Reset();
    host.GmRedMarker = '!';
    host.GmPermission = 6;
    host.GmMaxLength = 5;
    host.GmAllowBroadcast = true;
    HandleCommands.ProcessUserLineMsg(player, "@!  Secret tail", host);
    Check(host.GmBroadcasts.SequenceEqual(["  Sec"]),
        "GM red broadcast truncates the stripped sData using configured maximum length");

    host.Reset();
    host.GmRedMarker = '!';
    host.GmPermission = 6;
    host.GmMaxLength = 100;
    host.GmAllowBroadcast = false;
    HandleCommands.ProcessUserLineMsg(player, "@!  throttled", host);
    CheckCalls(host, "pending", "set", "builtin");
    Check(host.GmBroadcasts.Count == 0,
        "recognized GM red branch exits even while throttled and sends nothing");

    host.Reset();
    host.GmRedMarker = '!';
    host.GmPermission = 5;
    host.GmMaxLength = 100;
    host.GmAllowBroadcast = true;
    HandleCommands.ProcessUserLineMsg(player, "@!  low permission", host);
    CheckCalls(host, "pending", "set", "builtin", "user", "plugin", "denied");
    Check(host.GmBroadcasts.Count == 0 && host.DeniedNames.SequenceEqual(["!"]),
        "permission below the GM red threshold falls through to normal command routing");

    host.Reset();
    host.GmRedMarker = '!';
    host.GmPermission = 6;
    host.GmMaxLength = 100;
    host.GmAllowBroadcast = true;
    HandleCommands.ProcessUserLineMsg(player, "@,!", host);
    CheckCalls(host, "pending", "set", "builtin", "user", "plugin", "denied");
    Check(host.BuiltInCommands[0].Name == "!" && host.BuiltInCommands[0].OriginalInput == "@,!" &&
          host.GmBroadcasts.Count == 0 && host.DeniedNames.SequenceEqual(["!"]),
        "GM red detection inspects raw sData[2], not the tokenized command name");

    host.Reset();
    host.GmRedMarker = '!';
    host.GmPermission = 6;
    host.GmMaxLength = 100;
    host.GmAllowBroadcast = true;
    HandleCommands.ProcessUserLineMsg(player, "@!", host);
    CheckCalls(host, "pending", "set", "builtin", "user", "plugin", "denied");
    Check(host.GmBroadcasts.Count == 0,
        "GM red branch requires Length(sData) > 2");

    host.Reset();
    host.GmRedMarker = '!';
    host.GmPermission = 6;
    host.GmMaxLength = 5;
    host.GmAllowBroadcast = true;
    host.GmThrowOnBroadcast = true;
    const string throwingRedInput = "@!  Secret tail";
    HandleCommands.ProcessUserLineMsg(player, throwingRedInput, host);
    CheckCalls(host, "pending", "set", "builtin", "log");
    Check(host.ExceptionLogs.Count == 1 &&
          host.ExceptionLogs[0].Input == "  Sec" &&
          host.ExceptionLogs[0].Exception.Message == "gm-broadcast",
        "exception context reports the stripped/truncated local sData to LogCommandException");
    Check(host.ContextRequests.SequenceEqual([throwingRedInput]),
        "exception context receives original input for host-side buffer reconstruction");

    var plainHost = new RecordingHost();
    plainHost.Reset();
    plainHost.GmRedMarker = '!';
    plainHost.GmPermission = 6;
    plainHost.GmMaxLength = 5;
    plainHost.GmAllowBroadcast = true;
    plainHost.GmThrowOnBroadcast = true;
    HandleCommands.ProcessUserLineMsg(player, throwingRedInput, plainHost);
    CheckCalls(plainHost, "pending", "set", "builtin", "log");
    Check(plainHost.ExceptionLogs[0].Input == throwingRedInput,
        "hosts without IHandleCommandsExceptionContext retain the original-input fallback");
}

static void CheckExceptionContainment()
{
    object player = new();

    static void VerifyStage(
        HostStage stage,
        string input,
        bool userResult,
        string[] expectedCalls)
    {
        var host = new ContextRecordingHost();
        host.Reset();
        host.ThrowAt = stage;
        host.UserResult = userResult;

        HandleCommands.ProcessUserLineMsg(new object(), input, host);
        CheckCalls(host, Append("log", expectedCalls));
        Check(host.ExceptionLogs.Count == 1 &&
              host.ExceptionLogs[0].Input == input &&
              host.ExceptionLogs[0].Exception.Message == "boom:" + stage,
            stage + " exception is logged with original input and swallowed");
        Check(host.ContextRequests.SequenceEqual([input]),
            stage + " exception asks the optional context hook and falls back to original");
    }

    VerifyStage(HostStage.Pending, "password", false, ["pending"]);
    VerifyStage(HostStage.Say, "hello", false, ["pending", "say"]);
    VerifyStage(HostStage.Set, "@cmd", false, ["pending", "set"]);
    VerifyStage(HostStage.BuiltIn, "@cmd", false, ["pending", "set", "builtin"]);
    VerifyStage(HostStage.User, "@cmd", false, ["pending", "set", "builtin", "user"]);
    VerifyStage(HostStage.Clear, "@cmd", true, ["pending", "set", "builtin", "user", "clear"]);
    VerifyStage(HostStage.Plugin, "@cmd", false, ["pending", "set", "builtin", "user", "plugin"]);
    VerifyStage(HostStage.Denied, "@cmd", false,
        ["pending", "set", "builtin", "user", "plugin", "denied"]);

    var stateHost = new ContextRecordingHost();
    stateHost.Reset();
    stateHost.ThrowAt = HostStage.BuiltIn;
    HandleCommands.ProcessUserLineMsg(player, "@Crash 1 2", stateHost);
    Check(stateHost.ScriptGlobals is not null &&
          stateHost.ScriptGlobals.SequenceEqual(["Crash", "1", "2", "", "", "", ""]),
        "exception after global assignment leaves globals set, as Delphi does");
    Check(!stateHost.Calls.Contains("clear"), "exception during built-in dispatch does not clear globals");

    var fallbackHost = new RecordingHost();
    fallbackHost.Reset();
    fallbackHost.ThrowAt = HostStage.BuiltIn;
    HandleCommands.ProcessUserLineMsg(player, "@Crash now", fallbackHost);
    Check(fallbackHost.ExceptionLogs[0].Input == "@Crash now",
        "plain host exception logging falls back to original input");

    var loggerHost = new ContextRecordingHost();
    loggerHost.Reset();
    loggerHost.ThrowAt = HostStage.Denied;
    loggerHost.ThrowOnLog = true;
    bool loggerThrew = false;
    try
    {
        HandleCommands.ProcessUserLineMsg(player, "@cmd", loggerHost);
    }
    catch (InvalidOperationException exception)
    {
        loggerThrew = exception.Message == "boom:Logger";
    }
    Check(loggerThrew, "an exception from LogCommandException is outside the Delphi try/except and propagates");

    var contextHost = new ContextRecordingHost();
    contextHost.Reset();
    contextHost.ThrowAt = HostStage.Denied;
    contextHost.ThrowOnContext = true;
    bool contextThrew = false;
    try
    {
        HandleCommands.ProcessUserLineMsg(player, "@cmd", contextHost);
    }
    catch (InvalidOperationException exception)
    {
        contextThrew = exception.Message == "context-boom";
    }
    Check(contextThrew, "an exception from the catch-block context hook propagates");
}

static void CheckHostBoundaryPayloads()
{
    object player = new();
    var host = new ContextRecordingHost();

    string[] integerTokens =
    [
        "2147483647",
        "-2147483648",
        "2147483648",
        "-2147483649",
        "4294967295",
        "$FFFFFFFF",
        "999999999999999999999999"
    ];
    string integerInput = "@Apply " + string.Join(' ', integerTokens) + " tail";
    host.Reset();
    host.BuiltInResult = true;
    HandleCommands.ProcessUserLineMsg(player, integerInput, host);
    ParsedUserCommand integerCommand = host.LastSetCommand
        ?? throw new InvalidOperationException("FAILED: integer payload was not parsed");
    Check(integerCommand.Parameters.SequenceEqual(integerTokens),
        "integer-looking tokens reach the host as unmodified strings without trimming or narrowing");
    Check(integerCommand.Parameter7 == integerTokens[6],
        "Parameter7 preserves values outside Int32 and Int64 ranges");
    Check(integerCommand.ScriptInputParameters.SequenceEqual(
            ["Apply", integerTokens[0], integerTokens[1], integerTokens[2],
             integerTokens[3], integerTokens[4], integerTokens[5]]),
        "six script parameters preserve raw numeric spelling while excluding Parameter7");
    Check(integerCommand.RawParameters == string.Join(' ', integerTokens) + " tail" &&
          integerCommand.OriginalInput == integerInput,
        "raw and original numeric text stay intact for host-owned StrToIntDef/StrToInt64Def calls");

    host.Reset();
    host.BuiltInName = "SendTopChatBoardMsg";
    host.BuiltInResult = true;
    const string topChatInput = "@SendTopChatBoardMsg   hello  world:tail";
    HandleCommands.ProcessUserLineMsg(player, topChatInput, host);
    ParsedUserCommand topChat = host.BuiltInCommands[0];
    Check(topChat.Name == "SendTopChatBoardMsg" &&
          topChat.RawParameters == "  hello  world:tail" &&
          topChat.Parameters.SequenceEqual(["hello", "world", "tail", "", "", "", ""]),
        "top-chat raw tail retains embedded spaces and the first delimiter after the name");
    Check(topChat.OriginalInput == topChatInput,
        "top-chat original input remains available independently of tokenization");

    host.Reset();
    host.PluginResult = true;
    const string nulInput = "@cmd\0x a\0b c";
    HandleCommands.ProcessUserLineMsg(player, nulInput, host);
    CheckCalls(host, "pending", "set", "builtin", "user", "plugin");
    ParsedUserCommand nulCommand = host.PluginCommands[0];
    Check(nulCommand.Name == "cmd\0x" &&
          nulCommand.Parameter1 == "a\0b" &&
          nulCommand.Parameter2 == "c" &&
          nulCommand.OriginalInput == nulInput,
        "plugin seam receives managed strings with embedded NUL intact");

    host.Reset();
    const string deniedNulInput = "@B\0ad arg";
    HandleCommands.ProcessUserLineMsg(player, deniedNulInput, host);
    Check(host.DeniedNames.SequenceEqual(["B\0ad"]),
        "permission-denied seam receives original command text including embedded NUL");

    bool processNullRejected = false;
    try { HandleCommands.ProcessUserLineMsg(null!, "hello", host); }
    catch (ArgumentNullException) { processNullRejected = true; }
    Check(processNullRejected, ".NET process guard rejects a null player before the try/except boundary");

    bool hostNullRejected = false;
    try { HandleCommands.ProcessUserLineMsg(player, "hello", null!); }
    catch (ArgumentNullException) { hostNullRejected = true; }
    Check(hostNullRejected, ".NET process guard rejects a null host before the try/except boundary");
}

sealed record ParsedFields(string Name, string[] Parameters, string RawParameters);

sealed record ExceptionLog(string Input, Exception Exception);

enum HostStage
{
    None,
    Pending,
    Say,
    Set,
    BuiltIn,
    User,
    Clear,
    Plugin,
    Denied,
    Logger
}

class RecordingHost : IHandleCommandsHost
{
    public List<string> Calls { get; } = [];
    public List<string> PendingInputs { get; } = [];
    public List<string> SayMessages { get; } = [];
    public List<ParsedUserCommand> BuiltInCommands { get; } = [];
    public List<string> UserCommandNames { get; } = [];
    public List<ParsedUserCommand> PluginCommands { get; } = [];
    public List<string> DeniedNames { get; } = [];
    public List<ExceptionLog> ExceptionLogs { get; } = [];
    public List<string> GmBroadcasts { get; } = [];

    public bool PendingResult { get; set; }
    public bool BuiltInResult { get; set; }
    public string? BuiltInName { get; set; }
    public bool UserResult { get; set; }
    public string? UserAliasName { get; set; }
    public bool PluginResult { get; set; }
    public HostStage ThrowAt { get; set; }

    public char? GmRedMarker { get; set; }
    public int GmPermission { get; set; }
    public int GmMaxLength { get; set; }
    public bool GmAllowBroadcast { get; set; }
    public bool GmThrowOnBroadcast { get; set; }
    public bool ThrowOnLog { get; set; }
    public string? EffectiveExceptionInput { get; set; }

    public ParsedUserCommand? LastSetCommand { get; private set; }
    public IReadOnlyList<string>? ScriptGlobals { get; private set; }
    public string? RawGlobals { get; private set; }

    public virtual void Reset()
    {
        Calls.Clear();
        PendingInputs.Clear();
        SayMessages.Clear();
        BuiltInCommands.Clear();
        UserCommandNames.Clear();
        PluginCommands.Clear();
        DeniedNames.Clear();
        ExceptionLogs.Clear();
        GmBroadcasts.Clear();
        PendingResult = false;
        BuiltInResult = false;
        BuiltInName = null;
        UserResult = false;
        UserAliasName = null;
        PluginResult = false;
        ThrowAt = HostStage.None;
        GmRedMarker = null;
        GmPermission = 0;
        GmMaxLength = 0;
        GmAllowBroadcast = false;
        GmThrowOnBroadcast = false;
        ThrowOnLog = false;
        EffectiveExceptionInput = null;
        LastSetCommand = null;
        ScriptGlobals = null;
        RawGlobals = null;
    }

    public bool TryHandlePendingPassword(object playObject, string input)
    {
        Calls.Add("pending");
        PendingInputs.Add(input);
        EffectiveExceptionInput = null;
        MaybeThrow(HostStage.Pending);
        return PendingResult;
    }

    public void ProcessSay(object playObject, string message)
    {
        Calls.Add("say");
        SayMessages.Add(message);
        EffectiveExceptionInput = null;
        MaybeThrow(HostStage.Say);
    }

    public void SetInputParameters(ParsedUserCommand command)
    {
        Calls.Add("set");
        LastSetCommand = command;
        ScriptGlobals = command.ScriptInputParameters;
        RawGlobals = command.RawParameters;
        EffectiveExceptionInput = null;
        MaybeThrow(HostStage.Set);
    }

    public void ClearInputParameters()
    {
        Calls.Add("clear");
        ScriptGlobals = null;
        RawGlobals = null;
        MaybeThrow(HostStage.Clear);
    }

    public bool DispatchBuiltIn(object playObject, ParsedUserCommand command)
    {
        Calls.Add("builtin");
        BuiltInCommands.Add(command);
        EffectiveExceptionInput = command.OriginalInput;

        if (TryHandleGmRedMessage(command)) return true;

        MaybeThrow(HostStage.BuiltIn);
        bool nameMatched = BuiltInName is null ||
                           HandleCommands.CommandNamesEqual(command.Name, BuiltInName);
        return BuiltInResult && nameMatched;
    }

    public bool TryRunUserCommand(object playObject, string commandName)
    {
        Calls.Add("user");
        UserCommandNames.Add(commandName);
        MaybeThrow(HostStage.User);
        bool nameMatched = UserAliasName is null ||
                           HandleCommands.CommandNamesEqual(commandName, UserAliasName);
        return UserResult && nameMatched;
    }

    public bool HookPluginCommand(object playObject, ParsedUserCommand command)
    {
        Calls.Add("plugin");
        PluginCommands.Add(command);
        MaybeThrow(HostStage.Plugin);
        return PluginResult;
    }

    public void ShowPermissionDenied(object playObject, string commandName)
    {
        Calls.Add("denied");
        DeniedNames.Add(commandName);
        MaybeThrow(HostStage.Denied);
    }

    public void LogCommandException(string input, Exception exception)
    {
        Calls.Add("log");
        ExceptionLogs.Add(new ExceptionLog(input, exception));
        if (ThrowOnLog || ThrowAt == HostStage.Logger)
            throw new InvalidOperationException("boom:Logger");
    }

    private bool TryHandleGmRedMessage(ParsedUserCommand command)
    {
        if (GmRedMarker is null ||
            GmPermission < 6 ||
            command.OriginalInput.Length <= 2 ||
            command.OriginalInput[1] != GmRedMarker.Value)
        {
            return false;
        }

        if (!GmAllowBroadcast) return true;
        string payload = command.OriginalInput[2..];
        if (payload.Length > GmMaxLength) payload = payload[..GmMaxLength];
        EffectiveExceptionInput = payload;
        GmBroadcasts.Add(payload);
        if (GmThrowOnBroadcast) throw new InvalidOperationException("gm-broadcast");
        return true;
    }

    private void MaybeThrow(HostStage stage)
    {
        if (ThrowAt == stage)
            throw new InvalidOperationException("boom:" + stage);
    }
}

sealed class ContextRecordingHost : RecordingHost, IHandleCommandsExceptionContext
{
    public List<string> ContextRequests { get; } = [];
    public bool ThrowOnContext { get; set; }

    public override void Reset()
    {
        base.Reset();
        ContextRequests.Clear();
        ThrowOnContext = false;
    }

    public string GetCommandExceptionInput(object playObject, string originalInput, Exception exception)
    {
        ContextRequests.Add(originalInput);
        if (ThrowOnContext) throw new InvalidOperationException("context-boom");
        return EffectiveExceptionInput ?? originalInput;
    }
}
