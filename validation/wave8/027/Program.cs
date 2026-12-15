using GameOfGeeM2.CSharp.RunGateNewIocp2;
using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(Wave8_027_HitIntervalIntegerPolicy.StrToIntDefZero("$10") == 16,
    "Delphi StrToIntDef parses dollar-prefixed hexadecimal input.");
Check(Wave8_027_HitIntervalIntegerPolicy.StrToIntDefZero("  +$2A  ") == 42,
    "surrounding whitespace and a positive sign are accepted.");
Check(Wave8_027_HitIntervalIntegerPolicy.StrToIntDefZero("-$10") == -16,
    "a negative sign is applied to hexadecimal input.");
Check(Wave8_027_HitIntervalIntegerPolicy.StrToIntDefZero(" 21 ") == 21,
    "decimal integer input remains supported.");
Check(Wave8_027_HitIntervalIntegerPolicy.StrToIntDefZero("$GG") == 0
    && Wave8_027_HitIntervalIntegerPolicy.StrToIntDefZero("") == 0
    && Wave8_027_HitIntervalIntegerPolicy.StrToIntDefZero(null) == 0,
    "invalid input maps to StrToIntDef's zero default.");

var host = new TestHost();
Check(!HitIntervalRules.TryApply(["$10"], host, out int invalidIndex)
    && invalidIndex == 0 && host.Values[0] == 0,
    "the current integrated handler parser does not yet share the Delphi hex behavior.");

Console.WriteLine("Wave8/027 hit-interval integer policy checks passed.");

sealed class TestHost : IHitIntervalHost
{
    public uint[] Values { get; } = new uint[1];
    public int Count => Values.Length;
    public string IniFileName => "hit.ini";
    public uint GetInterval(int index) => Values[index];
    public void SetInterval(int index, uint value) => Values[index] = value;
    public void WriteInteger(string fileName, string section, string key, int value) { }
    public void ShowInvalidValue(string message, string title) { }
}
