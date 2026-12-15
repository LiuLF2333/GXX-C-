using GameOfGeeM2.CSharp.GameCenter;
using System.Runtime.InteropServices;

if (!OperatingSystem.IsWindows())
{
    Console.WriteLine("GameCenter INI adapter checks skipped on non-Windows host");
    return;
}
string path = Path.Combine(Path.GetTempPath(), "gxx_gamecenter_ini_" + Guid.NewGuid().ToString("N") + ".ini");
try
{
    using (var ini = new GameCenterWindowsProfileIni(path))
    {
        ini.WriteString("GameConf", "GameDirectory", @"D:\MirServer\游戏");
        ini.WriteInteger("DataSaveDB", "DataSaveDBPort", -7);
        ini.WriteBool("Setup", "AutoStart", true);
        ini.Flush();
    }
    using (var ini = new GameCenterWindowsProfileIni(path))
    {
        if (ini.ReadString("GameConf", "GameDirectory", "") != @"D:\MirServer\游戏") throw new Exception("Unicode profile text did not round-trip");
        if (ini.ReadInteger("DataSaveDB", "DataSaveDBPort", 0) != -7) throw new Exception("signed integer did not round-trip");
        if (!ini.ReadBool("Setup", "AutoStart", false)) throw new Exception("boolean did not round-trip");
        if (!ini.ReadSections().Contains("GameConf", StringComparer.OrdinalIgnoreCase)) throw new Exception("section enumeration failed");
    }
    Console.WriteLine("GameCenter Windows profile INI checks passed");
}
finally { try { File.Delete(path); } catch { } }
