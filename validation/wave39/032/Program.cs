using System.Reflection;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

internal static class Program
{
    private static readonly MethodInfo ParseExpressionMethod =
        typeof(NpcConditionCmd).GetMethod(
            "TryParseFlagExpression", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("FAILED: TryParseFlagExpression was not found");

    private static readonly MethodInfo ParseIntegerMethod =
        typeof(NpcConditionCmd).GetMethod(
            "TryParseFlagInteger", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("FAILED: TryParseFlagInteger was not found");

    private static readonly UTF8Encoding Utf8NoBom =
        new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

    public static void Main()
    {
        CheckSourceAnchors();
        CheckFlagExpressionAndIntegerParsing();
        CheckConditionSemantics();
        CheckListHelpers();
        Console.WriteLine("Wave 39/032 NpcConditionCmd token, integer, case, whitespace, NUL, and list parity checks passed.");
    }

    private static void CheckSourceAnchors()
    {
        static string Normalize(string source) =>
            string.Join(' ', source.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        var npcPascal = Normalize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "NpcConditionCmd.pas")));
        var helperPascal = Normalize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "StringListHelper.pas")));
        var encodingPascal = Normalize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "EncodingHelper.pas")));
        var commonPascal = Normalize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "HUtil32.pas")));

        Check(npcPascal.Contains("ExtractStrings([','], [' '], PChar(S), SL);", StringComparison.Ordinal) &&
              npcPascal.Contains("if TryStrToInt(S1, N1) and TryStrToInt(S2, N2) then", StringComparison.Ordinal) &&
              npcPascal.Contains("if TryStrToInt(S, N1) then", StringComparison.Ordinal),
            "Delphi flag lists use ExtractStrings and TryStrToInt for both endpoints and single tokens");
        Check(npcPascal.Contains("Result := Random(QuestConditionInfo.nParam1) = 0;", StringComparison.Ordinal) &&
              npcPascal.Contains("Result := Random(QuestConditionInfo.nParam2) < QuestConditionInfo.nParam1;", StringComparison.Ordinal),
            "Delphi random conditions compare the one-argument Random result");
        Check(npcPascal.Contains("CompareText(QuestConditionInfo.sParam1, sMAN) = 0", StringComparison.Ordinal) &&
              npcPascal.Contains("CompareText(QuestConditionInfo.sParam1, sSUNRAISE) = 0", StringComparison.Ordinal) &&
              npcPascal.Contains("CompareLStr(QuestConditionInfo.sParam1, sWARRIOR, 3)", StringComparison.Ordinal) &&
              npcPascal.Contains("CompareLStr(QuestConditionInfo.sParam1, sSUN, Length(sSUN))", StringComparison.Ordinal) &&
              npcPascal.Contains("CompareText(QuestConditionInfo.sParam1, QuestConditionInfo.sParam2) = 0", StringComparison.Ordinal),
            "Delphi condition names use CompareText and CompareLStr");
        Check(npcPascal.Contains("sTest := LowerCase(sTest);", StringComparison.Ordinal) &&
              npcPascal.Contains("S := LowerCase(Trim(LoadList[I]));", StringComparison.Ordinal) &&
              npcPascal.Contains("if Pos(sTest, S) <> 0 then", StringComparison.Ordinal),
            "Delphi contains-text uses LowerCase, Trim, and Pos");
        Check(npcPascal.Contains("sLineText := Trim(LoadList[I]);", StringComparison.Ordinal) &&
              npcPascal.Contains("sLineText := GetValidStr3_Ex(sLineText, sText1, ' ');", StringComparison.Ordinal) &&
              npcPascal.Contains("sLineText := GetValidStr3_Ex(sLineText, sText2, ' ');", StringComparison.Ordinal) &&
              npcPascal.Contains("if (sText1 = '') or (sText1 = '') then", StringComparison.Ordinal),
            "Delphi pair lists trim whole lines and extract two fields with GetValidStr3_Ex");
        Check(npcPascal.Contains("LoadList.LoadFromFile(sListFileName);", StringComparison.Ordinal) &&
              npcPascal.Contains("AFilePath := UpperCase(AFilePath);", StringComparison.Ordinal),
            "Delphi lists load through TStringList.LoadFromFile and ASCII-uppercase cache paths");
        Check(helperPascal.Contains("TEncoding.GetBufferEncoding(Buffer, Encoding, DefaultEncoding)", StringComparison.Ordinal) &&
              helperPascal.Contains("SetTextStr(Encoding.GetString(Buffer, Size, Length(Buffer) - Size))", StringComparison.Ordinal),
            "StringListHelper detects buffer encoding before SetTextStr splitting");
        Check(encodingPascal.Contains("else if IsBufferUTF8(Buffer) then", StringComparison.Ordinal) &&
              encodingPascal.Contains("AEncoding := TEncoding.NoBomUTF8", StringComparison.Ordinal),
            "EncodingHelper treats valid BOM-less multibyte UTF-8 as UTF-8");
        Check(commonPascal.Contains("if (compn <= 0) or (Length(Src) < compn) or (Length(targ) < compn) then", StringComparison.Ordinal) &&
              commonPascal.Contains("if UpCase(Src[I]) <> UpCase(targ[I]) then", StringComparison.Ordinal),
            "HUtil32.CompareLStr checks both lengths and uses UpCase");
    }

    private static void CheckFlagExpressionAndIntegerParsing()
    {
        (string Input, int Expected)[] validIntegers =
        [
            ("42", 42), ("  +42", 42), ("+42", 42), ("-42", -42),
            ("000000000000000000042", 42), ("2147483647", int.MaxValue),
            ("-2147483648", int.MinValue), ("-0", 0),
            ("$2A", 42), ("0x2A", 42), ("0X2A", 42), ("x2A", 42), ("X2a", 42),
            ("+$10", 16), ("-0X10", -16), ("+X10", 16), ("  -x10", -16),
            ("$80000000", int.MinValue), ("$FFFFFFFF", -1),
            ("-$80000000", int.MinValue), ("-$FFFFFFFF", 1), ("+$FFFFFFFF", -1),
            ("$0000000000000001", 1), ("$080000000", int.MinValue),
            ("10\0ignored", 10), ("-42\0ignored", -42), ("$2A\0ignored", 42),
            ("0\0x", 0)
        ];
        foreach (var (input, expected) in validIntegers)
        {
            Check(ParseInteger(input, out var actual) && actual == expected,
                "Delphi _ValLong accepts " + Quote(input) + " as " + expected);
        }

        string[] invalidIntegers =
        [
            "", "   ", "42 ", "42\t", "\t42", "\u00a042", "42\u2003", "\u000b42",
            "2147483648", "-2147483649", "99999999999999999999",
            "$100000000", "$800000000", "-$100000000", "$FFFFFFFFF",
            "0x", "0X", "x", "X", "$", "+", "-", "++1", "--1", "+-1",
            "0$2A", "1 2", "0x1G", "1_0", "1.0", "\0", "  \0", "$\0", "0x\0", "\u00a0"
        ];
        foreach (var input in invalidIntegers)
        {
            Check(!ParseInteger(input, out _),
                "Delphi _ValLong rejects " + Quote(input));
        }

        var target = new RecordingConditionObject { Race = ObjectRace.Player };
        foreach (var index in new[]
                 {
                     int.MinValue, -2, -1, 0, 1, 2, 3, 7, 12, 42, int.MaxValue
                 })
        {
            target.QuestFlags[index] = 1;
        }

        ExpectExpression(target, "3-1", true, 0, 3, 2, 1);
        ExpectExpression(target, "1-3, 2-2, 1", true, 0, 1, 2, 3, 2, 1);
        ExpectExpression(target, " 1-1", true, 0, 1);
        ExpectExpression(target, "1, ,2", true, 0, 1, 2);
        ExpectExpression(target, "1\r\n2,", true, 0, 1, 2);
        ExpectExpression(target, "0--2", true, 0, 0, -1, -2);
        ExpectExpression(target, "x2-0x1,$1", true, 0, 2, 1, 1);
        ExpectExpression(target, "$80000000,+$FFFFFFFF", true, 0, int.MinValue, -1);
        ExpectExpression(target, "2147483647-2147483647", true, 0, int.MaxValue);
        ExpectExpression(target, "1\0,bad", true, 0, 1);
        ExpectExpression(target, "1,\0bad", true, 0, 1);
        ExpectExpression(target, "1\0-2", true, 0, 1);

        ExpectExpression(target, "1 2,", false, 1);
        ExpectExpression(target, "1 ,2", false, 1);
        ExpectExpression(target, "1,\t2", false, 1);
        ExpectExpression(target, "1,\u00a02", false, 1);
        ExpectExpression(target, "1-1 ", false, 1);
        ExpectExpression(target, "1,\"2,3\"", false, 1);
        ExpectExpression(target, "\"1,2\",3", false, 1);
        ExpectExpression(target, "-1", false, 1);
        ExpectExpression(target, "1-", false, 1);
        ExpectExpression(target, "1-2-3", false, 1);
        ExpectExpression(target, "1-x", false, 1);
        ExpectExpression(target, "1-2147483648", false, 1);
        ExpectExpression(target, "$100000000,", false, 1);
        ExpectExpression(target, "2147483648,", false, 1);
        ExpectExpression(target, "-$80000000", false, 1);

        ExpectExpression(target, ",", false, 0);
        ExpectExpression(target, " , \r\n , ", false, 0);
        ExpectExpression(target, "\0,", false, 0);
        ExpectExpression(target, "\01,2", false, 0);

        ExpectExpression(target, "1-1000001", false, 1);
        ExpectExpression(target, "1000001-1", false, 1);

        Check(ParseExpression("1-1000000", out var million) &&
              million.Count == 1_000_000 && million[0] == 1 && million[^1] == 1_000_000,
            "the retained safety limit still accepts a one-million-entry ascending range");
        Check(!ParseExpression("1-1000001", out _),
            "the retained safety limit rejects one entry past its bound");

        target.Lookups.Clear();
        var fastPath = new TQuestConditionInfo { Param1 = 7, Param2 = 3, StringParam1 = "ignored" };
        Check(NpcConditionCmd.ConditionOfCheck(null, target, null, fastPath) &&
              fastPath.Param2 == 1 && target.Lookups.SequenceEqual(new[] { 7 }),
            "no comma or dash uses the direct flag lookup and normalizes a nonzero target");

        target.Lookups.Clear();
        var zeroTarget = new TQuestConditionInfo { Param1 = 7, Param2 = 0 };
        Check(!NpcConditionCmd.ConditionOfCheck(null, target, null, zeroTarget) && target.Lookups.SequenceEqual(new[] { 7 }),
            "zero target remains zero in the direct flag lookup");

        var unchanged = new TQuestConditionInfo { Param1 = 7, Param2 = 4, StringParam1 = "1-bad" };
        var errors = 0;
        var npc = new TNormNpc { ConditionErrorHandler = (_, _) => errors++ };
        Check(!NpcConditionCmd.ConditionOfCheck(npc, new RecordingConditionObject { Race = ObjectRace.Other },
                  null, unchanged) && unchanged.Param2 == 4 && errors == 0,
            "a rejected race returns before target normalization or error reporting");
        Check(!NpcConditionCmd.ConditionOfCheck(npc, target, null,
                  new TQuestConditionInfo { Param1 = -1, Param2 = 4 }) && errors == 0 &&
              !NpcConditionCmd.ConditionOfCheck(npc, target, null,
                  new TQuestConditionInfo { Param1 = 1, Param2 = -1 }) && errors == 0,
            "negative flag parameters return before normalization or error reporting");

        target.Race = ObjectRace.Hero;
        target.Lookups.Clear();
        Check(NpcConditionCmd.ConditionOfCheck(null, target, null,
                  new TQuestConditionInfo { Param1 = 7, Param2 = 1 }) &&
              target.Lookups.SequenceEqual(new[] { 7 }),
            "hero objects share the direct quest-flag path");
    }

    private static void CheckConditionSemantics()
    {
        var empty = new TQuestConditionInfo();
        Check(NpcConditionCmd.ConditionOfRandom(null, null, null, new TQuestConditionInfo { Param1 = 0 }) &&
              NpcConditionCmd.ConditionOfRandom(null, null, null, new TQuestConditionInfo { Param1 = 1 }),
            "Delphi Random(0) and Random(1) both produce zero");
        Check(NpcConditionCmd.ConditionOfRandomEx(null, null, null,
                  new TQuestConditionInfo { Param1 = 1, Param2 = 0 }) &&
              !NpcConditionCmd.ConditionOfRandomEx(null, null, null,
                  new TQuestConditionInfo { Param1 = 0, Param2 = 0 }),
            "RandomEx with a zero range compares zero with the threshold");

        var player = new QuestConditionPlayer { Gender = 0, Job = 0, Level = 20, Luck = 5, Permission = 6 };
        Check(NpcConditionCmd.ConditionOfGender(null, player, null,
                  new TQuestConditionInfo { StringParam1 = "man" }) &&
              !NpcConditionCmd.ConditionOfGender(null, player, null,
                  new TQuestConditionInfo { StringParam1 = "woman" }),
            "gender compares MAN with ASCII-only CompareText");
        player.Gender = 1;
        Check(NpcConditionCmd.ConditionOfGender(null, player, null,
                  new TQuestConditionInfo { StringParam1 = "invalid" }),
            "any non-MAN gender value selects the female branch");

        (string Input, int ExpectedTime)[] times =
        [
            ("sunraise", 0), ("DAY", 1), ("sunset", 2), ("night", 3)
        ];
        foreach (var (input, expectedTime) in times)
        {
            Check(NpcConditionCmd.ConditionOfDateTime(null, null, null,
                      new TQuestConditionInfo { StringParam1 = input }, expectedTime),
                "date-time keyword " + input + " matches game time " + expectedTime);
        }
        Check(!NpcConditionCmd.ConditionOfDateTime(null, null, null,
                  new TQuestConditionInfo { StringParam1 = "\u017fUNRAISE" }, 0) &&
              !NpcConditionCmd.ConditionOfDateTime(null, null, null,
                  new TQuestConditionInfo { StringParam1 = "SUNRAISE " }, 0),
            "date-time CompareText does not fold non-ASCII case or trim spaces");

        Check(NpcConditionCmd.ConditionOfCheckJob(null, player, null,
                  new TQuestConditionInfo { StringParam1 = "warrior" }) &&
              NpcConditionCmd.ConditionOfCheckJob(null, player, null,
                  new TQuestConditionInfo { StringParam1 = "WAR" }) &&
              !NpcConditionCmd.ConditionOfCheckJob(null, player, null,
                  new TQuestConditionInfo { StringParam1 = " WA" }),
            "job prefix matching uses Exactly three CompareLStr characters without trimming");
        player.Job = 1;
        Check(NpcConditionCmd.ConditionOfCheckJob(null, player, null,
                  new TQuestConditionInfo { StringParam1 = "wizard" }) &&
              NpcConditionCmd.ConditionOfCheckJob(null, player, null,
                  new TQuestConditionInfo { StringParam1 = "法师" }),
            "wizard ASCII prefix and Chinese name map to job one");
        player.Job = 2;
        Check(NpcConditionCmd.ConditionOfCheckJob(null, player, null,
                  new TQuestConditionInfo { StringParam1 = "TAOIST" }) &&
              NpcConditionCmd.ConditionOfCheckJob(null, player, null,
                  new TQuestConditionInfo { StringParam1 = "道士" }),
            "taoist ASCII prefix and Chinese name map to job two");

        var playerWithHero = new QuestConditionPlayer
        {
            MyHero = new QuestConditionHero { Job = 1 }
        };
        Check(NpcConditionCmd.ConditionOfCheckHeroJob(null, playerWithHero, playerWithHero,
                  new TQuestConditionInfo { StringParam1 = "WIZARD" }) &&
              !NpcConditionCmd.ConditionOfCheckHeroJob(null, playerWithHero, null,
                  new TQuestConditionInfo { StringParam1 = "WIZARD" }),
            "hero job condition follows the supplied player's hero");

        var sunday = new DateTime(2024, 1, 7);
        var monday = new DateTime(2024, 1, 8);
        Check(NpcConditionCmd.ConditionOfDayOfWeek(null, null, null,
                  new TQuestConditionInfo { StringParam1 = "sunday" }, sunday) &&
              NpcConditionCmd.ConditionOfDayOfWeek(null, null, null,
                  new TQuestConditionInfo { StringParam1 = "MON" }, monday) &&
              !NpcConditionCmd.ConditionOfDayOfWeek(null, null, null,
                  new TQuestConditionInfo { StringParam1 = "\u017fUN" }, sunday) &&
              !NpcConditionCmd.ConditionOfDayOfWeek(null, null, null,
                  new TQuestConditionInfo { StringParam1 = "SU" }, sunday),
            "day-of-week uses three-character ASCII-only CompareLStr prefixes");

        var now = new DateTime(2026, 12, 16, 12, 34, 0);
        var hour = new TQuestConditionInfo { Param1 = 12, Param2 = 0 };
        var minute = new TQuestConditionInfo { Param1 = 34, Param2 = 0 };
        Check(NpcConditionCmd.ConditionOfHour(null, null, null, hour, now) && hour.Param2 == 12 &&
              NpcConditionCmd.ConditionOfMinute(null, null, null, minute, now) && minute.Param2 == 34 &&
              !NpcConditionCmd.ConditionOfHour(null, null, null,
                  new TQuestConditionInfo { Param1 = 11, Param2 = 11 }, now),
            "hour and minute ranges normalize only a zero upper bound");

        (string Method, int Target, bool Expected)[] luckCases =
        [
            ("=", 5, true), ("=", 4, false), (">", 4, true), (">", 5, false),
            ("<", 6, true), ("<", 5, false), ("any", 5, true), ("any", 6, false)
        ];
        foreach (var (method, target, expected) in luckCases)
        {
            Check(NpcConditionCmd.ConditionOfCheckLuckPoint(null, player, null,
                      new TQuestConditionInfo { StringParam1 = method, Param2 = target }) == expected,
                "luck comparison " + method + " " + target + " is " + expected);
        }
        var luckErrors = 0;
        var npc = new TNormNpc { ConditionErrorHandler = (_, _) => luckErrors++ };
        Check(!NpcConditionCmd.ConditionOfCheckLuckPoint(npc, player, null,
                  new TQuestConditionInfo { StringParam1 = "", Param2 = 1 }) &&
              !NpcConditionCmd.ConditionOfCheckLuckPoint(npc, player, null,
                  new TQuestConditionInfo { StringParam1 = ">", Param2 = -1 }) &&
              luckErrors == 2,
            "empty luck expressions and negative targets report condition errors");

        string? seenRaw = null;
        string? seenText = null;
        var seenNumber = -1;
        var equalNpc = new TNormNpc
        {
            VariableResolver = (_, raw, text, number) =>
            {
                seenRaw = raw;
                seenText = text;
                seenNumber = number;
                return ("aLPHa", 3);
            }
        };
        var equalInfo = new TQuestConditionInfo
        {
            Param1 = 3, Param2 = 9, StringParam1 = "Alpha", StringParam2 = "old", RawParam2 = "raw"
        };
        Check(NpcConditionCmd.ConditionOfEqual(equalNpc, null, player, equalInfo) &&
              seenRaw == "raw" && seenText == "old" && seenNumber == 9 &&
              equalInfo.StringParam2 == "aLPHa" && equalInfo.Param2 == 3,
            "equal resolves the second value and compares text with ASCII-only CompareText");

        equalNpc.VariableResolver = (_, _, _, _) => ("é", 3);
        Check(!NpcConditionCmd.ConditionOfEqual(equalNpc, null, player,
                  new TQuestConditionInfo { Param1 = 3, Param2 = 3, StringParam1 = "É" }),
            "equal does not fold non-ASCII case pairs");
        equalNpc.VariableResolver = (_, _, _, _) => ("", 0);
        Check(NpcConditionCmd.ConditionOfEqual(equalNpc, null, player,
                  new TQuestConditionInfo { Param1 = 0, Param2 = 0, StringParam1 = null }),
            "null and empty equal text are equivalent in CompareText");
        Check(!NpcConditionCmd.ConditionOfEqual(equalNpc, null, player,
                  new TQuestConditionInfo { Param1 = 1, Param2 = 1, StringParam1 = "" }),
            "equal requires both text and numeric values to match");

        Check(NpcConditionCmd.ConditionOfLarge(null, null, null,
                  new TQuestConditionInfo { Param1 = 2, Param2 = 1 }) &&
              !NpcConditionCmd.ConditionOfLarge(null, null, null,
                  new TQuestConditionInfo { Param1 = 1, Param2 = 2 }) &&
              NpcConditionCmd.ConditionOfSmall(null, null, null,
                  new TQuestConditionInfo { Param1 = 1, Param2 = 2 }),
            "large and small compare the two numeric parameters directly");

        Check(NpcConditionCmd.ConditionOfIsSysop(null, null, player, empty) &&
              NpcConditionCmd.ConditionOfIsAdmin(null, null, player, empty) &&
              !NpcConditionCmd.ConditionOfIsAdmin(null, null, null, empty),
            "permission conditions retain their thresholds and null-player guard");

        var itemCalls = 0;
        var includeStorage = false;
        var includeBind = false;
        player.ItemChecker = (_, storage, bind) =>
        {
            itemCalls++;
            includeStorage = storage;
            includeBind = bind;
            return new QuestItemTotals(2, 5000, 2500);
        };
        var item = new TQuestConditionInfo { Param2 = 0, Param3 = 0, Param4 = 1 };
        Check(NpcConditionCmd.ConditionOfCheckItem(null, player, null, item) &&
              item.Param2 == 1 && itemCalls == 1 && includeStorage && includeBind,
            "item count normalizes nonpositive targets and forwards storage/bind options");
        Check(NpcConditionCmd.ConditionOfCheckDurability(null, player, null,
                  new TQuestConditionInfo { Param2 = 2 }) &&
              !NpcConditionCmd.ConditionOfCheckDurability(null, player, null,
                  new TQuestConditionInfo { Param2 = 3 }) &&
              NpcConditionCmd.ConditionOfCheckDurabilityAverage(null, player, null,
                  new TQuestConditionInfo { Param2 = 2 }) &&
              !NpcConditionCmd.ConditionOfCheckDurabilityAverage(null, player, null,
                  new TQuestConditionInfo { Param2 = 3 }),
            "durability conditions keep banker's rounding at 2.5");
    }

    private static void CheckListHelpers()
    {
        var originalDirectory = NpcConditionCmd.EnvironmentDirectory;
        var originalEncoding = NpcConditionCmd.TextFileEncoding;
        var originalLog = NpcConditionCmd.LogMessage;
        var logs = new List<string>();
        var root = Path.Combine(Path.GetTempPath(), "wave39-032-npc-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var environment = root + Path.DirectorySeparatorChar;

        try
        {
            NpcConditionCmd.EnvironmentDirectory = environment;
            NpcConditionCmd.TextFileEncoding = Encoding.Latin1;
            NpcConditionCmd.LogMessage = logs.Add;
            NpcConditionCmd.CloseTextFileObjects();

            File.WriteAllBytes(Path.Combine(root, "bomless-utf8.txt"), Utf8NoBom.GetBytes("玩家\r\n"));
            File.WriteAllBytes(Path.Combine(root, "utf8-bom.txt"),
                Encoding.UTF8.GetPreamble().Concat(Utf8NoBom.GetBytes("BomName\r\n")).ToArray());
            File.WriteAllBytes(Path.Combine(root, "utf16le.txt"),
                Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("WideLE\r\n")).ToArray());
            File.WriteAllBytes(Path.Combine(root, "utf16be.txt"),
                Encoding.BigEndianUnicode.GetPreamble()
                    .Concat(Encoding.BigEndianUnicode.GetBytes("WideBE\r\n")).ToArray());
            File.WriteAllBytes(Path.Combine(root, "fallback.txt"), new byte[] { 0xE9, (byte)'\r', (byte)'\n' });
            WriteUtf8(Path.Combine(root, "line-endings.txt"), "one\r\ntwo\nthree\rfour\r\n");
            WriteUtf8(Path.Combine(root, "blank.txt"), "alpha\n\nomega");
            WriteUtf8(Path.Combine(root, "trim.txt"),
                "\u0001Alpha\u001f\r\n\u00a0Beta\u00a0\r\n \u000bGamma\u000b \r\n\u0001\u001f\r\n");
            WriteUtf8(Path.Combine(root, "case.txt"), "É\r\nALICE\r\n");
            WriteUtf8(Path.Combine(root, "ex.txt"),
                "Alice Smith\nOnly\n\u0001A B\u001f\n\u00a0Nbsp N\u00a0\nA\tB C extra\n" +
                "Tabbed \tName\nÉ Value\nA   B extra\n\0NulName Pair\0\nAl\0ice Bob\nExact Match\n");
            WriteUtf8(Path.Combine(root, "contains.txt"),
                "  Dragon Slayer  \nÉclair\n\u00a0Alpha\u00a0\n\u0001Control\u001f\n" +
                "\0Nul\0\nAl\0pha\n");

            Check(NpcConditionCmd.CheckStringList("玩家", "bomless-utf8.txt", false, true),
                "BOM-less valid UTF-8 overrides the ANSI fallback");
            Check(NpcConditionCmd.CheckStringList("BomName", "utf8-bom.txt", false, true),
                "UTF-8 BOM selects UTF-8 and strips the preamble");
            Check(NpcConditionCmd.CheckStringList("WideLE", "utf16le.txt", false, true),
                "UTF-16LE BOM selects little-endian Unicode");
            Check(NpcConditionCmd.CheckStringList("WideBE", "utf16be.txt", false, true),
                "UTF-16BE BOM selects big-endian Unicode");
            Check(NpcConditionCmd.CheckStringList("é", "fallback.txt", false, true),
                "malformed UTF-8 falls back to the configured ANSI encoding");
            Check(NpcConditionCmd.CheckStringList("one", "line-endings.txt", false, true) &&
                  NpcConditionCmd.CheckStringList("two", "line-endings.txt", false, true) &&
                  NpcConditionCmd.CheckStringList("three", "line-endings.txt", false, true) &&
                  NpcConditionCmd.CheckStringList("four", "line-endings.txt", false, true) &&
                  !NpcConditionCmd.CheckStringList("five", "line-endings.txt", false, true) &&
                  NpcConditionCmd.CheckStringList(string.Empty, "blank.txt", false, true),
                "SetTextStr splitting handles CRLF, LF, CR, interior blanks, and trailing terminators");

            Check(NpcConditionCmd.CheckStringList("Alpha", "trim.txt", false, true) &&
                  NpcConditionCmd.CheckStringList("Gamma", "trim.txt", false, true) &&
                  NpcConditionCmd.CheckStringList("\u00a0Beta\u00a0", "trim.txt", false, true) &&
                  !NpcConditionCmd.CheckStringList("Beta", "trim.txt", false, true) &&
                  !NpcConditionCmd.CheckStringList("Alpha\u001f", "trim.txt", false, true) &&
                  NpcConditionCmd.CheckStringList(string.Empty, "trim.txt", false, true),
                "Delphi Trim removes only edge code units through U+0020 and preserves NBSP");

            Check(NpcConditionCmd.CheckStringList("Alice", "case.txt", false, false) &&
                  !NpcConditionCmd.CheckStringList("é", "case.txt", false, false) &&
                  NpcConditionCmd.CheckStringList("ALICE", "case.txt", false, true) &&
                  !NpcConditionCmd.CheckStringList("alice", "case.txt", false, true),
                "list comparisons fold ASCII letters only for CompareText and stay ordinal for CompareStr");

            Check(NpcConditionCmd.CheckStringListEx("Alice", "Smith", "ex.txt", false, false) &&
                  NpcConditionCmd.CheckStringListEx("alice", "smith", "ex.txt", false, false) &&
                  NpcConditionCmd.CheckStringListEx("Only", "", "ex.txt", false, false) &&
                  !NpcConditionCmd.CheckStringListEx("Only", "other", "ex.txt", false, false),
                "pair lists split two fields and preserve the legacy empty-second-field behavior");
            Check(NpcConditionCmd.CheckStringListEx("A", "B", "ex.txt", false, false) &&
                  NpcConditionCmd.CheckStringListEx("\u00a0Nbsp", "N\u00a0", "ex.txt", false, false) &&
                  !NpcConditionCmd.CheckStringListEx("Nbsp", "N", "ex.txt", false, false) &&
                  !NpcConditionCmd.CheckStringListEx("A", "B\u001f", "ex.txt", false, false),
                "GetValidStr3_Ex trims whole lines with <= U+0020 and preserves NBSP field text");
            Check(NpcConditionCmd.CheckStringListEx("A\tB", "C", "ex.txt", false, false) &&
                  NpcConditionCmd.CheckStringListEx("Tabbed", "\tName", "ex.txt", false, false) &&
                  !NpcConditionCmd.CheckStringListEx("Tabbed", "Name", "ex.txt", false, false) &&
                  NpcConditionCmd.CheckStringListEx("A", "B", "ex.txt", false, false),
                "GetValidStr3_Ex skips only ordinary spaces before fields and ignores later fields");
            Check(NpcConditionCmd.CheckStringListEx("É", "Value", "ex.txt", false, false) &&
                  !NpcConditionCmd.CheckStringListEx("é", "Value", "ex.txt", false, false) &&
                  NpcConditionCmd.CheckStringListEx("Exact", "Match", Path.Combine(root, "ex.txt"), true, true) &&
                  !NpcConditionCmd.CheckStringListEx("exact", "match", Path.Combine(root, "ex.txt"), true, true),
                "pair comparisons honor ASCII-only CompareText and ordinal CompareStr");
            Check(NpcConditionCmd.CheckStringListEx("NulName", "Pair", "ex.txt", false, false) &&
                  NpcConditionCmd.CheckStringListEx("Al\0ice", "Bob", "ex.txt", false, false),
                "edge NULs are trimmed while embedded NULs remain in pair-list fields");

            Check(NpcConditionCmd.CheckAnsiContainsTextList("dragon", "contains.txt") &&
                  NpcConditionCmd.CheckAnsiContainsTextList("DRAGON", "contains.txt") &&
                  !NpcConditionCmd.CheckAnsiContainsTextList("éclair", "contains.txt") &&
                  NpcConditionCmd.CheckAnsiContainsTextList("ÉCLAIR", "contains.txt") &&
                  NpcConditionCmd.CheckAnsiContainsTextList("\u00a0alpha", "contains.txt") &&
                  !NpcConditionCmd.CheckAnsiContainsTextList("\u0001control", "contains.txt") &&
                  !NpcConditionCmd.CheckAnsiContainsTextList("\0nul", "contains.txt") &&
                  NpcConditionCmd.CheckAnsiContainsTextList("l\0p", "contains.txt") &&
                  !NpcConditionCmd.CheckAnsiContainsTextList("", "contains.txt"),
                "contains-text uses ASCII LowerCase, Delphi Trim, ordinal Pos, and rejects empty needles");

            logs.Clear();
            Check(!NpcConditionCmd.CheckStringList("x", "missing.txt", false, false) &&
                  logs.SequenceEqual(new[] { "file not found => " + environment + "missing.txt" }),
                "missing uncached lists report the resolved concatenated filename");
            logs.Clear();
            Check(!NpcConditionCmd.CheckAnsiContainsTextList("x", "missing-ansi.txt") &&
                  logs.SequenceEqual(new[] { "file not found => " + environment + "missing-ansi.txt" }),
                "missing contains-text lists use the same concatenated filename log");

            const string invalidName = "bad\0name.txt";
            logs.Clear();
            Check(!NpcConditionCmd.CheckStringList("x", invalidName, false, false) &&
                  logs.SequenceEqual(new[] { "file not found => " + environment + invalidName }),
                "an invalid concatenated path logs file not found instead of throwing from normalization");

            var lockedPlain = Path.Combine(root, "locked-plain.txt");
            var lockedContains = Path.Combine(root, "locked-contains.txt");
            WriteUtf8(lockedPlain, "x\n");
            WriteUtf8(lockedContains, "x\n");
            using (var hold = new FileStream(lockedPlain, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                logs.Clear();
                Check(!NpcConditionCmd.CheckStringList("x", lockedPlain, true, false) &&
                      !NpcConditionCmd.CheckStringListEx("x", "y", lockedPlain, true, false) &&
                      logs.SequenceEqual(new[]
                      {
                          "loading fail.... => " + lockedPlain,
                          "loading fail.... => " + lockedPlain
                      }),
                    "uncached list read failures are caught and logged without changing the false result");
            }
            using (var hold = new FileStream(lockedContains, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                logs.Clear();
                Check(!NpcConditionCmd.CheckAnsiContainsTextList("x", "locked-contains.txt") &&
                      logs.SequenceEqual(new[] { "loading fail.... => " + environment + "locked-contains.txt" }),
                    "contains-text load failures are caught and logged the same way");
            }

            NpcConditionCmd.CloseTextFileObjects();
            logs.Clear();
            var createdByCache = Path.Combine(root, "created-by-cache.txt");
            Check(!NpcConditionCmd.CheckCacheStringList("x", createdByCache, true, false) &&
                  File.Exists(createdByCache) && logs.Count == 0 &&
                  !NpcConditionCmd.CheckCacheStringList("x", createdByCache, true, false) && logs.Count == 0,
                "a missing cached list is created once, loaded empty, and does not log file not found");
            var impossibleCache = Path.Combine(root, "missing-dir", "cache.txt");
            logs.Clear();
            Check(!NpcConditionCmd.CheckCacheStringList("x", impossibleCache, true, false) &&
                  logs.SequenceEqual(new[] { "file not found => " + impossibleCache }),
                "a cache file creation failure reports file not found");

            var snapshot = Path.Combine(root, "CACHE.TXT");
            WriteUtf8(snapshot, "Before\n");
            NpcConditionCmd.CloseTextFileObjects();
            Check(NpcConditionCmd.CheckCacheStringList("before", "cache.txt", false, false) &&
                  NpcConditionCmd.CheckCacheStringListEx("Before", "", "cache.txt", false, false),
                "cached lists load snapshots through ASCII-insensitive keys");
            WriteUtf8(snapshot, "After\n");
            logs.Clear();
            Check(NpcConditionCmd.CheckCacheStringList("before", "CACHE.TXT", false, false) &&
                  !NpcConditionCmd.CheckCacheStringList("after", "cache.txT", false, false) &&
                  logs.Count == 0,
                "cached snapshots ignore rewrites and ASCII case variants of the same key");
            NpcConditionCmd.CloseTextFileObjects();
            Check(NpcConditionCmd.CheckCacheStringList("after", "cache.txt", false, false) &&
                  NpcConditionCmd.CheckCacheStringListEx("After", "", "cache.txt", false, false),
                "CloseTextFileObjects clears cached snapshots so changed files reload");

            var upperNonAscii = Path.Combine(root, "É.TXT");
            WriteUtf8(upperNonAscii, "One\n");
            NpcConditionCmd.CloseTextFileObjects();
            Check(NpcConditionCmd.CheckCacheStringList("one", "É.txt", false, false),
                "non-ASCII cache path loads its initial snapshot");
            WriteUtf8(OperatingSystem.IsWindows() ? upperNonAscii : Path.Combine(root, "é.TXT"), "Two\n");
            Check(NpcConditionCmd.CheckCacheStringList("two", "é.txt", false, false) &&
                  NpcConditionCmd.CheckCacheStringList("one", "É.txt", false, false),
                "cache keys fold ASCII only, keeping non-ASCII path variants distinct");

            Check(NpcConditionCmd.CheckCacheStringListEx("NulName", "Pair", "ex.txt", false, false) &&
                  NpcConditionCmd.CheckCacheStringListEx("Al\0ice", "Bob", "ex.txt", false, false),
                "cached pair-list helpers share Trim and GetValidStr3_Ex semantics");

            var lockedCache = Path.Combine(root, "cache-locked.txt");
            WriteUtf8(lockedCache, "x\n");
            NpcConditionCmd.CloseTextFileObjects();
            logs.Clear();
            using (var hold = new FileStream(lockedCache, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var threw = false;
                try
                {
                    _ = NpcConditionCmd.CheckCacheStringList("x", lockedCache, true, false);
                }
                catch (IOException)
                {
                    threw = true;
                }
                Check(threw && logs.Count == 0,
                    "an existing cached-list read failure propagates without a file-not-found log");
            }
        }
        finally
        {
            NpcConditionCmd.CloseTextFileObjects();
            NpcConditionCmd.EnvironmentDirectory = originalDirectory;
            NpcConditionCmd.TextFileEncoding = originalEncoding;
            NpcConditionCmd.LogMessage = originalLog;
            Directory.Delete(root, recursive: true);
        }
    }

    private static void ExpectExpression(RecordingConditionObject target, string expression,
        bool expectedResult, int expectedErrors, params int[] expectedLookups)
    {
        var errors = 0;
        var npc = new TNormNpc { ConditionErrorHandler = (_, _) => errors++ };
        var info = new TQuestConditionInfo { Param1 = 0, Param2 = 1, StringParam1 = expression };
        target.Lookups.Clear();
        var actual = NpcConditionCmd.ConditionOfCheck(npc, target, null, info);
        Check(actual == expectedResult,
            "expression " + Quote(expression) + " result is " + expectedResult);
        Check(errors == expectedErrors,
            "expression " + Quote(expression) + " reports " + expectedErrors + " errors");
        Check(target.Lookups.SequenceEqual(expectedLookups),
            "expression " + Quote(expression) + " looks up the exact ordered indexes");
    }

    private static bool ParseInteger(string text, out int value)
    {
        object?[] arguments = [text, 0];
        var success = (bool)(ParseIntegerMethod.Invoke(null, arguments) ?? false);
        value = arguments[1] is int parsed ? parsed : 0;
        return success;
    }

    private static bool ParseExpression(string text, out List<int> indexes)
    {
        object?[] arguments = [text, null];
        var success = (bool)(ParseExpressionMethod.Invoke(null, arguments) ?? false);
        indexes = arguments[1] as List<int> ?? new List<int>();
        return success;
    }

    private static void WriteUtf8(string path, string text) =>
        File.WriteAllBytes(path, Utf8NoBom.GetBytes(text));

    private static string Quote(string value) =>
        "\"" + value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\0", "\\0", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal) + "\"";

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("FAILED: " + message);
    }
}

internal sealed class RecordingConditionObject : QuestConditionObject
{
    public List<int> Lookups { get; } = new();

    public override int GetQuestFlagStatus(int index)
    {
        Lookups.Add(index);
        return base.GetQuestFlagStatus(index);
    }
}
