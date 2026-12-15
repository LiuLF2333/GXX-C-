using System.Windows.Forms;
using GameOfGeeM2.CSharp.Launcher;

Application.SetHighDpiMode(HighDpiMode.SystemAware);
Application.EnableVisualStyles();
Application.SetCompatibleTextRenderingDefault(false);
var host = new FakeHost();
var form = new LauncherConfigForm(host);
Assert(form.IniPath.EndsWith("启动游戏.ini", StringComparison.Ordinal), "shared ini path");
Assert(form.ClientDirectory == host.ApplicationDirectory, "client path fallback directory");
Assert(form.CurrentConfig.Port == 7000 && form.CurrentConfig.MaxClient == 3, "defaults");
string hexIni = Path.Combine(Path.GetTempPath(), "launcher-config-hex-" + Guid.NewGuid().ToString("N") + ".ini");
File.WriteAllText(hexIni, "[Login]\nPort=$1388\nBitCount=$10\n");
var realConfigHost = new WindowsLauncherConfigHost(host.ApplicationDirectory);
Assert(realConfigHost.ReadIniInteger(hexIni, "Login", "Port", 7000) == 5000, "config host dollar-hex port");
Assert(realConfigHost.ReadIniInteger(hexIni, "Login", "BitCount", 16) == 16, "config host dollar-hex bit count");
File.Delete(hexIni);
form.SaveIni();
Assert(host.Ints.ContainsKey(("Login", "Port")) && host.Bools[("Login", "WindowMode")], "saved fields");
Assert(host.Strings[("Pack", "PlanName")] == "鬼服传3UI.pak", "saved pack fields");
host.Strings[("Login", "Host")] = "10.0.0.7";
host.Ints[("Login", "Screen")] = 99;
host.Ints[("Login", "Version")] = -1;
host.ExistingFiles.Add(form.IniPath);
host.ExistingFiles.Add(Path.Combine(host.ApplicationDirectory, "PackClientData.exe"));
host.ExistingFiles.Add(Path.Combine(host.ApplicationDirectory, "Launcher.exe"));
host.ExistingFiles.Add(Path.Combine(host.ApplicationDirectory, "ClientData.dat"));
var reloaded = new LauncherConfigForm(host);
Assert(reloaded.CurrentConfig.Host == "10.0.0.7", "INI load");
Assert(reloaded.CurrentConfig.Screen == 1 && reloaded.CurrentConfig.Version == 3, "invalid combo index fallback");
Assert(reloaded.ClientDirectory == host.ApplicationDirectory, "configured default client dir");
await reloaded.PackAsync();
Assert(host.LastPackerCall?.Timeout == TimeSpan.FromSeconds(60), "packer timeout");
Assert(host.LastPackerCall?.ClientDirectory == host.ApplicationDirectory, "packer client dir");
Assert(reloaded.LogLines.Any(line => line.Contains("ClientData.dat", StringComparison.Ordinal)), "packer output / result log");
reloaded.LaunchConfiguredLauncher();
Assert(host.LastLaunch == Path.Combine(host.ApplicationDirectory, "Launcher.exe"), "launcher fallback");
reloaded.OpenClientDirectory();
Assert(host.LastOpenedDirectory == host.ApplicationDirectory, "open client directory");
form.Dispose();
reloaded.Dispose();
Console.WriteLine("Launcher config form smoke checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost : ILauncherConfigHost
{
    public string ApplicationDirectory { get; } = Path.Combine(Path.GetTempPath(), "launcher-config-check");
    public Dictionary<(string, string), string> Strings { get; } = new();
    public Dictionary<(string, string), int> Ints { get; } = new();
    public Dictionary<(string, string), bool> Bools { get; } = new();
    public HashSet<string> ExistingFiles { get; } = new(StringComparer.OrdinalIgnoreCase);
    public (string Executable, string ClientDirectory, string SourceDirectory, string PlanName, TimeSpan Timeout)? LastPackerCall { get; private set; }
    public string? LastLaunch { get; private set; }
    public string? LastOpenedDirectory { get; private set; }
    public bool FileExists(string path) => ExistingFiles.Contains(path);
    public bool DirectoryExists(string path) => true;
    public string? ChooseClientExecutable(string initialDirectory) => null;
    public string? ChooseSourceDirectory(string title) => null;
    public string ReadIniString(string path, string section, string key, string defaultValue) => Strings.GetValueOrDefault((section, key), defaultValue);
    public int ReadIniInteger(string path, string section, string key, int defaultValue) => Ints.GetValueOrDefault((section, key), defaultValue);
    public bool ReadIniBoolean(string path, string section, string key, bool defaultValue) => Bools.GetValueOrDefault((section, key), defaultValue);
    public void WriteIniString(string path, string section, string key, string value) => Strings[(section, key)] = value;
    public void WriteIniInteger(string path, string section, string key, int value) => Ints[(section, key)] = value;
    public void WriteIniBoolean(string path, string section, string key, bool value) => Bools[(section, key)] = value;
    public Task<LauncherPackResult> RunPackerAsync(string executable, string clientDirectory, string sourceDirectory, string planName, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        LastPackerCall = (executable, clientDirectory, sourceDirectory, planName, timeout);
        return Task.FromResult(new LauncherPackResult("pack complete", string.Empty, false, 0));
    }
    public long GetFileSize(string path) => 0;
    public void ShowMessage(string message) { }
    public void OpenDirectory(string path) => LastOpenedDirectory = path;
    public void LaunchExecutable(string path, string workingDirectory) => LastLaunch = path;
    public void TerminateApplication() { }
}
