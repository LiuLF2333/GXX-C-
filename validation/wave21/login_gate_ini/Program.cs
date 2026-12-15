using System.Globalization;
using GameOfGeeM2.CSharp.LoginGate;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException("FAILED: " + message);
}

Check(OperatingSystem.IsWindows(), "LoginGate profile adapter is a Windows TIniFile boundary");
string path = Path.Combine(Path.GetTempPath(), "GameOfGeeM2-LoginGate-Ini-" + Guid.NewGuid().ToString("N") + ".ini");
CultureInfo previous = CultureInfo.CurrentCulture;
try
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
    using (var ini = new WindowsProfileIniFile(path))
    {
        ini.WriteInteger("Integer", "Decimal", 12345);
        ini.WriteInteger("Integer", "Negative", -17);
        ini.WriteBool("Switch", "Enabled", true);
        ini.WriteBool("Switch", "Disabled", false);

        Check(ini.ReadString("Integer", "Decimal", "") == "12345",
            "WriteInteger uses invariant decimal text under a non-English culture");
        Check(ini.ReadInteger("Integer", "Decimal", -1) == 12345 &&
              ini.ReadInteger("Integer", "Negative", 0) == -17,
            "profile integer roundtrip preserves signed values");
        Check(ini.ReadBool("Switch", "Enabled", false) &&
              !ini.ReadBool("Switch", "Disabled", true),
            "profile boolean roundtrip uses integer-backed TIniFile flags");

        ini.WriteString("Switch", "Malformed", "true");
        Check(ini.ReadBool("Switch", "Malformed", true),
            "malformed non-integer boolean returns the supplied default");
        ini.WriteString("Integer", "Hex", "$10");
        ini.WriteString("Integer", "NegativeHex", "-$10");
        Check(ini.ReadInteger("Integer", "Hex", 0) == 16 &&
              ini.ReadInteger("Integer", "NegativeHex", 0) == -16,
            "profile integers retain Delphi signed hexadecimal syntax");
        ini.WriteString("Integer", "Nbsp", "\u00A010\u00A0");
        Check(ini.ReadInteger("Integer", "Nbsp", 77) == 77,
            "NBSP-wrapped profile integer remains invalid under Delphi Trim rules");
        ini.WriteString("Integer", "Malformed", "not-an-integer");
        Check(ini.ReadInteger("Integer", "Malformed", 99) == 99,
            "malformed integer returns the supplied default");
    }
    Console.WriteLine("LoginGate profile INI compatibility checks passed.");
}
finally
{
    CultureInfo.CurrentCulture = previous;
    try { File.Delete(path); } catch { }
}
