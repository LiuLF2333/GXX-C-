using GameOfGeeM2.CSharp.LoginGate;

string appPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiAppMain.pas"));
string miscPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiMisc.pas"));
Check(appPas.Contains("nSock := Misc.AnsiStrToVal(pTRBuf, nPos);", StringComparison.Ordinal),
    "Delphi game-server parser uses the LoginGate decimal helper for session identifiers");
Check(miscPas.Contains("while ((c >= '0') and (c <= '9')) do", StringComparison.Ordinal) &&
      miscPas.Contains("total := 10 * total + (Byte(c) - Byte('0'));", StringComparison.Ordinal),
    "Delphi helper consumes only leading digits and accumulates in a 32-bit integer");

Check(Parse("123x", 123, 3), "decimal prefix stops before the first non-digit");
Check(Parse("-123", 0, 0), "leading minus is not consumed as a sign");
Check(Parse("+123", 0, 0), "leading plus is not consumed as a sign");
Check(Parse(" 123", 0, 0), "leading whitespace is not skipped");
Check(Parse("2147483648", int.MinValue, 10), "decimal overflow wraps in Delphi's 32-bit accumulator");
Check(Parse("", 0, 0), "empty input yields zero and consumes no bytes");

Console.WriteLine("LoginGate AppMain Release checks passed.");

static bool Parse(string text, int expectedValue, int expectedConsumed)
{
    int value = AppMain.ParseLegacyInteger(System.Text.Encoding.ASCII.GetBytes(text), out int consumed);
    if (value != expectedValue || consumed != expectedConsumed)
        throw new InvalidOperationException($"FAILED: {text}: got {value}/{consumed}, expected {expectedValue}/{expectedConsumed}");
    return true;
}

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + description);
}
