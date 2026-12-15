using GameOfGeeM2.CSharp.RunGateNewIocp2;
using System.Windows.Forms;

ApplicationConfiguration.Initialize();
var host = new FakeHost(new(false, 250, "https://example.invalid/update.txt"));
using var form = new AntiPlugUpdateSettingForm(host);
Require(!form.AutoUpdateCheckBox.Checked, "initial checkbox value");
Require(form.CheckIntervalControl.Value == 120, "interval clamps to DFM maximum");
Require(form.ConfigUrlTextBox.Text == "https://example.invalid/update.txt", "initial URL");

form.AutoUpdateCheckBox.Checked = true;
form.CheckIntervalControl.Value = 9;
form.ConfigUrlTextBox.Text = "  https://example.invalid/new.txt  ";
form.SaveSettings();
Require(form.DialogResult == DialogResult.OK, "successful save closes with OK");
Require(host.Applied == new AntiPlugUpdateSettings(true, 9, "  https://example.invalid/new.txt  "), "runtime update preserves URL exactly");
Require(host.Writes.SequenceEqual(new[] {
    "B|GameGate|AntiPlugAutoUpdateCheck|True",
    "I|GameGate|AntiPlugUpdateCheckInterval|9",
    "S|GameGate|AntiPlugUpdateConfigUrl5|  https://example.invalid/new.txt  "
}), "INI keys and write order");

var lowHost = new FakeHost(new(true, 0, string.Empty));
using var lowForm = new AntiPlugUpdateSettingForm(lowHost);
Require(lowForm.CheckIntervalControl.Value == 1, "interval clamps to DFM minimum");
Console.WriteLine("port_023 anti-plug update form checks passed");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost(AntiPlugUpdateSettings initial) : IAntiPlugUpdateSettingsHost
{
    public AntiPlugUpdateSettings Applied { get; private set; } = initial;
    public List<string> Writes { get; } = new();
    public AntiPlugUpdateSettings GetRuntimeSettings() => Applied;
    public void ApplyRuntimeSettings(AntiPlugUpdateSettings settings) => Applied = settings;
    public void WriteIniBoolean(string section, string key, bool value) => Writes.Add($"B|{section}|{key}|{value}");
    public void WriteIniInteger(string section, string key, int value) => Writes.Add($"I|{section}|{key}|{value}");
    public void WriteIniString(string section, string key, string value) => Writes.Add($"S|{section}|{key}|{value}");
}
