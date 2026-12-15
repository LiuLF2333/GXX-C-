using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

Check(Wave8_034_DelphiTrimPolicy.Trim(" \t\r\n\0x\0\n\r\t ") == "x",
    "Delphi trims code units through U+0020 at both boundaries");
Check(Wave8_034_DelphiTrimPolicy.Trim("\u00A0x\u00A0") == "\u00A0x\u00A0",
    "Delphi preserves non-breaking space boundaries");
Check(Wave8_034_DelphiTrimPolicy.Trim("x\u2003") == "x\u2003",
    "Delphi preserves em-space boundaries");
Check(Wave8_034_DelphiTrimPolicy.Trim("a b") == "a b",
    "interior spaces remain untouched");
Check(Wave8_034_DelphiTrimPolicy.Trim(" \r\n") == string.Empty,
    "all-trim text becomes empty");

Console.WriteLine("Wave8/034 Delphi Trim policy checks passed.");
