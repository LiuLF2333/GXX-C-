using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "StruckDamageAbsorbUtils.pas"));
string compilerFlags = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Server.cfg"));
Check(source.Contains("Round(nDamage / 100 * Item.AbsorbDamageValue)", StringComparison.Ordinal),
    "the Delphi expression rounds the percentage only after division and multiplication");
Check(compilerFlags.Contains("-$Q-", StringComparison.Ordinal),
    "the probe target uses M2Server's disabled overflow-check setting");

uint tick = 0;
using var manager = new TStruckDamageAbsorbMgr(() => tick, _ => 0, StringComparer.OrdinalIgnoreCase);
manager.Add("mob", 100, 25, 0);
Check(manager.GetStruckDamage("mob", 2_147_483_642) == 1_610_612_732,
    "large exact midpoint uses Delphi nearest-even rounding rather than a binary64 upward drift");
Check(manager.GetStruckDamage("mob", 2_147_483_626) == 1_610_612_720,
    "second large midpoint matches the Delphi Win32 probe");
manager.Add("mob", 100, 75, 0);
Check(manager.GetStruckDamage("mob", 215_829_186) == 53_957_297,
    "Delphi Extended division and multiplication intermediate rounding can differ from an exact ratio");
manager.Add("mob", 100, 50, 0);
Check(manager.GetStruckDamage("mob", 62_144_597) == 31_072_298,
    "small signed significand boundary agrees with a direct Delphi probe");

uint state = 0xC0FFEE11;
uint checksum = 2_166_136_261;
for (int i = 0; i < 100_000; i++)
{
    state = unchecked(state * 1_664_525 + 1_013_904_223);
    int damage = unchecked((int)state);
    state = unchecked(state * 1_664_525 + 1_013_904_223);
    byte percent = checked((byte)(state % 100 + 1));
    manager.Add("mob", 100, percent, 0);
    int actualDamage = manager.GetStruckDamage("mob", damage);
    checksum = unchecked((checksum ^ unchecked((uint)actualDamage)) * 16_777_619);
}
Check(checksum == 379_738_206,
    $"100,000 deterministic signed damage inputs must match the Delphi Win32 probe checksum, got {checksum}");

Console.WriteLine("StruckDamageAbsorb Delphi Extended-round checks passed.");
