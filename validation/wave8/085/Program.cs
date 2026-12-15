using GameOfGeeM2.CSharp.LoginSrv;

Require(GateSetTrimPolicy.Trim(" \t\r\nroute\n\t ") == "route", "ASCII/control whitespace is removed");
Require(GateSetTrimPolicy.Trim("\u00A0route\u00A0") == "\u00A0route\u00A0", "NBSP is retained");
Require(GateSetTrimPolicy.Trim("\u2003route\u2003") == "\u2003route\u2003", "em-space is retained");
Require(GateSetTrimPolicy.Trim(" \u00A0route\u00A0 ") == "\u00A0route\u00A0", "only outer code units <= U+0020 are removed");
Require(GateSetTrimPolicy.Trim("\t\r\n") == string.Empty, "all Delphi whitespace yields empty");

Console.WriteLine("Wave8/085 GateSet trim policy checks passed.");

static void Require(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException("Failed: " + description);
}
