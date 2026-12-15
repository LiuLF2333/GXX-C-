using System.Reflection;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var method = typeof(TAntiPlugDownThread).GetMethod("ParseIni", BindingFlags.NonPublic | BindingFlags.Static)!;
var result = (IReadOnlyDictionary<(string Section, string Key), string>)method.Invoke(null,
    new object[] { "  [file]  \r\n md5 =  ABC  \r\n file = \u00A0https://host/file\u00A0\r\n #flag = kept\r\n ;ignored = no\r\n" })!;
Check(result[("file", "md5")] == "ABC", "ASCII INI spaces were not trimmed");
Check(result[("file", "file")] == "\u00A0https://host/file\u00A0", "Delphi Trim must preserve NBSP in URL values");
Check(result[("file", "#flag")] == "kept", "Delphi INI parser must retain leading '#' keys");
Check(!result.ContainsKey(("file", ";ignored")), "semicolon comments must be ignored");
Console.WriteLine("RunGate INI trim checks passed.");
