using System.Text;
using GameOfGeeM2.CSharp.Launcher;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
string path = Path.Combine(Path.GetTempPath(), "launcher-acp-" + Guid.NewGuid().ToString("N") + ".ini");
try
{
    var host = new WindowsLauncherConfigHost(Path.GetDirectoryName(path)!);
    host.WriteIniString(path, "Login", "ServerCaption", "沉默世界");
    byte[] bytes = File.ReadAllBytes(path);
    byte[] expected = WindowsLauncherConfigHost.SystemAnsiEncoding().GetBytes("沉默世界");
    Assert(Contains(bytes, expected), "INI is written with the Windows system ACP");
    Assert(host.ReadIniString(path, "Login", "ServerCaption", "") == "沉默世界", "ACP round trip");

    host.WriteIniString(path, "Login", "WindowMode", " $10 ");
    Assert(host.ReadIniBoolean(path, "Login", "WindowMode", false), "Delphi $-integer bool semantics");
    host.WriteIniString(path, "Login", "WindowMode", "\u00A0 0 \u00A0");
    Assert(host.ReadIniBoolean(path, "Login", "WindowMode", true), "NBSP is preserved by SysUtils.Trim");

    string pas = File.ReadAllText(Path.Combine("GameOfGeeM2", "Launcher", "uConfigMain.pas"));
    Assert(pas.Contains("TIniFile", StringComparison.Ordinal), "Delphi TIniFile source anchor");
    Console.WriteLine("Launcher ACP checks passed.");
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

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
