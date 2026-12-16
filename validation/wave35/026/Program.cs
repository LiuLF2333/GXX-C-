using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string iniSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "IniFilesEx.pas"));
string fastIniSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FastIniFile.pas"));
string heroMagicSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uCustomHeroMagic.pas"));
Check(iniSource.Contains("IntStr := '$' + Copy(IntStr, 3, Maxint)", StringComparison.Ordinal) &&
      iniSource.Contains("Result := StrToIntDef(IntStr, Default)", StringComparison.Ordinal) &&
      iniSource.Contains("Result := ReadInteger(Section, Ident, Ord(Default)) <> 0", StringComparison.Ordinal) &&
      iniSource.Contains("Values: array[Boolean] of string = ('0', '1')", StringComparison.Ordinal) &&
      iniSource.Contains("S := Trim(List[I])", StringComparison.Ordinal) &&
      iniSource.Contains("Trim(Copy(S, 1, J-1))", StringComparison.Ordinal) &&
      iniSource.Contains("Trim(Copy(S, J+1, MaxInt))", StringComparison.Ordinal),
    "Delphi TMemIniFileEx trims lines, keys, and values before integer reads");
Check(fastIniSource.Contains("while (Start^ in [#1..' '])", StringComparison.Ordinal) &&
      fastIniSource.Contains("while (C^ in [#1..' '])", StringComparison.Ordinal) &&
      fastIniSource.Contains("function TFastIniFile.ReadString", StringComparison.Ordinal) &&
      heroMagicSource.Contains("IniFile: TFastIniFile", StringComparison.Ordinal),
    "uCustomHeroMagic uses the separate FastIniFile parser with its own control-space trimming");

string root = Path.Combine(Path.GetTempPath(), "wave35-custom-magic-integers-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    string path = Path.Combine(root, "IntegerFormats.ini");
    File.WriteAllText(path, """
        [Values]
        DollarHex=$10
        SignedDollar=  -$10
        LowerPrefix=0x10
        UpperPrefix=0XFF
        ShortPrefix=x2A
        SignedPrefix=-0x10
        AllBits=$FFFFFFFF
        SignedAllBits=-$FFFFFFFF
        SignedMinimum=-$80000000
        Overflow=$100000000
        Invalid=$XYZ
        BoolHex=-$1
        BoolZero=0
        BoolWordTrue=True
        BoolWordFalse=False
        BoolMalformed=oops
        """, new UTF8Encoding(false));

    MagicIniDocument values = MagicIniDocument.Load(path, new UTF8Encoding(false));
    Check(values.GetInteger("Values", "DollarHex") == 16, "Delphi dollar-prefixed hex is parsed");
    Check(values.GetInteger("Values", "SignedDollar") == -16, "signed dollar-prefixed hex is parsed");
    Check(values.GetInteger("Values", "LowerPrefix") == 16 && values.GetInteger("Values", "UpperPrefix") == 255,
        "Delphi 0x and 0X hex prefixes are parsed");
    Check(values.GetInteger("Values", "ShortPrefix") == 42 && values.GetInteger("Values", "SignedPrefix") == -16,
        "Delphi x prefix and signed 0x forms are parsed");
    Check(values.GetInteger("Values", "AllBits") == -1 && values.GetInteger("Values", "SignedAllBits") == 1,
        "hex values preserve Delphi 32-bit signed and unchecked-negation semantics");
    Check(values.GetInteger("Values", "SignedMinimum") == int.MinValue,
        "negating the minimum hexadecimal integer preserves Int32.MinValue");
    Check(values.GetInteger("Values", "Overflow", 73) == 73 && values.GetInteger("Values", "Invalid", 74) == 74,
        "out-of-range and malformed hex values retain the requested fallback");
    Check(values.GetBoolean("Values", "BoolHex"), "ReadBool treats a nonzero parsed integer as true");
    Check(!values.GetBoolean("Values", "BoolZero", true), "ReadBool treats zero as false");
    Check(values.GetBoolean("Values", "BoolWordTrue") && !values.GetBoolean("Values", "BoolWordFalse", true),
        "the managed editor's textual Boolean representation remains readable");
    Check(values.GetBoolean("Values", "BoolMalformed", true), "malformed Boolean input retains the supplied default");

    values.SetString("Values", "DirectLeadingSpace", " 16");
    values.SetString("Values", "DirectLeadingTab", "\t16");
    values.SetString("Values", "DirectTrailingSpace", "16 ");
    values.SetString("Values", "DirectNbsp", "\u00A016");
    values.SetString("Values", "DirectSpaceBeforeSign", " +$10");
    values.SetString("Values", "DirectSpaceAfterSign", "+ $10");
    values.SetString("Values", "DirectTrailingNul", "$10\0");
    values.SetString("Values", "DirectDecimal", "123");
    Check(values.GetInteger("Values", "DirectLeadingSpace", 90) == 16,
        "direct StrToIntDef-compatible parsing accepts leading ordinary spaces");
    Check(values.GetInteger("Values", "DirectSpaceBeforeSign") == 16 &&
          values.GetInteger("Values", "DirectSpaceAfterSign", 91) == 91,
        "spaces before a sign are accepted but spaces after a sign are rejected");
    Check(values.GetInteger("Values", "DirectLeadingTab", 92) == 92 &&
          values.GetInteger("Values", "DirectTrailingSpace", 93) == 93 &&
          values.GetInteger("Values", "DirectNbsp", 96) == 96,
        "direct integer parsing rejects tabs, NBSP, and trailing spaces");
    Check(values.GetInteger("Values", "DirectDecimal") == 123,
        "unprefixed integer digits retain decimal parsing");
    Check(values.GetInteger("Values", "DirectTrailingNul") == 16,
        "integer parsing stops at Delphi's PChar terminator");

    string whitespacePath = Path.Combine(root, "Whitespace.ini");
    string nbsp = "\u00A0";
    string emSpace = "\u2003";
    File.WriteAllText(whitespacePath,
        " \t[ Values ]\t\r\n" +
        " \tAsciiControlTrim\t = \t$10\t \r\n" +
        "NonBreakingValue=" + nbsp + "$10" + nbsp + "\r\n" +
        "EmSpaceValue=" + emSpace + "16" + emSpace + "\r\n" +
        nbsp + "[NotASection]" + nbsp + "\r\n" +
        "\u00A0SpacedKey\u00A0=5\r\n" +
        "AfterUnrecognizedSection=7\r\n", new UTF8Encoding(false));
    MagicIniDocument whitespace = MagicIniDocument.Load(whitespacePath, new UTF8Encoding(false));
    Check(whitespace.GetInteger("Values", "AsciiControlTrim") == 16,
        "INI loading removes edge control characters through U+0020");
    Check(whitespace.GetInteger("Values", "NonBreakingValue", 94) == 94 &&
          whitespace.GetInteger("Values", "EmSpaceValue", 95) == 95,
        "INI trimming preserves NBSP and other Unicode spacing characters");
    Check(!whitespace.Sections.Contains("NotASection", StringComparer.OrdinalIgnoreCase) &&
          whitespace.GetInteger("Values", nbsp + "SpacedKey" + nbsp) == 5 &&
          whitespace.GetInteger("Values", "AfterUnrecognizedSection") == 7,
        "NBSP around a line or identifier is not removed by Delphi-compatible Trim");
}
finally
{
    Directory.Delete(root, recursive: true);
}

Console.WriteLine("CustomMagic integer and boolean Delphi parity checks passed.");
