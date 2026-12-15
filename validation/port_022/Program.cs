using GameOfGeeM2.CSharp.RunGateNewIocp2;

var host = new TestHost(3);
using (var form = new TFrmHitInterval(host))
{
    if (form.AcceptButton is not null) throw new Exception("Delphi DFM does not assign a default Enter button");
}
if (HitIntervalRules.RowLabel(0) != "攻击加速+0") throw new Exception("row label");
if (!HitIntervalRules.TryApply(new string?[] { "12", " 34 ", "56" }, host, out int invalid)) throw new Exception("valid values rejected");
if (!host.Values.SequenceEqual(new uint[] { 12, 34, 56 })) throw new Exception("values not applied");
if (host.Writes.Count != 3 || host.Writes[0] != ("speed.ini", "Intervals", "Speed0", 12) || host.Writes[2] != ("speed.ini", "Intervals", "Speed2", 56)) throw new Exception("INI persistence");

host = new TestHost(3);
if (HitIntervalRules.TryApply(new string?[] { "7", "bad", "9" }, host, out invalid) || invalid != 1) throw new Exception("invalid parse index");
if (!host.Values.SequenceEqual(new uint[] { 7, 0, 0 }) || host.Writes.Count != 0) throw new Exception("Delphi partial mutation behavior");

host = new TestHost(2);
if (!HitIntervalRules.TryApply(new string?[] { "-1", "2147483647" }, host, out _)) throw new Exception("Delphi nonzero Int32 values should be accepted");
if (!host.Values.SequenceEqual(new uint[] { uint.MaxValue, int.MaxValue })) throw new Exception("DWORD narrowing");
Console.WriteLine("Hit interval behavior checks passed.");

sealed class TestHost(int count) : IHitIntervalHost
{
    public uint[] Values { get; } = new uint[count];
    public List<(string, string, string, int)> Writes { get; } = [];
    public int Count => Values.Length;
    public string IniFileName => "speed.ini";
    public uint GetInterval(int index) => Values[index];
    public void SetInterval(int index, uint value) => Values[index] = value;
    public void WriteInteger(string fileName, string section, string key, int value) => Writes.Add((fileName, section, key, value));
    public void ShowInvalidValue(string message, string title) => throw new Exception("unexpected invalid prompt");
}
