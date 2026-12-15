using GameOfGeeM2.CSharp.GameCenter;

if (!OperatingSystem.IsWindows())
{
    Console.WriteLine("GameCenter INI adapter parity checks skipped on non-Windows host");
    return;
}

var root = Path.Combine(Path.GetTempPath(), "gxx-gamecenter-ini-adapters-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    string first = Path.Combine(root, "first.ini");
    var a = new GameCenterWindowsIniFile(first);
    a.WriteString("GameConf", "GameDirectory", @"D:\MirServer\中文\");
    a.WriteString("Setup", "Hex", "$10");
    a.WriteString("Setup", "Signed", "-7");
    Check(a.ReadInteger("Setup", "Hex", 0) == 16, "GameCenterWindowsIniFile hex parse");
    Check(a.ReadInteger("Setup", "Signed", 0) == -7, "GameCenterWindowsIniFile signed parse");
    Check(a.ReadSections().Contains("GameConf", StringComparer.OrdinalIgnoreCase), "first adapter sections");

    string second = Path.Combine(root, "second.ini");
    using (var b = new GameCenterWindowsProfileIni(second))
    {
        b.WriteString("GameConf", "GameDirectory", @"D:\MirServer\中文\");
        b.WriteString("Setup", "Hex", "$10");
        b.WriteString("Setup", "Signed", "-7");
        b.Flush();
        Check(b.ReadInteger("Setup", "Hex", 0) == 16, "GameCenterWindowsProfileIni hex parse");
        Check(b.ReadInteger("Setup", "Signed", 0) == -7, "GameCenterWindowsProfileIni signed parse");
        Check(b.ReadSections().Contains("GameConf", StringComparer.OrdinalIgnoreCase), "profile adapter sections");
    }
    Console.WriteLine("GameCenter INI adapter parity checks passed");
}
finally
{
    try { Directory.Delete(root, true); } catch { }
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
