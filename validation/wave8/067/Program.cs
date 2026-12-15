using GameOfGeeM2.CSharp.M2Engine.RecoveredHandlers;
using GameOfGeeM2.CSharp.M2Engine.Forms;

Check(Wave8_067_ItemDropLogIntegerPolicy.Parse("  $10\t") == 16, "Delphi control/ASCII whitespace is trimmed and hex is parsed");
Check(Wave8_067_ItemDropLogIntegerPolicy.Parse("+12") == 12, "signed decimal input");
Check(Wave8_067_ItemDropLogIntegerPolicy.Parse("invalid", 7) == 7, "invalid input uses StrToIntDef default");
Check(Wave8_067_ItemDropLogIntegerPolicy.Parse("\u00A0$10", 7) == 7, "NBSP is not Delphi SysUtils.Trim whitespace");
Check(Wave8_067_ItemDropLogIntegerPolicy.Parse("\u2003$10", 7) == 7, "em space is not Delphi SysUtils.Trim whitespace");

// The production parser follows SysUtils.Trim and leaves Unicode separators intact.
Check(ItemDropLogParser.ParseDelphiIntegerDefault("\u00A0$10") == 0, "production parser preserves NBSP");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("\u2003$10") == 0, "production parser preserves em space");

Console.WriteLine("Wave8/067 item-drop integer compatibility checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
