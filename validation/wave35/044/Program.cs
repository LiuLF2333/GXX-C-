using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new FakeHost([0, 0, 0, 0, 0], []);
var session = new GlobalVarEditSession(0, host);
string[] input = ["0x10", "x20", "X30", "  x40", "-0xFFFFFFFF"];
for (int i = 0; i < input.Length; i++) session.SetCell(1, i, input[i]);
host.ConfirmResult = true;
session.SaveValues();
Check(host.GlobalVal.SequenceEqual([16, 32, 48, 64, 1]),
    "GlobalVarEdit integer parser must accept Delphi StrToIntDef C++ hexadecimal prefixes, leading whitespace, sign, and unchecked 32-bit negation");
Console.WriteLine("GlobalVarEdit hexadecimal prefix parity checks passed.");

sealed class FakeHost(int[] values, string[] stringValues) : IGlobalVarEditHost
{
    public int[] GlobalVal { get; } = values;
    public string[] GlobalAVal { get; } = stringValues;
    public bool ConfirmResult { get; set; }
    public bool Confirm(string message, string title) => ConfirmResult;
    public string ReadDescription(string section, string key, string defaultValue) => defaultValue;
    public void WriteDescription(string section, string key, string value) { }
}
