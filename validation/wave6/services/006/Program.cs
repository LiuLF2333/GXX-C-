using GameOfGeeM2.CSharp.Launcher.RecoveredSlices;

static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }

Check(LauncherSettingsPolicy.ClampIndex(-1, 6, 3) == 3, "negative index uses source default");
Check(LauncherSettingsPolicy.ClampIndex(6, 6, 3) == 3, "upper index uses source default");
Check(LauncherSettingsPolicy.ClampIndex(2, 6, 3) == 2, "valid index is retained");
Check(LauncherSettingsPolicy.ParsePort("bad") == 7000, "invalid port uses fallback");
Check(LauncherSettingsPolicy.ValidatePort("1") == 1 && LauncherSettingsPolicy.ValidatePort("65535") == 65535, "inclusive port boundaries");
foreach (var invalid in new[] { "0", "65536", "-1" })
{
    bool rejected = false;
    try { LauncherSettingsPolicy.ValidatePort(invalid); } catch (ArgumentOutOfRangeException) { rejected = true; }
    Check(rejected, $"port {invalid} is rejected");
}
Check(LauncherSettingsPolicy.ClampMaxClient("0") == 1 && LauncherSettingsPolicy.ClampMaxClient("99") == 30, "multi-client bounds");
Check(LauncherSettingsPolicy.ParseScreen("1280x720") == (1280, 720), "screen parsing");
Check(LauncherSettingsPolicy.ParseScreen("bad") == (1024, 768), "invalid screen fallback");
Check(LauncherSettingsPolicy.GetClientDirectory("C:\\Game\\Client.exe", "C:\\Launcher") == "C:\\Game", "client directory extraction");
Check(LauncherSettingsPolicy.GetClientDirectory("", "C:\\Launcher") == "C:\\Launcher", "empty client path fallback");
Console.WriteLine("LauncherSettingsPolicy checks passed.");
