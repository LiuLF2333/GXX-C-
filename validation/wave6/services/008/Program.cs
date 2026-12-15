using GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;

static void Check(string? value, bool expected, string caseName)
{
    bool actual = LoginGateAccountNamePolicy.IsValid(value);
    if (actual != expected)
        throw new InvalidOperationException($"{caseName}: expected {expected}, got {actual}");
}

Check(null, false, "nil managed boundary");
Check(string.Empty, false, "empty name rejected");
Check("0123456789ABCxyz", true, "digits and ASCII letters in source interval");
Check("@[]^_`", true, "all source-permitted ASCII punctuation inside '0'..'z'");
Check("/", false, "ASCII immediately below lower bound rejected");
Check("{", false, "ASCII immediately above upper bound rejected");
Check("中", false, "Unicode scalar is not interpreted as a legacy two-byte pair");
Check("\u00B0\u00A1", true, "minimum two-code-unit legacy pair accepted");
Check("\u00C8\u00FE", true, "maximum two-code-unit legacy pair accepted");
Check("a\u00B0\u00A1z", true, "legacy pair can appear between permitted ASCII characters");
Check("\u00B0", false, "orphan lead byte rejected");
Check("\u00B0\u00A0", false, "trail below legacy range rejected");
Check("\u00B0\u00FF", false, "trail above legacy range rejected");
Check("\u00AF\u00A1", false, "lead below legacy range rejected");
Check("\u00C9\u00A1", false, "lead above legacy range rejected");
Check("\uD83D\uDE00", false, "surrogate pair rejected as two non-legacy code units");

Console.WriteLine("LoginGate account-name policy checks passed.");
