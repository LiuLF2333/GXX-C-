using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(Share.MakeIPToInt("1.2.3.4") == 0x04030201, "octets pack in Delphi little-endian order");
Check(Share.MakeIntToIP(unchecked((int)0x04030201)) == "1.2.3.4", "integer conversion reverses packed octets");
Check(Share.MakeIntToIP(Share.MakeIPToInt(" 1.2.3.4")) == "0.2.3.4", "leading whitespace belongs to the first Delphi token and fails Str_ToInt's first-character check");
Check(Share.MakeIntToIP(Share.MakeIPToInt("1 .2.3.4")) == "0.2.3.4", "trailing whitespace belongs to the first Delphi token and fails Str_ToInt parsing");
Check(Share.MakeIntToIP(Share.MakeIPToInt("1..2.3.4")) == "1.2.3.4", "HUtil32 skips repeated leading delimiters for each token");
Check(Share.MakeIPToInt("1.2.3") == -1, "missing octet returns the legacy sentinel");

Console.WriteLine("Share checks passed.");
