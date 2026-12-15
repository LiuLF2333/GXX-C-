using GameOfGeeM2.CSharp.M2Engine;
using System.Text;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
    Console.WriteLine("PASS " + message);
}

var directory = Path.Combine(Path.GetTempPath(), "npc-condition-lists-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(directory);
try
{
    if (OperatingSystem.IsWindows())
    {
        int systemAnsiCodePage = checked((int)NativeMethods.GetACP());
        Check(NpcConditionCmd.TextFileEncoding.CodePage == systemAnsiCodePage,
            "default list encoding uses the Windows system ANSI code page");
    }

    File.WriteAllText(Path.Combine(directory, "relative.txt"), "Alice Smith\nAlice\n", NpcConditionCmd.TextFileEncoding);
    File.WriteAllText(Path.Combine(directory, "ansi.txt"), "Alice\n", NpcConditionCmd.TextFileEncoding);
    NpcConditionCmd.EnvironmentDirectory = directory + Path.DirectorySeparatorChar;
    NpcConditionCmd.CloseTextFileObjects();

    Check(NpcConditionCmd.CheckStringList("Alice", "ansi.txt", false, false),
        "default ANSI encoding reads a list file written with that encoding");
    Check(NpcConditionCmd.CheckStringList("Alice Smith", "relative.txt", false, false),
        "relative filenames resolve under EnvironmentDirectory");
    Check(NpcConditionCmd.CheckStringListEx("Alice", "Smith", "relative.txt", false, false),
        "two-field records match both requested values");
    Check(NpcConditionCmd.CheckStringListEx("Alice", "", "relative.txt", false, false),
        "uncached Delphi-compatible Ex check treats a missing second field as empty");
    Check(NpcConditionCmd.CheckCacheStringListEx("Alice", "", "relative.txt", false, false),
        "cached Delphi-compatible Ex check treats a missing second field as empty");
    Check(!NpcConditionCmd.CheckStringListEx("Alice", "Unknown", "relative.txt", false, false) &&
          !NpcConditionCmd.CheckCacheStringListEx("Alice", "Unknown", "relative.txt", false, false),
        "single-field records do not match nonempty second values");

    NpcConditionCmd.TextFileEncoding = Encoding.UTF8;
    File.WriteAllText(Path.Combine(directory, "utf8.txt"), "玩家\n", Encoding.UTF8);
    Check(NpcConditionCmd.CheckStringList("玩家", "utf8.txt", false, false),
        "host can explicitly override the default list encoding");
}
finally
{
    NpcConditionCmd.CloseTextFileObjects();
    Directory.Delete(directory, recursive: true);
}

static class NativeMethods
{
    [System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    internal static extern uint GetACP();
}
