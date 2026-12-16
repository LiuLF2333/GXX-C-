using GameOfGeeM2.CSharp.M2Engine.Forms;

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GroupItemSkillPowerConfig.pas"));
Check(source.Contains("StrToIntDef(Trim(StringGridSkillPower.Cells[1, I + 1]), 0)", StringComparison.Ordinal),
    "Delphi commits trimmed StrToIntDef values with zero as the invalid-input fallback");
Check(source.Contains("SelAttackSkillPercent[I + 1]", StringComparison.Ordinal) &&
      source.Contains("SelDefenseSkillPercent[I + 1]", StringComparison.Ordinal),
    "Delphi writes both one-based byte arrays on confirmation");

var cases = new (string? Text, int Expected, string Description)[]
{
    ("16", 16, "decimal integer"),
    ("  +16\t", 16, "ASCII control whitespace trimmed by Delphi Trim"),
    ("$10", 16, "Delphi dollar-prefixed hexadecimal"),
    ("0x10", 16, "C-style hexadecimal with 0x prefix"),
    ("x10", 16, "Delphi-compatible short x hexadecimal prefix"),
    ("-0x10", -16, "signed C-style hexadecimal"),
    ("+xFF", 255, "signed short x hexadecimal"),
    ("-$80000000", int.MinValue, "negative hexadecimal minimum integer"),
    ("-$FFFFFFFF", 1, "unchecked negative 32-bit hexadecimal conversion"),
    ("$FFFFFFFF", -1, "hexadecimal bit pattern interpreted as signed Integer"),
    ("0$10", 0, "Delphi's documented disallowed 0-dollar prefix uses default"),
    ("\u00a016\u00a0", 0, "NBSP survives Delphi Trim and is rejected"),
    ("2147483648", 0, "decimal value outside Int32 returns default"),
    (null, 0, "null text returns default")
};
foreach ((string? text, int expected, string description) in cases)
{
    int actual = GroupItemSkillPowerConfigForm.ParseDelphiIntegerOrZero(text);
    Check(actual == expected, $"{description}: expected {expected}, received {actual}");
}

Console.WriteLine("Group item skill-power integer parsing Delphi parity checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
