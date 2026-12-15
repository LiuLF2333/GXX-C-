using GameOfGeeM2.CSharp.M2Engine.RecoveredHandlers;

Check(Wave8_033_DelphiTrimPolicy.Trim(" \t\r\n 42 \r\n") == "42", "Delphi trim removes ASCII control and space characters at both ends");
Check(Wave8_033_DelphiTrimPolicy.Trim("\u00A042\u00A0") == "\u00A042\u00A0", "Delphi trim preserves non-breaking spaces");
Check(Wave8_033_DelphiTrimPolicy.Trim("\u200342\u2003") == "\u200342\u2003", "Delphi trim preserves Unicode em spaces");
Check(Wave8_033_DelphiTrimPolicy.Trim("\u0000x\u001Fx") == "x\u001Fx", "Delphi trim removes only the leading NUL, not interior control characters");
Check(Wave8_033_DelphiTrimPolicy.Trim(null) == string.Empty, "null input maps to empty text at the host boundary");
Console.WriteLine("Wave8/033 Delphi Trim checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
