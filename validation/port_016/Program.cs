using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

Application.SetHighDpiMode(HighDpiMode.SystemAware);
Application.EnableVisualStyles();
Application.SetCompatibleTextRenderingDefault(false);
var host = new Host();
using var form = new ReadFileIpForm(host);
Check(form.Text == "防御设置", "caption");
Check(form.ClientSize == new Size(554, 284), "DFM client size");
Check(form.Location == new Point(12, 34), "original Open positioning");
form.SaveSettings();
Check(Get<TextBox>(form, "_readDenyIpFile").Text == "  deny.txt ", "load settings");
Check(host.Writes.Count == 13, "all 13 INI fields written");
Check(host.Settings.ReadDenyIpFile == "deny.txt", "Delphi Trim semantics on save");
Check(host.Writes[0] == ("S", "GameGate", "FYReadDenyIPFile", "deny.txt"), "INI value and first write");
Check(host.Writes[^1] == ("B", "GameGate", "OnlyWhiteListLink", "False"), "final boolean write");
Check(form.DialogResult == DialogResult.OK, "modal result");

SetText(form, "_readDenyIpFile", "  local-deny.txt  ");
SetText(form, "_downloadDenyIpUrl", "  https://deny.example/list  ");
SetValue(form, "_readDenyIpTime", 90m);
SetValue(form, "_downloadDenyIpTime", 22m);
SetChecked(form, "_onlyWhiteListLink", true);
form.SaveSettings();
Check(host.Settings.ReadDenyIpFile == "local-deny.txt", "Delphi Trim semantics on save");
Check(host.Settings.DownloadDenyIpUrl == "https://deny.example/list", "URL trim");
Check(host.Settings.ReadDenyIpTime == 90 && host.Settings.DownloadDenyIpTime == 22, "time save");
Check(host.Settings.OnlyWhiteListLink, "white-list option save");
Check(host.Writes.Count == 26, "second write sequence");
Console.WriteLine("uFrmReadFileIP form smoke checks passed");

static void Check(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException($"failed: {label}");
}

static T Get<T>(ReadFileIpForm form, string name) where T : class =>
    (T)(typeof(ReadFileIpForm).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(form)
        ?? throw new InvalidOperationException($"missing field {name}"));

static void SetText(ReadFileIpForm form, string name, string value) => Get<TextBox>(form, name).Text = value;
static void SetValue(ReadFileIpForm form, string name, decimal value) => Get<NumericUpDown>(form, name).Value = value;
static void SetChecked(ReadFileIpForm form, string name, bool value) => Get<CheckBox>(form, name).Checked = value;

sealed class Host : IReadFileIpHost
{
    public Point MainFormLocation => new(12, 14);
    public ReadFileIpSettings Settings { get; private set; } = new(
        "  deny.txt ", 73, " deny-url ", 60,
        "pass.txt", 80, "pass-url", 42,
        "mac.txt", 100, "mac-url", 15, false);
    public List<(string Kind, string Section, string Key, string Value)> Writes { get; } = new();
    public ReadFileIpSettings? LastSet { get; private set; }
    public ReadFileIpSettings GetSettings() => Settings;
    public void SetSettings(ReadFileIpSettings settings) { Settings = settings; LastSet = settings; }
    public void WriteIniString(string section, string key, string value) => Writes.Add(("S", section, key, value));
    public void WriteIniInteger(string section, string key, int value) => Writes.Add(("I", section, key, value.ToString()));
    public void WriteIniBoolean(string section, string key, bool value) => Writes.Add(("B", section, key, value.ToString()));
}
