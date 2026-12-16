using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjBase.pas"));
Check(source.Contains("n14 := n14 - Round(n14 * MagicACInfo.btHum / 100)", StringComparison.Ordinal),
    "physical armor-break expression is anchored to ObjBase.pas");

// Exercise both signed midpoint directions and unchecked product/final subtraction.
Check(MagicACArithmetic.ApplyArmorBreak(1, 50) == 1, "positive even midpoint rounds to zero");
Check(MagicACArithmetic.ApplyArmorBreak(3, 50) == 1, "positive odd midpoint rounds to two");
Check(MagicACArithmetic.ApplyArmorBreak(-1, 50) == -1, "negative even midpoint rounds to zero");
Check(MagicACArithmetic.ApplyArmorBreak(-3, 50) == -1, "negative odd midpoint rounds to minus two");
Check(MagicACArithmetic.ApplyArmorBreak(int.MaxValue, 255) == Expected(int.MaxValue, 255),
    "upper-bound product wraps before division and result wraps after subtraction");
Check(MagicACArithmetic.ApplyArmorBreak(int.MinValue, 255) == Expected(int.MinValue, 255),
    "lower-bound product and subtraction preserve unchecked arithmetic");

// Every possible signed 32-bit product that produces an exact .5 midpoint is
// checked. Other remainders are at least .01 away from a half and cannot be moved
// across it by binary64 division at this magnitude.
long midpointCount = 0;
for (long product = 50; product <= int.MaxValue; product += 100)
{
    int value = (int)product;
    Check(MagicACArithmetic.ApplyArmorBreak(value, 1) == Expected(value, 1),
        $"positive midpoint product {value} matches exact Delphi Round");
    midpointCount++;
}

for (long product = -50; product >= int.MinValue; product -= 100)
{
    int value = (int)product;
    Check(MagicACArithmetic.ApplyArmorBreak(value, 1) == Expected(value, 1),
        $"negative midpoint product {value} matches exact Delphi Round");
    midpointCount++;
}

var random = new Random(0x4D4143);
for (int i = 0; i < 100_000; i++)
{
    int armor = random.Next(int.MinValue, int.MaxValue);
    byte rate = (byte)random.Next(0, 256);
    Check(MagicACArithmetic.ApplyArmorBreak(armor, rate) == Expected(armor, rate),
        $"seeded armor/rate case {i} matches the exact integer-rational model");
}

Console.WriteLine($"MagicAC Delphi arithmetic checks passed ({midpointCount:N0} exact midpoint products plus 100,000 seeded cases).");

static int Expected(int armor, byte rate)
{
    int product = unchecked(armor * rate);
    int quotient = product / 100;
    int remainder = product % 100;
    int absoluteRemainder = Math.Abs(remainder);
    if (absoluteRemainder > 50 || (absoluteRemainder == 50 && (quotient & 1) != 0))
        quotient = unchecked(quotient + Math.Sign(product));
    return unchecked(armor - quotient);
}
