using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string delphiIni = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "IniFilesEx.pas"));
string delphiUnit = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uCustomMonsterUtils.pas"));
Check(delphiIni.Contains("IntStr := '$' + Copy(IntStr, 3, Maxint)", StringComparison.Ordinal) &&
      delphiIni.Contains("Result := StrToIntDef(IntStr, Default)", StringComparison.Ordinal) &&
      delphiUnit.Contains("IniFile.ReadInteger", StringComparison.Ordinal),
    "the owned source reads integer values through TIniFileEx.ReadInteger and StrToIntDef");

var ini = new MonsterIniDocument();
string[] keys =
[
    "Dollar", "PlusDollar", "MinusDollar", "Lower0x", "Upper0x", "ShortX", "UpperX", "Signed0x",
    "HighBits", "NegHighBits", "MinBits", "SpaceBefore", "Decimal", "DecimalMinimum", "TrailingSpace",
    "DecimalOverflow", "HexOverflow", "MissingDigits", "Malformed", "BooleanHex"
];
string[] values =
[
    "$10", "+$10", "-$10", "0x10", "0XFF", "x2A", "X2A", "-0x10",
    "$FFFFFFFF", "-$FFFFFFFF", "-$80000000", "  -$10", "  +12", "-2147483648", "-12 ",
    "2147483648", "$100000000", "0x", "$XYZ", "-$1"
];
for (int index = 0; index < keys.Length; index++)
    ini.WriteString("Formats", keys[index], values[index]);

Check(ini.ReadInt32("Formats", "Dollar") == 16 && ini.ReadInt32("Formats", "PlusDollar") == 16 &&
      ini.ReadInt32("Formats", "MinusDollar") == -16, "signed dollar hexadecimal values are parsed");
Check(ini.ReadInt32("Formats", "Lower0x") == 16 && ini.ReadInt32("Formats", "Upper0x") == 255 &&
      ini.ReadInt32("Formats", "ShortX") == 42 && ini.ReadInt32("Formats", "UpperX") == 42 &&
      ini.ReadInt32("Formats", "Signed0x") == -16, "Delphi 0x, x, and signed prefixes are parsed");
Check(ini.ReadInt32("Formats", "HighBits") == -1 && ini.ReadInt32("Formats", "NegHighBits") == 1 &&
      ini.ReadInt32("Formats", "MinBits") == int.MinValue, "hexadecimal values preserve Delphi Int32 bit-pattern/sign behavior");
Check(ini.ReadInt32("Formats", "SpaceBefore") == -16 && ini.ReadInt32("Formats", "Decimal") == 12 &&
      ini.ReadInt32("Formats", "DecimalMinimum") == int.MinValue, "leading Delphi whitespace and decimal boundaries are preserved");
Check(ini.ReadInt32("Formats", "TrailingSpace", 73) == 73 &&
      ini.ReadInt32("Formats", "DecimalOverflow", 74) == 74 &&
      ini.ReadInt32("Formats", "HexOverflow", 75) == 75 &&
      ini.ReadInt32("Formats", "MissingDigits", 76) == 76 &&
      ini.ReadInt32("Formats", "Malformed", 77) == 77, "invalid inputs and overflow retain the caller fallback");
Check(ini.ReadBoolean("Formats", "BooleanHex") && ini.ReadBoolean("Formats", "MissingDigits", fallback: true),
    "boolean reads share Delphi integer parsing and retain their fallback");

Console.WriteLine("Custom monster Delphi integer formats and boundaries passed.");
