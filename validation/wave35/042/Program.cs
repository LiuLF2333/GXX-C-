using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FSrvValue.pas"));
string delphiForm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FSrvValue.dfm"));
Check(pascal.Contains("g_Config.nSendBlock := Max(10, ESendBlock.Value)", StringComparison.Ordinal),
    "Delphi clamps send block to at least ten on value change");
Check(pascal.Contains("Config.WriteString('Server', 'ViewHackMessage', tBool)", StringComparison.Ordinal) &&
      pascal.Contains("tBool := 'FLASE'", StringComparison.Ordinal),
    "Delphi keeps the historical FLASE false string on save");
Check(pascal.Contains("Config.WriteBool('Setup', 'SendCompressDataToRunGate2'", StringComparison.Ordinal),
    "Delphi writes compression under the Setup compatibility key");
Check(pascal.Contains("g_Config.boIsOldClient := True", StringComparison.Ordinal),
    "restore defaults also resets the old-client compatibility flag");
Check(delphiForm.Contains("MaxValue = 4194304", StringComparison.Ordinal) &&
      delphiForm.Contains("MinValue = 50", StringComparison.Ordinal) &&
      delphiForm.Contains("Value = 50", StringComparison.Ordinal),
    "DFM records the send-block limit and process-time spin defaults");

var host = new FakeHost();
using var form = new TFrmServerValue(host);
form.BeginEditSession();
Check(!form.IsModified && !form.CbViewHack.Checked, "opening reflects defaults without marking the form dirty");
form.CbViewHack.Checked = true;
Check(host.Settings.ViewHackMessage && form.IsModified, "checkbox click updates shared state immediately");
form.SaveSettings();
Check(host.Writes.Count == 16 && host.Writes.Contains("S:Server:ViewHackMessage:TRUE") &&
      host.Writes.Contains("B:Setup:SendCompressDataToRunGate2:False") &&
      !host.Writes.Any(w => w.Contains("AvailableBlock", StringComparison.Ordinal)),
    "save writes the Delphi key/value list and excludes disabled reserved values");

host.Writes.Clear();
form.BeginEditSession();
Check(!form.IsModified && form.CbViewHack.Checked, "reopening reads the current shared setting");
form.ButtonDefaultClick();
Check(!host.Settings.ViewHackMessage && host.Settings.MonLimit == 10 && form.IsModified,
    "restore defaults updates checkbox state without Click, and resets M2Share MonLimit 30 to dialog default 10");
form.BeginEditSession();
form.CbViewHack.Checked = true;
form.SaveSettings();
form.BeginEditSession();
host.ConfirmDefaults = false;
form.ButtonDefaultClick();
Check(host.Settings.ViewHackMessage && host.Settings.SendBlock == 4000,
    "canceling the default prompt preserves settings");

host.ConfirmDefaults = true;
form.ButtonDefaultClick();
Check(host.Settings.HumLimit == 30 && host.Settings.MonLimit == 10 && host.Settings.SendBlock == 4000 &&
      host.Settings.IsOldClient, "confirmed default restores values including old-client state");
Check(!host.Settings.ViewHackMessage && !form.CbViewHack.Checked,
    "programmatic checkbox refresh mirrors Delphi RefShow without invoking OnClick");
Check(!form.IsModified, "checkbox-only reset mirrors Delphi's lack of OnClick for programmatic checkbox state changes");

Console.WriteLine("FSrvValue independent parity checks passed.");

sealed class FakeHost : IServerValueSettingsHost
{
    public ServerValueSettings Settings { get; } = new();
    public bool ConfirmDefaults { get; set; } = true;
    public List<string> Writes { get; } = [];
    public bool ConfirmRestoreDefaults() => ConfirmDefaults;
    public void WriteInteger(string section, string key, int value) => Writes.Add($"I:{section}:{key}:{value}");
    public void WriteString(string section, string key, string value) => Writes.Add($"S:{section}:{key}:{value}");
    public void WriteBool(string section, string key, bool value) => Writes.Add($"B:{section}:{key}:{value}");
}
