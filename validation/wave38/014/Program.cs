using System.Reflection;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var parseIntegerMethod = typeof(GroupItems).GetMethod(
    "ParseInteger", BindingFlags.NonPublic | BindingFlags.Static)
    ?? throw new InvalidOperationException("FAILED: GroupItems.ParseInteger was not found");

int ParseInteger(string text)
{
    var value = parseIntegerMethod.Invoke(null, new object[] { text, -7 });
    return (int)(value ?? throw new InvalidOperationException("FAILED: GroupItems.ParseInteger returned null"));
}

var splitDelimitedMethod = typeof(GroupItems).GetMethod(
    "SplitDelimited", BindingFlags.NonPublic | BindingFlags.Static)
    ?? throw new InvalidOperationException("FAILED: GroupItems.SplitDelimited was not found");

List<string> SplitDelimited(string text)
{
    var value = splitDelimitedMethod.Invoke(null, new object[] { text });
    return (List<string>)(value ?? throw new InvalidOperationException(
        "FAILED: GroupItems.SplitDelimited returned null"));
}

var fillIntegersMethod = typeof(GroupItems).GetMethod(
    "FillIntegers", BindingFlags.NonPublic | BindingFlags.Static)
    ?? throw new InvalidOperationException("FAILED: GroupItems.FillIntegers was not found");

void FillIntegers(int[] destination, string text) =>
    fillIntegersMethod.Invoke(null, new object[] { destination, text });

var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GroupItems.pas"));
var common = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "HUtil32.pas"));
Check(source.Contains("nIndex := StrToIntDef(sIndex, -1)", StringComparison.Ordinal) &&
      source.Contains("nCount := StrToIntDef(sCount, -1)", StringComparison.Ordinal) &&
      source.Contains("ExtractStrings(['|'], [], PChar(Trim(sItemNames)), TempList)", StringComparison.Ordinal) &&
      source.Contains("TrimStringList(TempList)", StringComparison.Ordinal) &&
      source.Contains("ExtractStrings(['|'], [], PChar(Trim(sBooleans)), TempList)", StringComparison.Ordinal) &&
      source.Contains("GroupItem.FLD_FLAG[II] := TempList.Strings[II] = '1'", StringComparison.Ordinal),
    "Delphi source anchors all field trims, list cleanup, and exact flag comparison");
Check(source.Contains("ExtractStrings(['|'], [], PChar(Trim(sRateValues)), TempList)", StringComparison.Ordinal) &&
      source.Contains("GroupItem.FLD_RATE[II] := StrToIntDef(TempList.Strings[II], 0)", StringComparison.Ordinal) &&
      source.Contains("ExtractStrings(['|'], [], PChar(Trim(sValues)), TempList)", StringComparison.Ordinal) &&
      source.Contains("GroupItem.FLD_VALUE[II] := StrToIntDef(TempList.Strings[II], 0)", StringComparison.Ordinal),
    "Delphi source anchors rate/value trimming and StrToIntDef conversions");
Check(common.Contains("while (I <= L) and ((S[I] <= ' ') or (not CharInSet(S[I], TextChars))) do", StringComparison.Ordinal) &&
      common.Contains("while (I <= L) and ((S[I] <= ' ') or (not CharInSet(string(S[I])[1], TextChars))) do", StringComparison.Ordinal),
    "Common trim helpers also use the <= U+0020 condition");

Check(ParseInteger("42") == 42 && ParseInteger("  +42") == 42,
    "StrToIntDef accepts signed decimal text and leading ordinary spaces");
Check(ParseInteger("42 ") == -7 && ParseInteger("42\t") == -7 && ParseInteger("\t42") == -7 &&
      ParseInteger("$10 ") == -7 && ParseInteger("0x10\t") == -7,
    "StrToIntDef rejects trailing whitespace and leading tabs without trimming");
Check(ParseInteger("\u00a042") == -7 && ParseInteger("42\u2003") == -7,
    "StrToIntDef preserves wider Unicode whitespace at numeric edges");
Check(ParseInteger("10\0ignored") == 10,
    "Delphi _ValLong stops at an embedded NUL after valid digits");
Check(ParseInteger("$2A") == 42 && ParseInteger("0x2A") == 42 && ParseInteger("0X2A") == 42 &&
      ParseInteger("x2A") == 42 && ParseInteger("X2a") == 42,
    "StrToIntDef accepts Delphi, C-style, and bare hexadecimal prefixes");
Check(ParseInteger("+$10") == 16 && ParseInteger("+0x10") == 16 && ParseInteger("-0X10") == -16 &&
      ParseInteger("+X10") == 16 && ParseInteger("  -x10") == -16 &&
      ParseInteger("-$80000000") == int.MinValue && ParseInteger("-$FFFFFFFF") == 1,
    "StrToIntDef applies the sign before hexadecimal parsing with unchecked 32-bit negation");
Check(ParseInteger("$80000000") == int.MinValue && ParseInteger("$FFFFFFFF") == -1 &&
      ParseInteger("$0000000000000001") == 1 && ParseInteger("$100000000") == -7,
    "StrToIntDef accepts 32-bit hexadecimal bit patterns and falls back on wider values");
Check(ParseInteger("2147483647") == int.MaxValue &&
      ParseInteger("-2147483648") == int.MinValue,
    "StrToIntDef accepts signed decimal Int32 boundaries");
Check(ParseInteger("2147483648") == -7 && ParseInteger("-2147483649") == -7,
    "StrToIntDef returns the fallback on decimal Int32 overflow, unlike Str_ToInt narrowing");
Check(ParseInteger("0$2A") == -7 && ParseInteger("$") == -7 && ParseInteger("0x") == -7 &&
      ParseInteger("x") == -7 && ParseInteger("++1") == -7 &&
      ParseInteger("+") == -7 && ParseInteger("-") == -7 && ParseInteger("   ") == -7,
    "StrToIntDef rejects malformed prefixes and doubled signs");

Check(SplitDelimited("alpha|beta||gamma|").SequenceEqual(new[] { "alpha", "beta", "gamma" }),
    "ExtractStrings splits on pipes and skips empty fields");
Check(SplitDelimited("alpha\r\nbeta\rgamma\n").SequenceEqual(new[] { "alpha", "beta", "gamma" }),
    "ExtractStrings treats CR, LF, and CRLF as whitespace and separators");
Check(SplitDelimited("\"alpha|beta\"|'gamma|delta'|epsilon")
        .SequenceEqual(new[] { "\"alpha|beta\"", "'gamma|delta'", "epsilon" }),
    "ExtractStrings quotes protect pipes and remain in emitted tokens");
Check(SplitDelimited("\"alpha\r\nbeta\"|gamma")
        .SequenceEqual(new[] { "\"alpha\r\nbeta\"", "gamma" }),
    "ExtractStrings quotes protect embedded CR/LF and remain in tokens");
Check(SplitDelimited("\"alpha|beta|gamma")
        .SequenceEqual(new[] { "\"alpha|beta|gamma" }),
    "an unclosed quote protects the remainder and still emits the retained opening quote");
Check(SplitDelimited("\"alpha 'nested' |beta\"|tail")
        .SequenceEqual(new[] { "\"alpha 'nested' |beta\"", "tail" }),
    "an opposite quote character inside an active quoted span remains ordinary text");
Check(SplitDelimited("ab\"cd|ef\"gh|z")
        .SequenceEqual(new[] { "ab\"cd|ef\"gh", "z" }),
    "quotes can open and close in the middle of a token while protecting pipes");
Check(SplitDelimited("alpha\0|beta").SequenceEqual(new[] { "alpha" }) &&
      SplitDelimited("\0alpha|beta").Count == 0,
    "ExtractStrings stops at PChar NUL termination");

var directIntegers = new int[5];
FillIntegers(directIntegers, "1|   |2|\"3|4\"|5");
Check(directIntegers.SequenceEqual(new[] { 1, 0, 2, 0, 5 }),
    "FillIntegers does not call TrimStringList; blank tokens stay in position and parse to zero");
directIntegers = new int[4];
FillIntegers(directIntegers, "1\r\n2|3\r4");
Check(directIntegers.SequenceEqual(new[] { 1, 2, 3, 4 }),
    "FillIntegers applies ExtractStrings CR/LF separators");

var root = Path.Combine(Path.GetTempPath(), "wave38-014-groupitems-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var zeros = string.Join('|', Enumerable.Repeat("0", 40));
    const string leadingNbsp = "\u00a0" + "1|0";
    const string trailingEmSpace = "0|1" + "\u2003";
    const string controlEdges = "\u0000\u0001" + "1|0" + "\u001f";
    const string preservedNames =
        "\u001fSword|\u00a0Shield\u00a0|\u000bTrimEdge\u001f|\u00a0|\u001f|Shield";
    const string extractNames =
        "\u001fSword|\u000bTrimEdge\u001f|\"Quoted|Name\"|\u00a0|\u001f|Shield|\0Ignored";
    const string extractFlags = "1|\"1|0\"|1\0|0";
    var extractRates = string.Join('|', new[] { "1", "\u000b", "7", "\"2|8\"", "9\0|11" });
    var extractValues = string.Join('|', new[] { "4", "\u000b", "5", "\"6|7\"", "8" });
    var rates = string.Join('|', new[]
    {
        "\u00a099", "$2A", "0x2A", "X2A", "+$10", "-$10", "$80000000", "$FFFFFFFF", "-$FFFFFFFF",
        "-$80000000", "$100000000", "2147483647", "2147483648", "-2147483648", "-2147483649",
        "0$2A", "$", "0x", "x", "++1", "$00000001", "00000000000000001", "1\u001f", "\u001f1"
    });
    var values = string.Join('|', new[]
    {
        "\u001f$10", "\u00a010", "10\u00a0", "\u000b2", "2\u000b", "\u001f3", "3\u001f", "4",
        "\u00a05", "6\u2003", "\u000b7", "7\u000b", "8"
    });
    var lines = new[]
    {
        $"1\t1\tBaseline\tTarget\t1|0|1\t{zeros}\t{zeros}\tHint",
        $"2\t1\tLeadingNbsp\tTarget\t{leadingNbsp}\t{zeros}\t{zeros}\tHint",
        $"3\t1\tTrailingEmSpace\tTarget\t{trailingEmSpace}\t{zeros}\t{zeros}\tHint",
        $"4\t1\tControlEdges\tTarget\t{controlEdges}\t{zeros}\t{zeros}\tHint",
        $"5\t1\tNameEdges\t{preservedNames}\t1|0\t{zeros}\t{zeros}\tHint",
        $"0x2A\t-$FFFFFFFF\tFormats\tSword|Shield\t1|0|1\t{rates}\t{values}\tHint",
        $"9\t1\tExtractStrings\t{extractNames}\t{extractFlags}\t{extractRates}\t{extractValues}\tHint",
        $"\u00a042\t1\tSkipNbspIndex\tTarget\t0\t{zeros}\t{zeros}\tHint",
        $"7\t\u000b2\tSkipVerticalTabCount\tTarget\t0\t{zeros}\t{zeros}\tHint"
    };
    File.WriteAllLines(Path.Combine(root, "GroupItemList.txt"), lines, new UTF8Encoding(false));

    var groups = new GroupItems(new Host(root));
    groups.LoadFromFile();
    Check(groups.Count == 7, "valid trim and numeric cases load while invalid index/count values are skipped");

    var baseline = groups[0].Flags;
    Check(baseline[0] && !baseline[1] && baseline[2] && !baseline[3],
        "ordinary exact flag tokens keep their values");

    var leading = groups[1].Flags;
    Check(!leading[0] && !leading[1],
        "Delphi Trim preserves leading NBSP, so the first token is not exactly \"1\"");

    var trailing = groups[2].Flags;
    Check(!trailing[0] && !trailing[1],
        "Delphi Trim preserves trailing EM SPACE, so the second token is not exactly \"1\"");

    var controls = groups[3].Flags;
    Check(controls[0] && !controls[1],
        "Delphi Trim removes edge code units through U+0020");

    var names = groups[4].ItemNames;
    Check(names.Count == 5 && names[0] == "Sword" && names[1] == "\u00a0Shield\u00a0" &&
          names[2] == "\u000bTrimEdge\u001f" && names[3] == "\u00a0" && names[4] == "Shield",
        "TrimStringList removes only trimmed-empty names and preserves surviving token text");

    Check(groups[5].Index == 42 && groups[5].RequiredCount == 1,
        "index and count use StrToIntDef hexadecimal prefixes and unchecked sign");
    var expectedRates = new[]
    {
        0, 42, 42, 42, 16, -16, int.MinValue, -1, 1,
        int.MinValue, 0, int.MaxValue, 0, int.MinValue, 0,
        0, 0, 0, 0, 0, 1, 1, 0, 0
    };
    Check(groups[5].Rates.Take(expectedRates.Length).SequenceEqual(expectedRates) &&
          groups[5].Rates.Skip(expectedRates.Length).All(value => value == 0),
        "rate tokens use whole-field Delphi trim and StrToIntDef without per-token trimming");
    var expectedValues = new[]
    {
        16, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 8
    };
    Check(groups[5].Values.Take(expectedValues.Length).SequenceEqual(expectedValues) &&
          groups[5].Values.Skip(expectedValues.Length).All(value => value == 0),
        "value tokens trim only the complete field and reject wider whitespace at token edges");

    var extractedFlags = groups[6].Flags;
    Check(extractedFlags[0] && !extractedFlags[1] && extractedFlags[2] &&
          !extractedFlags[3] && !extractedFlags[4],
        "flags use ExtractStrings quote protection and stop at an embedded NUL");
    var extractedNames = groups[6].ItemNames;
    Check(extractedNames.SequenceEqual(new[]
        {
            "Sword", "\u000bTrimEdge\u001f", "\"Quoted|Name\"", "\u00a0", "Shield"
        }),
        "named fields preserve quotes and trimmed-edge token text while deleting trim-empty tokens and NUL tails");
    Check(groups[6].Rates.Take(5).SequenceEqual(new[] { 1, 0, 7, 0, 9 }) &&
          groups[6].Rates.Skip(5).All(value => value == 0),
        "FillIntegers keeps blank tokens as zero, protects quoted pipes, and stops at NUL");
    Check(groups[6].Values.Take(5).SequenceEqual(new[] { 4, 0, 5, 0, 8 }) &&
          groups[6].Values.Skip(5).All(value => value == 0),
        "value fields use the same ExtractStrings integer-token rules");
}
finally
{
    Directory.Delete(root, recursive: true);
}

Console.WriteLine("Wave 38/014 GroupItems trim and StrToIntDef parity checks passed.");

sealed class Host(string environmentDirectory) : IGroupItemsHost
{
    public string EnvironmentDirectory { get; } = environmentDirectory;
    public bool SupportsRenamedItems => false;
    public bool JewelryCalculatesGroupAbilities => false;
    public Encoding TextEncoding => new UTF8Encoding(false);
    public GroupStandardItem? GetStandardItem(int index) => null;
    public bool IsValidSkillPowerItem(int skillId) => false;
    public int ReadSkillPowerPercent(string filePath, string section, string key, int defaultValue) => defaultValue;
    public void WriteSkillPowerPercent(string filePath, string section, string key, int value) { }
}
