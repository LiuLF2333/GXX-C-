using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var font = new FakeTLabelFont { Style = (byte)(RecoveredFontStyles.Bold | RecoveredFontStyles.Italic) };
TFrmMainLbl3MouseEnter.Execute(font);
if (font.Style != 0x07) throw new Exception($"Expected bold+italic+underline (0x07), got 0x{font.Style:X2}.");

TFrmMainLbl3MouseEnter.Execute(font);
if (font.Style != 0x07) throw new Exception("Mouse enter should be idempotent.");

font.Style = (byte)(RecoveredFontStyles.StrikeOut | RecoveredFontStyles.Underline);
TFrmMainLbl3MouseEnter.Execute(font);
if (font.Style != 0x0C) throw new Exception("Existing underline and strikeout must be preserved.");

var untouched = new FakeTLabelFont { Style = 0xF8 };
TFrmMainLbl3MouseEnter.Execute(untouched);
if (untouched.Style != 0xFC) throw new Exception("Unrelated bits must remain untouched.");

try
{
    TFrmMainLbl3MouseEnter.Execute(null!);
    throw new Exception("Null label adapter should fail.");
}
catch (ArgumentNullException) { }

Console.WriteLine("Recovered lbl3MouseEnter behavior checks passed.");

sealed class FakeTLabelFont : IRecoveredTLabelFont
{
    public byte Style { get; set; }
}
