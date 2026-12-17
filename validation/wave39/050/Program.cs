using System.Globalization;
using System.Reflection;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

string root = Path.Combine(Path.GetTempPath(), "GameOfGeeM2-Wave39-050-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    CheckSourceAnchors();
    CheckCommandParser();
    CheckIntegerParsing();
    CheckLoading(root);
    CheckLookupAndMutation(root);
    CheckCaseAndCulture(root);
    CheckRuntimeDispatch(root);
    CheckHandleCommands();
    CheckSaving(root);
}
finally
{
    if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
}

Console.WriteLine("Wave 39/050 UserCmds parity checks passed (fake host/runtime).");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static TException Throws<TException>(Action action, string message) where TException : Exception
{
    try
    {
        action();
    }
    catch (TException error)
    {
        return error;
    }
    catch (Exception error)
    {
        throw new InvalidOperationException(
            $"FAILED: {message}; expected {typeof(TException).Name}, got {error.GetType().Name}: {error.Message}", error);
    }

    throw new InvalidOperationException($"FAILED: {message}; expected {typeof(TException).Name}, no exception was thrown.");
}

static string ReadSource(string fileName)
{
    string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Sources", fileName));
    return text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
}

static int CountOccurrences(string text, string value)
{
    int count = 0;
    int position = 0;
    while ((position = text.IndexOf(value, position, StringComparison.Ordinal)) >= 0)
    {
        count++;
        position += value.Length;
    }
    return count;
}

static string NewDirectory(string root, string name)
{
    string path = Path.Combine(root, name);
    Directory.CreateDirectory(path);
    return path;
}

static byte[] JoinBytes(params byte[][] parts)
{
    int length = 0;
    foreach (byte[] part in parts) length += part.Length;
    var result = new byte[length];
    int offset = 0;
    foreach (byte[] part in parts)
    {
        Buffer.BlockCopy(part, 0, result, offset, part.Length);
        offset += part.Length;
    }
    return result;
}

static void CheckBytes(byte[] actual, byte[] expected, string message)
{
    Check(actual.SequenceEqual(expected),
        $"{message}; expected {Convert.ToHexString(expected)}, got {Convert.ToHexString(actual)}");
}

static void CheckSourceAnchors()
{
    string user = ReadSource("UserCmds.pas");
    string handle = ReadSource("HandleCommands.pas");
    string hutil = ReadSource("HUtil32.pas");

    Check(user.Contains("FRecordCount := 0;\n  FCmdList.Clear;", StringComparison.Ordinal) &&
          user.Contains("sFileName := g_Config.sEnvirDir + 'UserCmd.txt';", StringComparison.Ordinal) &&
          user.Contains("LoadList.LoadFromFile(sFileName);", StringComparison.Ordinal),
        "Delphi clears record count and entries before conditionally loading UserCmd.txt into a temporary list");
    Check(user.Contains("sLineText := GetValidStr3(sLineText, sCmdName, [' ', #9]);", StringComparison.Ordinal) &&
          user.Contains("sLineText := GetValidStr3(sLineText, sIndex, [' ', #9]);", StringComparison.Ordinal) &&
          user.Contains("nIndex := StrToIntDef(sIndex, -1);", StringComparison.Ordinal) &&
          user.Contains("if (sCmdName <> '') and (nIndex >= 0) then", StringComparison.Ordinal),
        "Delphi parses two space/tab fields, uses StrToIntDef(..., -1), and rejects empty names or negative indexes");
    Check(CountOccurrences(user, "CompareText(sCmd, FCmdList.Strings[I]) = 0") == 3,
        "Delete, Get, and Find all use SysUtils.CompareText rather than locale-sensitive loading");
    Check(!user.Contains("Permission", StringComparison.OrdinalIgnoreCase) &&
          !user.Contains("Admin", StringComparison.OrdinalIgnoreCase),
        "TUserCmds.pas contains no administrator or permission check");
    Check(CountOccurrences(user,
              "if (Index >= 0) and (g_FunctionNPC <> nil) then\n  begin\n" +
              "    PlayObject.m_nScriptGotoCount := 0;\n" +
              "    g_FunctionNPC.GotoLable(PlayObject, '@UserCmd' + IntToStr(Index), False);") == 2 &&
          user.Contains("g_FunctionNPC.GotoLable(PlayObject, '@UserCmd' + IntToStr(Index), False);\n    Result := True;",
              StringComparison.Ordinal),
        "Both GotoLable overloads guard negative indexes and nil NPC, reset before GotoLable, and only then return true");

    int saveStart = user.IndexOf("procedure TUserCmds.SaveToFile;", StringComparison.Ordinal);
    int saveEnd = user.IndexOf("function TUserCmds.Add(", saveStart, StringComparison.Ordinal);
    Check(saveStart >= 0 && saveEnd > saveStart, "Delphi SaveToFile source range exists");
    string saveSource = user[saveStart..saveEnd];
    Check(saveSource.Contains("SaveList := TStringList.Create;", StringComparison.Ordinal) &&
          saveSource.Contains("FCmdList.Strings[I] + #9 + IntToStr(Integer(FCmdList.Objects[I]))", StringComparison.Ordinal) &&
          saveSource.Contains("SaveList.SaveToFile(sFileName);", StringComparison.Ordinal),
        "Delphi saves through a fresh TStringList with tab-delimited ASCII integer formatting");

    int processStart = handle.IndexOf("procedure ProcessUserLineMsg(", StringComparison.Ordinal);
    Check(processStart >= 0, "HandleCommands.pas ProcessUserLineMsg exists");
    string process = handle[processStart..];
    int empty = process.IndexOf("if sData = '' then", StringComparison.Ordinal);
    int pending = process.IndexOf("if m_boSetStoragePwd then", StringComparison.Ordinal);
    int atCheck = process.IndexOf("if sData[1] <> '@' then", StringComparison.Ordinal);
    int parseCommand = process.IndexOf("SC := GetValidStr3(SC, sCmd, [' ', ':', ',', #9]);", StringComparison.Ordinal);
    int rawTail = process.IndexOf("sTemp := SC;", StringComparison.Ordinal);
    int setInputs = process.IndexOf("g_sInputParam0 := sCmd;", StringComparison.Ordinal);
    Check(empty >= 0 && pending > empty && atCheck > pending && parseCommand > atCheck &&
          rawTail > parseCommand && setInputs > rawTail,
        "Delphi checks empty input, pending passwords, chat, and @ parsing before publishing input parameters");
    Check(CountOccurrences(process, "GetValidStr3(SC, sParam") == 7,
        "Delphi parses exactly seven command parameters with HUtil32.GetValidStr3");
    Check(process.Contains("if PlayObject.m_btPermission < Cmd.nPermissionMin then", StringComparison.Ordinal) &&
          process.Contains("if m_btPermission > 4 then", StringComparison.Ordinal) &&
          process.Contains("g_sGameCommandPermissionTooLow", StringComparison.Ordinal),
        "Built-in commands perform permission checks in HandleCommands.pas");

    string outsidePermission =
        "        end;\n      end;\n\n" +
        "      if (g_UserCmds <> nil) and g_UserCmds.GotoLable(PlayObject, sCmd) then\n" +
        "      begin\n        g_sInputParam0 := '';";
    Check(process.Contains(outsidePermission, StringComparison.Ordinal),
        "UserCmd alias fallback sits after the final permission-gated built-in block closes");
    int userCall = process.IndexOf("if (g_UserCmds <> nil) and g_UserCmds.GotoLable(PlayObject, sCmd) then",
        StringComparison.Ordinal);
    int pluginCall = process.IndexOf("if g_PluginManager <> nil then", userCall, StringComparison.Ordinal);
    int deniedCall = process.IndexOf("PlayObject.SysMsg('@' + sCmd + g_sGameCommandPermissionTooLow",
        pluginCall, StringComparison.Ordinal);
    int exceptCall = process.IndexOf("except\n    on E: Exception do", deniedCall, StringComparison.Ordinal);
    Check(userCall >= 0 && pluginCall > userCall && deniedCall > pluginCall && exceptCall > deniedCall,
        "Delphi dispatches built-ins, then UserCmds, then plugins, then reports permission denied inside the try block");
    string userToPlugin = process[userCall..pluginCall];
    Check(!userToPlugin.Contains("m_btPermission", StringComparison.Ordinal) &&
          !userToPlugin.Contains("m_boAdminMode", StringComparison.Ordinal),
        "The UserCmd fallback is not wrapped in an administrator or permission gate");
    Check(userToPlugin.Contains("g_sInputParam0 := '';", StringComparison.Ordinal) &&
          userToPlugin.Contains("g_sInputParam6 := '';", StringComparison.Ordinal) &&
          userToPlugin.Contains("g_sInputParams := '';", StringComparison.Ordinal) &&
          userToPlugin.Contains("Exit;", StringComparison.Ordinal),
        "Successful UserCmd dispatch clears every stored input parameter and exits");
    string handler = process[exceptCall..];
    Check(handler.Contains("MainOutMessage(Format(sExceptionMsg, [sData]));", StringComparison.Ordinal) &&
          handler.Contains("MainOutMessage(E.Message);", StringComparison.Ordinal),
        "Delphi catches command exceptions, logs the current sData and exception message, and swallows them");

    Check(hutil.Contains("Dest := Str;\n  Result := '';", StringComparison.Ordinal) &&
          hutil.Contains("Dest := Copy(Str, StartIndex, I - StartIndex);", StringComparison.Ordinal) &&
          hutil.Contains("Result := Copy(Str, I + 1, Len - I);", StringComparison.Ordinal) &&
          hutil.Contains("if StartIndex > 1 then\n  begin\n    Dest := Copy(Str, StartIndex, Len - StartIndex + 1);",
              StringComparison.Ordinal),
        "HUtil32.GetValidStr3 keeps an all-separator Dest, drops leading separators, and splits on the first separator");
}

static void CheckParsedCommand(string input, string expectedName, string[] expectedParameters, string expectedRaw)
{
    ParsedUserCommand parsed = HandleCommands.ParseCommand(input);
    Check(parsed.OriginalInput == input, $"OriginalInput is preserved for {input}");
    Check(parsed.Name == expectedName,
        $"Parsed name for {input}: expected [{expectedName}], got [{parsed.Name}]");
    Check(parsed.RawParameters == expectedRaw,
        $"RawParameters for {input}: expected [{expectedRaw}], got [{parsed.RawParameters}]");
    Check(parsed.Parameters.Count == 7 && parsed.Parameters.SequenceEqual(expectedParameters),
        $"Parsed parameters for {input}: expected [{string.Join("|", expectedParameters)}], " +
        $"got [{string.Join("|", parsed.Parameters)}]");
}

static void CheckCommandParser()
{
    string[] noParameters = ["", "", "", "", "", "", ""];
    CheckParsedCommand("@cmd:a,b\tc d", "cmd", ["a", "b", "c", "d", "", "", ""], "a,b\tc d");
    CheckParsedCommand("@   :,cmd", "cmd", noParameters, "");
    CheckParsedCommand("@", "", noParameters, "");
    CheckParsedCommand("@ \t:,", " \t:,", noParameters, "");
    CheckParsedCommand("@cmd   ", "cmd", ["  ", "", "", "", "", "", ""], "  ");
    CheckParsedCommand("@cmd 1   ", "cmd", ["1", "  ", "", "", "", "", ""], "1   ");
    CheckParsedCommand("@\vcmd\f:p\0q", "\vcmd\f", ["p\0q", "", "", "", "", "", ""], "p\0q");
    CheckParsedCommand("@he\0lp\0:p\0q", "he\0lp\0", ["p\0q", "", "", "", "", "", ""], "p\0q");
    CheckParsedCommand("@c 1 2 3 4 5 6 7 8", "c", ["1", "2", "3", "4", "5", "6", "7"], "1 2 3 4 5 6 7 8");

    Check(HandleCommands.CommandNamesEqual("Help", "HELP"), "CommandNamesEqual folds ASCII");
    Check(HandleCommands.CommandNamesEqual("he\0LP", "HE\0lp"), "CommandNamesEqual compares embedded NUL as data");
    Check(!HandleCommands.CommandNamesEqual("he\0lp", "help"), "embedded NUL affects command length");
    Check(!HandleCommands.CommandNamesEqual("a", "a\0"), "NUL suffix does not pad command names");
    Check(!HandleCommands.CommandNamesEqual("\u00C9", "\u00E9"), "non-ASCII command letters are not case-folded");
    Check(!HandleCommands.CommandNamesEqual("\u0131", "I"), "dotless i is not folded to ASCII I");
    Check(!HandleCommands.CommandNamesEqual("\u00DF", "SS"), "sharp-s is not expanded");

    CultureInfo previous = CultureInfo.CurrentCulture;
    try
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        Check(HandleCommands.CommandNamesEqual("I", "i"),
            "ASCII I/i matching is invariant under Turkish culture");
        Check(!HandleCommands.CommandNamesEqual("\u0130", "i") &&
              !HandleCommands.CommandNamesEqual("\u0131", "I"),
            "Turkish dotted and dotless letters stay distinct from ASCII I/i");
    }
    finally
    {
        CultureInfo.CurrentCulture = previous;
    }

    Throws<ArgumentNullException>(() => HandleCommands.ParseCommand(null!), "ParseCommand rejects null");
    Throws<ArgumentException>(() => HandleCommands.ParseCommand("cmd"), "ParseCommand requires leading @");
    Throws<ArgumentNullException>(() => HandleCommands.CommandNamesEqual(null!, "x"),
        "CommandNamesEqual rejects null on the left");
    Throws<ArgumentNullException>(() => HandleCommands.CommandNamesEqual("x", null!),
        "CommandNamesEqual rejects null on the right");
}

static int InvokeParseInteger(MethodInfo method, string input, int fallback) =>
    method.Invoke(null, new object?[] { input, fallback }) is int value
        ? value
        : throw new InvalidOperationException("ParseStrToIntDef did not return Int32.");

static void CheckIntegerParsing()
{
    MethodInfo method = typeof(TUserCmds).GetMethod("ParseStrToIntDef",
        BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("TUserCmds.ParseStrToIntDef was not found.");
    ParameterInfo[] parameters = method.GetParameters();
    Check(method.ReturnType == typeof(int) && parameters.Length == 2 &&
          parameters[0].ParameterType == typeof(string) && parameters[1].ParameterType == typeof(int),
        "ParseStrToIntDef has the candidate (string, int) -> int shape");

    (string Input, int Expected)[] valid =
    [
        ("0", 0),
        ("42", 42),
        ("  +42", 42),
        ("  -42", -42),
        ("2147483647", int.MaxValue),
        ("-2147483648", int.MinValue),
        ("+2147483647", int.MaxValue),
        ("00000000000000000042", 42),
        ("$0", 0),
        ("$2A", 42),
        ("$2a", 42),
        ("0x2A", 42),
        ("0X2a", 42),
        ("x2A", 42),
        ("X2a", 42),
        ("+$10", 16),
        ("-0X10", -16),
        ("+X10", 16),
        ("  -x10", -16),
        ("$7FFFFFFF", int.MaxValue),
        ("$80000000", int.MinValue),
        ("$FFFFFFFF", -1),
        ("0xFFFFFFFF", -1),
        ("-$FFFFFFFF", 1),
        ("+$80000000", int.MinValue),
        ("-$80000000", int.MinValue),
        ("$0000000000000001", 1),
        ("$0000000080000000", int.MinValue),
        ("$00000000FFFFFFFF", -1),
        ("10\0ignored", 10),
        ("-42\0ignored", -42),
        ("+42\0", 42),
        ("$2A\0ignored", 42),
        ("0\0x", 0),
        ("-0", 0),
        ("-0\0x", 0),
        ("$0\0x", 0)
    ];
    foreach ((string input, int expected) in valid)
    {
        int actual = InvokeParseInteger(method, input, -7);
        Check(actual == expected,
            $"StrToIntDef({input.Replace("\0", "\\0", StringComparison.Ordinal)}) expected {expected}, got {actual}");
    }

    string[] invalid =
    [
        "",
        " ",
        "   ",
        "42 ",
        "42\t",
        "\t42",
        "\v42",
        "\f42",
        "\u00A042",
        "\u200342",
        "2147483648",
        "-2147483649",
        "9999999999",
        "9999999999\0",
        "2147483648\0",
        "-2147483649\0",
        "$100000000",
        "0x100000000",
        "$800000000",
        "-$100000000",
        "$FFFFFFFFF",
        "$0000000100000000",
        "0x1FFFFFFFF",
        "0x",
        "0X",
        "x",
        "X",
        "$",
        "+",
        "-",
        "+-1",
        "++1",
        "--1",
        "0$2A",
        "0x1G",
        "0x 1",
        "$\0",
        "0x\0",
        "$G",
        "xG",
        "1_0",
        "1.0",
        "1 2",
        "1e2",
        "\0",
        "\0" + "42",
        " \0",
        " \0" + "42",
        "\u00A042",
        "\u0664\u0662",
        "+\0",
        "-\0",
        "$80000000 "
    ];
    foreach (string input in invalid)
    {
        int actual = InvokeParseInteger(method, input, -7);
        Check(actual == -7,
            $"invalid StrToIntDef({input.Replace("\0", "\\0", StringComparison.Ordinal)}) expected fallback -7, got {actual}");
    }
    Check(InvokeParseInteger(method, "invalid", 12345) == 12345,
        "StrToIntDef returns the caller-supplied fallback");
}

static void CheckLoading(string root)
{
    (string Text, string Break)[] rows =
    [
        ("; full-line comment", "\r\n"),
        ("", "\n"),
        (" ", "\r"),
        ("\t\t", "\r\n"),
        ("  help   1", "\r\n"),
        ("status\t$2A", "\n"),
        ("hex0x\t0x2a", "\r"),
        ("barex\tX2a", "\r\n"),
        ("neg\t-0", "\r\n"),
        ("max\t2147483647", "\r\n"),
        ("min\t-2147483648", "\r\n"),
        ("subNegWrap\t-$FFFFFFFF", "\r\n"),
        ("nulAfter\t42\0ignored", "\r\n"),
        ("embedded\0name\t7", "\r\n"),
        ("leadingTabs\t\t  12", "\r\n"),
        ("trailingTab\t42\t", "\r\n"),
        ("help\t1 whatever", "\r\n"),
        ("nul\t4\0junk", "\r\n"),
        ("nulspace\t42\0", "\r\n"),
        ("  ;not-comment\t9", "\r\n"),
        ("\vcmd\t1", "\r\n"),
        ("nbcmd\u00A0\t5", "\r\n"),
        ("duplicate\t3", "\r\n"),
        ("duplicate\t4", "\r\n"),
        ("badDec\t2147483648", "\r\n"),
        ("wrapNeg\t$FFFFFFFF", "\r\n"),
        ("wrapMin\t$80000000", "\r\n"),
        ("prefixWrap\t-$80000000", "\r\n"),
        ("nulFirst\t\0" + "42", "\r\n"),
        ("trailingSpace\t42 ", "\r\n"),
        ("vt\t\v42", "\r\n"),
        ("nbsp\t\u00A042", "\r\n"),
        ("badprefix\t0x", "\r\n"),
        ("1extra\t1x", "\r\n"),
        ("nan\t2147483648\0", "\r\n"),
        ("last\t9", "")
    ];
    var text = new StringBuilder();
    foreach ((string line, string lineBreak) in rows) text.Append(line).Append(lineBreak);
    string mainPath = Path.Combine(root, "main-usercmd.txt");
    File.WriteAllBytes(mainPath, JoinBytes(new UTF8Encoding(true).GetPreamble(),
        new UTF8Encoding(false).GetBytes(text.ToString())));

    var commands = new TUserCmds(root, legacyEncoding: Encoding.Latin1);
    commands.Add("stale", 99);
    commands.LoadFromFile(mainPath);
    (string Name, int Index)[] expected =
    [
        ("help", 1),
        ("status", 42),
        ("hex0x", 42),
        ("barex", 42),
        ("neg", 0),
        ("max", int.MaxValue),
        ("subNegWrap", 1),
        ("nulAfter", 42),
        ("embedded\0name", 7),
        ("leadingTabs", 12),
        ("trailingTab", 42),
        ("help", 1),
        ("nul", 4),
        ("nulspace", 42),
        (";not-comment", 9),
        ("\vcmd", 1),
        ("nbcmd\u00A0", 5),
        ("duplicate", 3),
        ("duplicate", 4),
        ("trailingSpace", 42),
        ("last", 9)
    ];
    Check(commands.Count == expected.Length && commands.RecordCount == expected.Length,
        "mixed CRLF/LF/CR loading resets stale rows and keeps only valid records");
    for (int index = 0; index < expected.Length; index++)
    {
        Check(commands.GetStrings(index) == expected[index].Name &&
              commands.GetObjects(index) == expected[index].Index,
            $"loaded row {index} expected {expected[index].Name}|{expected[index].Index}, " +
            $"got {commands.GetStrings(index)}|{commands.GetObjects(index)}");
    }
    Check(commands.Get("HELP") == 1 && commands.Get("embedded\0NAME") == 7 &&
          commands.Get("embedded") == -1 && commands.Get("subNegWrap") == 1 &&
          commands.Get("duplicate") == 3,
        "loaded lookup preserves ASCII folding, embedded NUL names, signed hex wrapping, and first match");
    Check(commands.Delete("DUPLICATE") && commands.Get("duplicate") == 4 &&
          commands.Count == expected.Length - 1 && commands.RecordCount == expected.Length - 1,
        "deleting the first duplicate preserves the second row and decrements both counts");

    string trailingPath = Path.Combine(root, "trailing-newline.txt");
    File.WriteAllBytes(trailingPath, Encoding.ASCII.GetBytes("a\t1\r\nb\t2\n"));
    var trailing = new TUserCmds(root, legacyEncoding: Encoding.ASCII);
    trailing.LoadFromFile(trailingPath);
    Check(trailing.Count == 2 && trailing.Get("a") == 1 && trailing.Get("b") == 2,
        "a trailing line break does not create an extra record");

    string emptyPath = Path.Combine(root, "empty.txt");
    File.WriteAllBytes(emptyPath, []);
    var empty = new TUserCmds(root, legacyEncoding: Encoding.ASCII);
    empty.Add("old", 1);
    empty.LoadFromFile(emptyPath);
    Check(empty.Count == 0 && empty.RecordCount == 0, "an empty file clears existing commands and record count");

    var missing = new TUserCmds(root, legacyEncoding: Encoding.ASCII);
    missing.Add("old", 1);
    missing.LoadFromFile(Path.Combine(root, "missing-" + Guid.NewGuid().ToString("N") + ".txt"));
    Check(missing.Count == 0 && missing.RecordCount == 0, "a missing file clears existing commands and record count");

    string invalidUtf8Path = Path.Combine(root, "invalid-utf8.txt");
    byte[] invalidUtf8 = [0xEF, 0xBB, 0xBF, .. Encoding.ASCII.GetBytes("help 1\r\n"), 0xFF];
    File.WriteAllBytes(invalidUtf8Path, invalidUtf8);
    var invalidUtf8Commands = new TUserCmds(root, legacyEncoding: Encoding.Latin1);
    invalidUtf8Commands.Add("old", 1);
    Throws<DecoderFallbackException>(() => invalidUtf8Commands.LoadFromFile(invalidUtf8Path),
        "strict UTF-8 BOM decoding rejects an invalid byte");
    Check(invalidUtf8Commands.Count == 0 && invalidUtf8Commands.RecordCount == 0,
        "an invalid UTF-8 file leaves the list empty even when a valid line precedes the bad byte");

    string bomlessPath = Path.Combine(root, "bomless-utf8.txt");
    File.WriteAllBytes(bomlessPath, Encoding.UTF8.GetBytes("\u00E9\t2\r\n"));
    var bomless = new TUserCmds(root, legacyEncoding: Encoding.Latin1);
    bomless.LoadFromFile(bomlessPath);
    Check(bomless.Count == 1 && bomless.Get("\u00C3\u00A9") == 2 && bomless.Get("\u00E9") == -1,
        "without a BOM the default encoding decodes bytes and does not sniff BOM-less UTF-8");

    string utf16LePath = Path.Combine(root, "utf16le.txt");
    File.WriteAllBytes(utf16LePath,
        JoinBytes(Encoding.Unicode.GetPreamble(), Encoding.Unicode.GetBytes("wide\t12")));
    var utf16Le = new TUserCmds(root, legacyEncoding: Encoding.Latin1);
    utf16Le.LoadFromFile(utf16LePath);
    Check(utf16Le.Count == 1 && utf16Le.Get("wide") == 12, "UTF-16LE BOM overrides the default encoding");

    string utf16BePath = Path.Combine(root, "utf16be.txt");
    File.WriteAllBytes(utf16BePath,
        JoinBytes(Encoding.BigEndianUnicode.GetPreamble(), Encoding.BigEndianUnicode.GetBytes("be\t13")));
    var utf16Be = new TUserCmds(root, legacyEncoding: Encoding.Latin1);
    utf16Be.LoadFromFile(utf16BePath);
    Check(utf16Be.Count == 1 && utf16Be.Get("be") == 13, "UTF-16BE BOM swaps code-unit bytes");

    string oddLePath = Path.Combine(root, "utf16le-odd.txt");
    File.WriteAllBytes(oddLePath,
        JoinBytes(Encoding.Unicode.GetPreamble(), Encoding.Unicode.GetBytes("odd\t7"), [0x41]));
    var oddLe = new TUserCmds(root, legacyEncoding: Encoding.Latin1);
    oddLe.LoadFromFile(oddLePath);
    Check(oddLe.Count == 1 && oddLe.Get("odd") == 7,
        "UTF-16LE ignores a trailing odd byte after complete code units");

    string oddBePath = Path.Combine(root, "utf16be-odd.txt");
    File.WriteAllBytes(oddBePath,
        JoinBytes(Encoding.BigEndianUnicode.GetPreamble(), Encoding.BigEndianUnicode.GetBytes("oddbe\t8"), [0x41]));
    var oddBe = new TUserCmds(root, legacyEncoding: Encoding.Latin1);
    oddBe.LoadFromFile(oddBePath);
    Check(oddBe.Count == 1 && oddBe.Get("oddbe") == 8,
        "UTF-16BE ignores a trailing odd byte after complete code units");

    (string Name, byte[] Bytes)[] oneBytePayloads =
    [
        ("le", [0xFF, 0xFE, 0x41]),
        ("be", [0xFE, 0xFF, 0x41])
    ];
    foreach ((string name, byte[] bytes) in oneBytePayloads)
    {
        string path = Path.Combine(root, "utf16-" + name + "-one-byte.txt");
        File.WriteAllBytes(path, bytes);
        var oneByte = new TUserCmds(root, legacyEncoding: Encoding.Latin1);
        oneByte.Add("old", 1);
        Throws<DecoderFallbackException>(() => oneByte.LoadFromFile(path),
            $"UTF-16 {name} with one payload byte raises a decoding error");
        Check(oneByte.Count == 0 && oneByte.RecordCount == 0,
            $"UTF-16 {name} decoding failure keeps the previously loaded list cleared");
    }

    string bomOnlyLePath = Path.Combine(root, "utf16le-bom-only.txt");
    File.WriteAllBytes(bomOnlyLePath, Encoding.Unicode.GetPreamble());
    var bomOnlyLe = new TUserCmds(root, legacyEncoding: Encoding.Latin1);
    bomOnlyLe.LoadFromFile(bomOnlyLePath);
    string bomOnlyBePath = Path.Combine(root, "utf16be-bom-only.txt");
    File.WriteAllBytes(bomOnlyBePath, Encoding.BigEndianUnicode.GetPreamble());
    var bomOnlyBe = new TUserCmds(root, legacyEncoding: Encoding.Latin1);
    bomOnlyBe.LoadFromFile(bomOnlyBePath);
    Check(bomOnlyLe.Count == 0 && bomOnlyBe.Count == 0, "BOM-only UTF-16 files load as an empty list");

    string unpairedPath = Path.Combine(root, "utf16-unpaired.txt");
    File.WriteAllBytes(unpairedPath, [0xFF, 0xFE, 0x00, 0xD8, 0x09, 0x00, 0x31, 0x00]);
    var unpaired = new TUserCmds(root, legacyEncoding: Encoding.Latin1);
    unpaired.LoadFromFile(unpairedPath);
    Check(unpaired.Count == 1 && unpaired.GetStrings(0) == "\uD800" && unpaired.GetObjects(0) == 1,
        "UTF-16 decoding copies raw code units without surrogate validation");

    var utf32LeEncoding = new UTF32Encoding(bigEndian: false, byteOrderMark: true, throwOnInvalidCharacters: true);
    string utf32LePath = Path.Combine(root, "utf32le.txt");
    File.WriteAllBytes(utf32LePath, JoinBytes(utf32LeEncoding.GetPreamble(),
        utf32LeEncoding.GetBytes("help\t7\r\n")));
    var utf32Le = new TUserCmds(root, legacyEncoding: Encoding.Latin1);
    utf32Le.LoadFromFile(utf32LePath);
    Check(utf32Le.Count == 0, "UTF-32LE BOM matches UTF-16LE first and is not decoded as UTF-32");

    var utf32BeEncoding = new UTF32Encoding(bigEndian: true, byteOrderMark: true, throwOnInvalidCharacters: true);
    string utf32BePath = Path.Combine(root, "utf32be.txt");
    File.WriteAllBytes(utf32BePath, JoinBytes(utf32BeEncoding.GetPreamble(),
        utf32BeEncoding.GetBytes("help\t7\r\n")));
    var utf32Be = new TUserCmds(root, legacyEncoding: Encoding.Latin1);
    utf32Be.LoadFromFile(utf32BePath);
    Check(utf32Be.Count == 0, "UTF-32BE BOM falls through to the default encoding");
}

static void CheckLookupAndMutation(string root)
{
    Throws<ArgumentNullException>(() => _ = new TUserCmds(null!),
        "TUserCmds constructor rejects a null environment directory");

    string directory = NewDirectory(root, "mutations");
    var runtime = new RecordingRuntime();
    var commands = new TUserCmds(directory, runtime, Encoding.ASCII);
    Check(commands.FilePath == Path.Combine(directory, "UserCmd.txt"), "FilePath combines the environment directory");
    Check(commands.Count == 0 && commands.RecordCount == 0 && commands.Get("missing") == -1 &&
          !commands.Find("missing") && !commands.Find(0) && !commands.Delete("missing") && !commands.Delete(0),
        "an empty list reports missing lookups and no mutation");

    Check(commands.Add(null, 8) && commands.Count == 1 && commands.RecordCount == 1 &&
          commands.Commands[0] == new UserCommand("", 8) &&
          commands.Get(null) == 8 && commands.Get("") == 8 && commands.Find(null) && commands.Find(""),
        "Add(null) stores an empty command name and finds it through empty or null queries");
    Check(commands.Add("", 9) && commands.Count == 2 && commands.RecordCount == 2 && commands.Get("") == 8,
        "Add accepts duplicate empty names and Get returns the first");
    Check(commands.Delete(null!) && commands.Count == 1 && commands.RecordCount == 1 && commands.Get("") == 9 &&
          commands.Delete("") && commands.Count == 0 && commands.RecordCount == 0 && !commands.Delete(""),
        "Delete by name removes only the first empty-name record");

    Check(commands.Add("neg", -2) && commands.Find(-2) && commands.Get("neg") == -2 &&
          commands.Delete(-2) && commands.Count == 0 && commands.RecordCount == 0,
        "Add/Find/Delete preserve negative integer indexes even though dispatch rejects them");

    Check(commands.Add("dup", 3) && commands.Add("Dup", 4) && commands.Add("DUP", 5) &&
          commands.Get("dUp") == 3 && commands.Find(4) && commands.Delete("duP") &&
          commands.Get("dup") == 4 && commands.Delete(4) && commands.Get("DUP") == 5 &&
          commands.Count == 1 && commands.RecordCount == 1,
        "ASCII-folded duplicates keep insertion order and Delete removes only the first match");

    Check(commands.Add("a\0b", 7) && commands.Add("A\0B", 8) && commands.Add("a", 9) &&
          commands.Add("a\0", 10) && commands.Get("A\0B") == 7 &&
          commands.Delete("a\0B") && commands.Get("a\0b") == 8 &&
          commands.Get("A") == 9 && commands.Get("A\0") == 10,
        "embedded and trailing NULs are significant command-name data");

    Check(commands.GetStrings(1) == "A\0B" && commands.GetObjects(1) == 8 &&
          commands.GetStrings(2) == "a" && commands.GetObjects(2) == 9,
        "GetStrings and GetObjects project each stored row");
    Throws<ArgumentOutOfRangeException>(() => { _ = commands.GetStrings(commands.Count); },
        "GetStrings propagates an out-of-range index");
    Throws<ArgumentOutOfRangeException>(() => { _ = commands.GetObjects(-1); },
        "GetObjects propagates a negative index");
}

static void CheckCaseAndCulture(string root)
{
    string directory = NewDirectory(root, "culture");
    var commands = new TUserCmds(directory, legacyEncoding: Encoding.ASCII);
    commands.Add("I", 11);
    commands.Add("\u0131", 13);
    commands.Add("\u0130", 14);
    commands.Add("\u00C9", 15);
    commands.Add("\u00E9", 16);
    commands.Add("Stra\u00DFe", 17);
    commands.Add("STRASSE", 18);

    CultureInfo previousCulture = CultureInfo.CurrentCulture;
    CultureInfo previousUiCulture = CultureInfo.CurrentUICulture;
    try
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("tr-TR");

        Check(commands.Get("i") == 11 && commands.Get("I") == 11 && commands.Find("i"),
            "ASCII I/i fold under Turkish culture");
        Check(commands.Get("\u0131") == 13 && commands.Get("\u0130") == 14 &&
              !HandleCommands.CommandNamesEqual("\u0131", "I") &&
              !HandleCommands.CommandNamesEqual("\u0130", "i"),
            "dotless and dotted Turkish I remain non-ASCII data");
        Check(commands.Get("\u00E9") == 16 && commands.Get("\u00C9") == 15 &&
              !HandleCommands.CommandNamesEqual("\u00C9", "\u00E9"),
            "accented Latin letters do not case-fold");
        Check(commands.Get("Stra\u00DFe") == 17 && commands.Get("stra\u00DFe") == 17 &&
              commands.Get("STRASSE") == 18 && commands.Get("strasse") == 18 &&
              commands.Get("STRA\u1E9EE") == -1,
            "ASCII letters around non-ASCII characters fold without Unicode case expansion");
        Check(commands.Delete("\u0131") && commands.Get("\u0131") == -1 && commands.Get("I") == 11 &&
              commands.Delete("\u00C9") && commands.Get("\u00C9") == -1 && commands.Get("\u00E9") == 16,
            "Delete uses the same ASCII-only equality as Get");
    }
    finally
    {
        CultureInfo.CurrentCulture = previousCulture;
        CultureInfo.CurrentUICulture = previousUiCulture;
    }
}

static void CheckRuntimeDispatch(string root)
{
    string directory = NewDirectory(root, "runtime");
    var runtime = new RecordingRuntime();
    var commands = new TUserCmds(directory, runtime, Encoding.ASCII);
    var player = new object();

    commands.Add("Warp", 17);
    commands.Add("WARP", 99);
    Check(commands.Count == 2 && commands.RecordCount == 2, "dispatch test commands are loaded");

    Check(commands.GotoLable(player, "warp"),
        "GotoLable(string) reports a dispatched command when the first alias matches");
    Check(runtime.Events.SequenceEqual(["reset", "goto:@UserCmd17:False"]) &&
          runtime.PlayObjects.All(item => ReferenceEquals(item, player)),
        "GotoLable(string) resets before invoking @UserCmd17 with flag false");

    runtime.Reset();
    Check(commands.GotoLabel(player, "WaRp"),
        "GotoLabel(string) forwards to GotoLable(string)");
    Check(runtime.Events.SequenceEqual(["reset", "goto:@UserCmd17:False"]),
        "GotoLabel(string) preserves callback order and the first matching index");

    runtime.Reset();
    commands.GotoLable(player, 42);
    Check(runtime.Events.SequenceEqual(["reset", "goto:@UserCmd42:False"]),
        "GotoLable(int) resets then dispatches the exact script index");

    runtime.Reset();
    Check(commands.GotoLabel(player, 0) &&
          runtime.Events.SequenceEqual(["reset", "goto:@UserCmd0:False"]),
        "GotoLabel(int) returns true after a nonnegative dispatch");

    runtime.Reset();
    commands.GotoLable(player, -1);
    commands.GotoLable(player, int.MinValue);
    Check(!commands.GotoLabel(player, -1) && !commands.GotoLabel(player, int.MinValue) &&
          runtime.Events.Count == 0,
        "negative script indexes do not touch the runtime");

    commands.Add("negative", -1);
    runtime.Reset();
    Check(!commands.GotoLable(player, "negative") && !commands.GotoLabel(player, "negative") &&
          runtime.Events.Count == 0,
        "a stored negative index behaves like a missing command and never dispatches");
    Check(!commands.GotoLable(player, "missing") && !commands.GotoLabel(player, "missing"),
        "unknown command aliases return false");

    runtime.Reset();
    Check(!commands.GotoLable(null!, "missing"),
        "missing command lookup returns before dereferencing a null play object");
    commands.GotoLable(null!, -1);
    Check(!commands.GotoLabel(null!, -1), "negative index returns before dereferencing a null play object");
    Check(runtime.Events.Count == 0, "short-circuited calls do not invoke the runtime");

    Throws<ArgumentNullException>(() => commands.GotoLable(null!, "warp"),
        "resolved alias with null play object raises before runtime callbacks");
    Throws<ArgumentNullException>(() => commands.GotoLable(null!, 1),
        "direct nonnegative index with null play object raises before runtime callbacks");
    Throws<ArgumentNullException>(() => commands.GotoLabel(null!, 1),
        "bool index wrapper propagates a null play object error");
    Throws<ArgumentNullException>(() => commands.GotoLabel(null!, "warp"),
        "bool alias wrapper propagates a null play object error");
    Check(runtime.Events.Count == 0, "null play object failures occur before reset or goto callbacks");

    string emptyDirectory = NewDirectory(root, "runtime-empty-name");
    var emptyRuntime = new RecordingRuntime();
    var emptyCommands = new TUserCmds(emptyDirectory, emptyRuntime, Encoding.ASCII);
    emptyCommands.Add(null, 8);
    Check(emptyCommands.GotoLable(player, (string?)null) && emptyCommands.GotoLabel(player, ""),
        "null and empty query strings resolve an empty-name user command");
    Check(emptyRuntime.Events.SequenceEqual(
              ["reset", "goto:@UserCmd8:False", "reset", "goto:@UserCmd8:False"]),
        "empty-name aliases still preserve reset-then-goto ordering");

    string noRuntimeDirectory = NewDirectory(root, "runtime-none");
    var noRuntime = new TUserCmds(noRuntimeDirectory, legacyEncoding: Encoding.ASCII);
    noRuntime.Add("x", 1);
    Check(!noRuntime.GotoLable(null!, "x"), "a nil NPC runtime returns false without dereferencing play object");
    noRuntime.GotoLable(null!, 1);
    Check(!noRuntime.GotoLabel(null!, 1) && !noRuntime.GotoLabel(player, "x"),
        "all runtime-less dispatch overloads report no dispatch and never throw for valid/nonnegative lookups");

    string resetDirectory = NewDirectory(root, "runtime-reset-throws");
    var resetRuntime = new RecordingRuntime { ThrowOnReset = true };
    var resetCommands = new TUserCmds(resetDirectory, resetRuntime, Encoding.ASCII);
    resetCommands.Add("x", 1);
    InvalidOperationException resetError = Throws<InvalidOperationException>(
        () => resetCommands.GotoLable(player, "x"), "ResetScriptGotoCount exceptions propagate");
    Check(resetError.Message == "reset boom" && resetRuntime.Events.SequenceEqual(["reset"]),
        "a reset exception prevents the GotoLabel callback and is not converted to false");

    string gotoDirectory = NewDirectory(root, "runtime-goto-throws");
    var gotoRuntime = new RecordingRuntime { ThrowOnGoto = true };
    var gotoCommands = new TUserCmds(gotoDirectory, gotoRuntime, Encoding.ASCII);
    gotoCommands.Add("x", 1);
    InvalidOperationException gotoError = Throws<InvalidOperationException>(
        () => gotoCommands.GotoLabel(player, "x"), "GotoLabel callback exceptions propagate");
    Check(gotoError.Message == "goto boom" &&
          gotoRuntime.Events.SequenceEqual(["reset", "goto:@UserCmd1:False"]),
        "a GotoLabel exception occurs after reset and does not yield a successful bool result");
}

static void CheckHandleCommands()
{
    var host = new FakeCommandHost();
    var player = new FakePlayer(permission: 0);
    var admin = new FakePlayer(permission: 10);

    Throws<ArgumentNullException>(
        () => HandleCommands.ProcessUserLineMsg(null!, "@x", host),
        "ProcessUserLineMsg rejects a null play object");
    Throws<ArgumentNullException>(
        () => HandleCommands.ProcessUserLineMsg(player, "@x", null!),
        "ProcessUserLineMsg rejects a null host");

    host.Reset();
    HandleCommands.ProcessUserLineMsg(player, "", host);
    HandleCommands.ProcessUserLineMsg(player, null!, host);
    Check(host.Events.Count == 0, "empty input exits before pending-password or any other host callback");

    host.Reset();
    host.PendingResult = true;
    HandleCommands.ProcessUserLineMsg(player, "hello", host);
    Check(host.Events.SequenceEqual(["pending"]),
        "pending password handling runs before chat and consumes even non-@ input");
    host.Reset();
    host.PendingResult = true;
    HandleCommands.ProcessUserLineMsg(player, "@Warp a", host);
    Check(host.Events.SequenceEqual(["pending"]),
        "pending password handling runs before parsing a command line");

    host.Reset();
    HandleCommands.ProcessUserLineMsg(player, "hello:world", host);
    Check(host.Events.SequenceEqual(["pending", "say:hello:world"]),
        "non-@ input goes to ProcessSay after the pending-password check");

    host.Reset();
    host.BuiltInResult = true;
    host.BuiltInPermissionDenied = true;
    HandleCommands.ProcessUserLineMsg(player, "@Warp:a,b\tc", host);
    Check(host.Events.SequenceEqual(["pending", "params:Warp", "builtin:Warp", "builtin-denied"]),
        "a built-in permission denial consumes the command without UserCmd fallback or parameter clearing");
    Check(host.LastCommand is { Name: "Warp", OriginalInput: "@Warp:a,b\tc" } captured &&
          captured.Parameters.SequenceEqual(["a", "b", "c", "", "", "", ""]) &&
          captured.RawParameters == "a,b\tc",
        "SetInputParameters receives parsed fields and the original input before built-in dispatch");

    host.Reset();
    host.UserCommandResult = true;
    HandleCommands.ProcessUserLineMsg(player, "@Warp:a,b", host);
    Check(host.Events.SequenceEqual(["pending", "params:Warp", "builtin:Warp", "usercmd:Warp", "clear"]),
        "a low-permission player reaches the UserCmd fallback when no built-in consumes the command");
    Check(host.LastCommand is { Name: "Warp" },
        "UserCmd fallback preserves the original command spelling");

    host.Reset();
    host.PluginResult = true;
    HandleCommands.ProcessUserLineMsg(admin, "@Case:1,,2\t3 4:5,6\t7:8", host);
    Check(host.Events.SequenceEqual(["pending", "params:Case", "builtin:Case", "usercmd:Case", "plugin:Case"]),
        "plugin hook runs after a failed UserCmd, returns without clearing globals, and sees the original case");
    Check(host.LastCommand is { Name: "Case", OriginalInput: "@Case:1,,2\t3 4:5,6\t7:8" } parsed &&
          parsed.Parameters.SequenceEqual(["1", "2", "3", "4", "5", "6", "7"]) &&
          parsed.RawParameters == "1,,2\t3 4:5,6\t7:8" &&
          parsed.ScriptInputParameters.SequenceEqual(["Case", "1", "2", "3", "4", "5", "6"]),
        "seven parsed parameters, raw tail, and the six parameters stored in global slots are preserved");

    host.Reset();
    HandleCommands.ProcessUserLineMsg(player, "@MiXeD:a", host);
    Check(host.Events.SequenceEqual(
              ["pending", "params:MiXeD", "builtin:MiXeD", "usercmd:MiXeD", "plugin:MiXeD", "denied:MiXeD"]) &&
          host.LastCommand?.Name == "MiXeD",
        "unrecognized commands report permission denied with the original spelling and do not clear parameters");

    host.Reset();
    HandleCommands.ProcessUserLineMsg(player, "@@", host);
    Check(host.LastCommand is { Name: "@", RawParameters: "" } &&
          host.Events.Last() == "denied:@",
        "the first @ is stripped and the second is part of the command name");

    host.Reset();
    host.BuiltInResult = true;
    HandleCommands.ProcessUserLineMsg(player, "@", host);
    Check(host.LastCommand is { Name: "", RawParameters: "" } &&
          host.LastCommand.Parameters.All(item => item.Length == 0) &&
          host.Events.SequenceEqual(["pending", "params:", "builtin:"]),
        "a bare @ parses an empty command name and passes it to dispatch");

    host.Reset();
    HandleCommands.ProcessUserLineMsg(player, "@ \t:,", host);
    Check(host.LastCommand is { Name: " \t:,", RawParameters: "" } allSeparators &&
          allSeparators.Parameters.All(item => item.Length == 0) &&
          host.Events[^1] == "denied: \t:,",
        "an all-separator remainder stays in the command-name field through dispatch");

    foreach (string stage in new[] { "pending", "params", "builtin", "usercmd", "plugin", "denied" })
    {
        host.Reset();
        host.ThrowAt = stage;
        HandleCommands.ProcessUserLineMsg(player, "@Err a", host);
        Check(host.Events[^1] == $"log:@Err a:boom:{stage}" &&
              host.LastLoggedInput == "@Err a" &&
              host.LastException is InvalidOperationException logged &&
              logged.Message == $"boom:{stage}",
            $"exception from {stage} is caught, logged with original input, and swallowed");
    }

    host.Reset();
    host.ThrowAt = "say";
    HandleCommands.ProcessUserLineMsg(player, "hello", host);
    Check(host.Events.SequenceEqual(["pending", "say:hello", "log:hello:boom:say"]),
        "a ProcessSay exception is caught and logged with the chat line");

    host.Reset();
    host.UserCommandResult = true;
    host.ThrowAt = "clear";
    HandleCommands.ProcessUserLineMsg(player, "@Ok a", host);
    Check(host.Events.SequenceEqual(
              ["pending", "params:Ok", "builtin:Ok", "usercmd:Ok", "clear", "log:@Ok a:boom:clear"]),
        "a ClearInputParameters exception is caught after successful dispatch and no fallback runs");

    host.Reset();
    host.ThrowAt = "builtin";
    host.ThrowOnLog = true;
    InvalidOperationException logError = Throws<InvalidOperationException>(
        () => HandleCommands.ProcessUserLineMsg(player, "@Err", host),
        "an exception raised by the exception logger propagates out of the catch block");
    Check(logError.Message == "boom:log", "the logger exception is not replaced or swallowed");

    var contextHost = new ExceptionContextCommandHost
    {
        ThrowAt = "builtin",
        CustomExceptionInput = "mutated-input"
    };
    HandleCommands.ProcessUserLineMsg(player, "@Err", contextHost);
    Check(contextHost.Events[^2] == "exception-context" &&
          contextHost.Events[^1] == "log:mutated-input:boom:builtin" &&
          contextHost.LastLoggedInput == "mutated-input",
        "IHandleCommandsExceptionContext can supply the current sData seen by the Delphi handler");

}

static void CheckSaving(string root)
{
    string asciiDirectory = NewDirectory(root, "save-ascii");
    var ascii = new TUserCmds(asciiDirectory, legacyEncoding: Encoding.ASCII);
    ascii.Add("help", 1);
    ascii.Add("he\0lp", 42);
    ascii.Add("min", int.MinValue);
    ascii.Add("max", int.MaxValue);
    ascii.SaveToFile();
    byte[] expectedAscii = Encoding.ASCII.GetBytes(
        "help\t1\r\nhe\0lp\t42\r\nmin\t-2147483648\r\nmax\t2147483647\r\n");
    CheckBytes(File.ReadAllBytes(ascii.FilePath), expectedAscii,
        "ASCII SaveToFile writes tab-delimited invariant rows with CRLF and embedded NUL");

    var reloadedAscii = new TUserCmds(asciiDirectory, legacyEncoding: Encoding.ASCII);
    reloadedAscii.LoadFromFile();
    Check(reloadedAscii.Count == 3 && reloadedAscii.Get("HE\0LP") == 42 &&
          reloadedAscii.Get("max") == int.MaxValue && reloadedAscii.Get("min") == -1,
        "reload keeps NUL names and int.MaxValue, while a programmatically added negative index is rejected");

    string emptyDirectory = NewDirectory(root, "save-empty");
    var empty = new TUserCmds(emptyDirectory, legacyEncoding: Encoding.ASCII);
    empty.SaveToFile();
    Check(File.Exists(empty.FilePath) && File.ReadAllBytes(empty.FilePath).Length == 0,
        "an empty ASCII list truncates or creates a zero-byte file");

    var utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
    string utf8BomDirectory = NewDirectory(root, "save-utf8-bom");
    var withBom = new TUserCmds(utf8BomDirectory, legacyEncoding: utf8Bom);
    withBom.Add("\u5E2E\u52A9", 7);
    withBom.SaveToFile();
    CheckBytes(File.ReadAllBytes(withBom.FilePath),
        JoinBytes(utf8Bom.GetPreamble(), utf8Bom.GetBytes("\u5E2E\u52A9\t7\r\n")),
        "UTF-8 encoding with BOM writes the preamble before encoded rows");

    var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    string utf8NoBomDirectory = NewDirectory(root, "save-utf8-no-bom");
    var withoutBom = new TUserCmds(utf8NoBomDirectory, legacyEncoding: utf8NoBom);
    withoutBom.Add("\u5E2E\u52A9", 7);
    withoutBom.SaveToFile();
    CheckBytes(File.ReadAllBytes(withoutBom.FilePath),
        utf8NoBom.GetBytes("\u5E2E\u52A9\t7\r\n"),
        "UTF-8 encoding without BOM omits the preamble");

    string utf16Directory = NewDirectory(root, "save-utf16le");
    var utf16 = new TUserCmds(utf16Directory, legacyEncoding: Encoding.Unicode);
    utf16.Add("wide", 8);
    utf16.SaveToFile();
    CheckBytes(File.ReadAllBytes(utf16.FilePath),
        JoinBytes(Encoding.Unicode.GetPreamble(), Encoding.Unicode.GetBytes("wide\t8\r\n")),
        "UTF-16LE SaveToFile writes its BOM and little-endian data");

    string utf16BeDirectory = NewDirectory(root, "save-utf16be");
    var utf16Be = new TUserCmds(utf16BeDirectory, legacyEncoding: Encoding.BigEndianUnicode);
    utf16Be.Add("wide", 8);
    utf16Be.SaveToFile();
    CheckBytes(File.ReadAllBytes(utf16Be.FilePath),
        JoinBytes(Encoding.BigEndianUnicode.GetPreamble(), Encoding.BigEndianUnicode.GetBytes("wide\t8\r\n")),
        "UTF-16BE SaveToFile writes its BOM and big-endian data");

    string emptyUtf16Directory = NewDirectory(root, "save-empty-utf16le");
    var emptyUtf16 = new TUserCmds(emptyUtf16Directory, legacyEncoding: Encoding.Unicode);
    emptyUtf16.SaveToFile();
    CheckBytes(File.ReadAllBytes(emptyUtf16.FilePath), Encoding.Unicode.GetPreamble(),
        "an empty list still writes the encoding preamble");

    string defaultSaveDirectory = NewDirectory(root, "save-fresh-default-encoding");
    string defaultSavePath = Path.Combine(defaultSaveDirectory, "incoming.txt");
    File.WriteAllBytes(defaultSavePath,
        JoinBytes(Encoding.Unicode.GetPreamble(), Encoding.Unicode.GetBytes("\u00E9\t3\r\n")));
    var defaultSave = new TUserCmds(defaultSaveDirectory, legacyEncoding: Encoding.Latin1);
    defaultSave.LoadFromFile(defaultSavePath);
    Check(defaultSave.Count == 1 && defaultSave.Get("\u00E9") == 3,
        "a UTF-16 BOM load decodes into the encoding-independent command list");
    defaultSave.SaveToFile();
    CheckBytes(File.ReadAllBytes(defaultSave.FilePath), Encoding.Latin1.GetBytes("\u00E9\t3\r\n"),
        "SaveToFile uses the fresh default encoding rather than the encoding detected while loading");

    string missingDirectory = Path.Combine(root, "save-missing-" + Guid.NewGuid().ToString("N"));
    var missing = new TUserCmds(missingDirectory, legacyEncoding: Encoding.ASCII);
    missing.Add("help", 7);
    Throws<DirectoryNotFoundException>(missing.SaveToFile,
        "SaveToFile propagates a missing parent-directory error");
    Check(!Directory.Exists(missingDirectory), "SaveToFile does not create a missing environment directory");

    string truncateDirectory = NewDirectory(root, "save-truncates-before-encoding");
    string truncatePath = Path.Combine(truncateDirectory, "UserCmd.txt");
    File.WriteAllBytes(truncatePath, Encoding.ASCII.GetBytes("KEEP"));
    Encoding throwingAscii = Encoding.GetEncoding(20127,
        EncoderFallback.ExceptionFallback, DecoderFallback.ReplacementFallback);
    var throwing = new TUserCmds(truncateDirectory, legacyEncoding: throwingAscii);
    throwing.Add("\u00E9", 1);
    Throws<EncoderFallbackException>(throwing.SaveToFile,
        "an encoding failure propagates out of SaveToFile");
    Check(File.Exists(truncatePath) && File.ReadAllBytes(truncatePath).Length == 0,
        "SaveToFile truncates the target before encoding the rows, matching TFileStream(fmCreate) before SaveToStream");
}

sealed class RecordingRuntime : IUserCommandRuntime
{
    public List<string> Events { get; } = [];
    public List<object> PlayObjects { get; } = [];
    public bool ThrowOnReset { get; init; }
    public bool ThrowOnGoto { get; init; }

    public void Reset() => Events.Clear();

    public void ResetScriptGotoCount(object playObject)
    {
        PlayObjects.Add(playObject);
        Events.Add("reset");
        if (ThrowOnReset) throw new InvalidOperationException("reset boom");
    }

    public void GotoLabel(object playObject, string label, bool flag)
    {
        PlayObjects.Add(playObject);
        Events.Add($"goto:{label}:{flag}");
        if (ThrowOnGoto) throw new InvalidOperationException("goto boom");
    }
}

sealed class FakePlayer
{
    public FakePlayer(int permission) => Permission = permission;
    public int Permission { get; }
}

class FakeCommandHost : IHandleCommandsHost
{
    public List<string> Events { get; } = [];
    public ParsedUserCommand? LastCommand { get; private set; }
    public Exception? LastException { get; private set; }
    public string? LastLoggedInput { get; private set; }
    public bool PendingResult { get; set; }
    public bool BuiltInResult { get; set; }
    public bool BuiltInPermissionDenied { get; set; }
    public bool UserCommandResult { get; set; }
    public bool PluginResult { get; set; }
    public string? ThrowAt { get; set; }
    public bool ThrowOnLog { get; set; }

    public void Reset()
    {
        Events.Clear();
        LastCommand = null;
        LastException = null;
        LastLoggedInput = null;
        PendingResult = false;
        BuiltInResult = false;
        BuiltInPermissionDenied = false;
        UserCommandResult = false;
        PluginResult = false;
        ThrowAt = null;
        ThrowOnLog = false;
    }

    private void MaybeThrow(string stage)
    {
        if (ThrowAt == stage) throw new InvalidOperationException("boom:" + stage);
    }

    public bool TryHandlePendingPassword(object playObject, string input)
    {
        Events.Add("pending");
        MaybeThrow("pending");
        return PendingResult;
    }

    public void ProcessSay(object playObject, string message)
    {
        Events.Add("say:" + message);
        MaybeThrow("say");
    }

    public void SetInputParameters(ParsedUserCommand command)
    {
        LastCommand = command;
        Events.Add("params:" + command.Name);
        MaybeThrow("params");
    }

    public void ClearInputParameters()
    {
        Events.Add("clear");
        MaybeThrow("clear");
    }

    public bool DispatchBuiltIn(object playObject, ParsedUserCommand command)
    {
        Events.Add("builtin:" + command.Name);
        if (BuiltInResult && BuiltInPermissionDenied) Events.Add("builtin-denied");
        MaybeThrow("builtin");
        return BuiltInResult;
    }

    public bool TryRunUserCommand(object playObject, string commandName)
    {
        Events.Add("usercmd:" + commandName);
        MaybeThrow("usercmd");
        return UserCommandResult;
    }

    public bool HookPluginCommand(object playObject, ParsedUserCommand command)
    {
        Events.Add("plugin:" + command.Name);
        MaybeThrow("plugin");
        return PluginResult;
    }

    public void ShowPermissionDenied(object playObject, string commandName)
    {
        Events.Add("denied:" + commandName);
        MaybeThrow("denied");
    }

    public void LogCommandException(string input, Exception exception)
    {
        LastLoggedInput = input;
        LastException = exception;
        Events.Add("log:" + input + ":" + exception.Message);
        if (ThrowOnLog) throw new InvalidOperationException("boom:log");
    }
}

sealed class ExceptionContextCommandHost : FakeCommandHost, IHandleCommandsExceptionContext
{
    public string CustomExceptionInput { get; set; } = string.Empty;

    public string GetCommandExceptionInput(object playObject, string originalInput, Exception exception)
    {
        Events.Add("exception-context");
        return CustomExceptionInput;
    }
}
