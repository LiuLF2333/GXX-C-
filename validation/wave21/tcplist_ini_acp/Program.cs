using System.Text;
using GameOfGeeM2.CSharp.TcpListServer;
using GameOfGeeM2.CSharp.TcpListServer.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string path = Path.Combine(Path.GetTempPath(), "tcp-list-ini-" + Guid.NewGuid().ToString("N") + ".ini");
try
{
    var ini = IniFile.Load(path);
    ini.Set("Setup", "Caption", "列表目录");
    ini.Set("Setup", "AutoReadFile", "TrUe");
    ini.Set("Setup", "ServerPort", "-1");
    ini.Save(path);

    byte[] bytes = File.ReadAllBytes(path);
    byte[] expected = IniFile.GetLegacyEncoding().GetBytes("列表目录");
    Check(Contains(bytes, expected), "Setup.ini uses the Windows ACP rather than UTF-8");

    var roundTrip = IniFile.Load(path);
    Check(roundTrip.Get("Setup", "Caption", "") == "列表目录", "ACP text round-trips");
    Check(roundTrip.GetBool("Setup", "AutoReadFile", false), "boolean parsing is case-insensitive");
    Check(roundTrip.GetInt("Setup", "ServerPort", 0) == -1, "signed INI integer is preserved");
    Check(TcpListServerPortPolicy.ParseServerPort("-1") == ushort.MaxValue,
        "Word port narrowing preserves Delphi wrap semantics");

    string pas = File.ReadAllText(Path.Combine("GameOfGeeM2", "TcpListServer", "DelphiSource", "uMainForm.pas"));
    Check(pas.Contains("TIniFile.Create", StringComparison.Ordinal), "Delphi TIniFile source anchor");
    Check(pas.Contains("F0444 := Word(Ini.ReadInteger", StringComparison.Ordinal), "Delphi Word narrowing anchor");
    Console.WriteLine("TcpListServer INI ACP checks passed.");
}
finally
{
    if (File.Exists(path)) File.Delete(path);
}

static bool Contains(byte[] haystack, byte[] needle)
{
    for (int i = 0; i + needle.Length <= haystack.Length; i++)
        if (haystack.AsSpan(i, needle.Length).SequenceEqual(needle)) return true;
    return false;
}
