using GameOfGeeM2.CSharp.GameCenter;

if (!OperatingSystem.IsWindows())
{
    Console.WriteLine("GameCenter Windows INI host checks skipped on non-Windows.");
    return;
}

string root = Path.Combine(Path.GetTempPath(), "gxx-gamecenter-ini-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    string path = Path.Combine(root, "Config.ini");
    var ini = new GameCenterWindowsIniFile(path);
    ini.WriteString("GameConf", "GameDirectory", "D:\\MirServer\\中文\\");
    ini.WriteInteger("DataSaveDB", "DataSaveDBPort", 3306);
    ini.WriteBool("Setup", "AutoStart", true);
    Check(ini.ReadString("GameConf", "GameDirectory", "") == "D:\\MirServer\\中文\\", "Unicode profile round-trip");
    Check(ini.ReadInteger("DataSaveDB", "DataSaveDBPort", 0) == 3306, "integer profile round-trip");
    Check(ini.ReadBool("Setup", "AutoStart", false), "boolean profile round-trip");
    Check(ini.ReadSections().Contains("GameConf", StringComparer.OrdinalIgnoreCase), "section enumeration");

    var config = new GameCenterConfig { AllIpAddress = "10.0.0.7" };
    config.LoadConfig(ini);
    Check(config.GameDirectory == "D:\\MirServer\\中文\\", "GShare reads the same profile file");
    Check(config.DataSaveDbPort == 3306, "GShare integer value uses profile adapter");
    Console.WriteLine("GameCenter Windows INI host checks passed.");
}
finally
{
    try { Directory.Delete(root, recursive: true); } catch { }
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
