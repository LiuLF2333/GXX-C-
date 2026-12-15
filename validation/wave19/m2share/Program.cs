using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Share.pas"));
Check(pascal.Contains("sText := Trim(sText)", StringComparison.Ordinal), "Pascal variable helpers use SysUtils.Trim");

Check(M2ShareHelpers.GetVariableNumber(" \tP1\r") == 1, "ASCII control whitespace remains trimmed");
Check(M2ShareHelpers.GetVariableNumber("\u00A0P1") == -1, "NBSP prefix is retained by Delphi Trim");
Check(M2ShareHelpers.GetVariableNumber("P1\u00A0") == -1, "NBSP suffix is retained and invalidates integer parse");

char variableName = '\0';
int variableIndex = -99;
Check(!M2ShareHelpers.TryExtractVariable("\u00A0P1", ref variableName, ref variableIndex),
    "NBSP-prefixed input is not normalized to a built-in variable");
Check(variableName == '\u00A0' && variableIndex == -1,
    "ExtractVar retains Delphi's first-character and parse side effects for NBSP input");

variableName = '\0';
variableIndex = -99;
Check(!M2ShareHelpers.TryExtractVariable("P1\u00A0", ref variableName, ref variableIndex),
    "NBSP-suffixed index is rejected");
Check(variableName == 'P' && variableIndex == -1, "failed suffix parse preserves Delphi out-parameter values");

Console.WriteLine("M2Share Delphi Trim compatibility checks passed.");
