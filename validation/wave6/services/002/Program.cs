using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;
using System.Globalization;

static void Eq(int expected, string? value, string name)
{
    int actual = CertificateServerPortParsingPolicy.ParseDelphiLongInt(value, -7);
    if (actual != expected) throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
}

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
Eq(-7, null, "null defaults");
Eq(-7, "", "empty defaults");
Eq(-7, " 12", "leading whitespace fails first-character gate");
Eq(12, "+12", "leading plus accepted");
Eq(-12, "-12", "leading minus accepted");
Eq(12, "12 ", "trailing whitespace parsed by Int64 conversion");
Eq(0, "4294967296", "Int64 value narrows modulo 2^32");
Eq(-1, "4294967295", "all-one low word narrows to -1");
Eq(int.MaxValue, "-2147483649", "negative overflow narrows unchecked");
Eq(int.MinValue, "2147483648", "positive overflow narrows unchecked");
Eq(0, "-9223372036854775808", "Int64 minimum narrows to zero low 32 bits");
Eq(-7, "9223372036854775808", "Int64 parse overflow returns default");
Eq(-7, "x12", "non-numeric first character returns default");

Console.WriteLine("CertificateServerPortParsingPolicy checks passed.");
