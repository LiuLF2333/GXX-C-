using GameOfGeeM2.CSharp.M2Engine.Forms;
static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
var pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FSrvValue.pas"));
var share = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Share.pas"));
var spin = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SpinEditEx.pas"));
var dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FSrvValue.dfm"));
Check(share.Contains("g_dwMonLimit: LongWord = 30", StringComparison.Ordinal), "Delphi initializes the live monster limit to 30");
Check(pas.Contains("g_dwMonLimit := 10", StringComparison.Ordinal), "Delphi reset button sets the monster limit to 10");
Check(spin.Contains("if (MaxValue <> MinValue) then", StringComparison.Ordinal), "Delphi spin edit disables range checks when min equals max");
Check(spin.Contains("Result := StrToIntDef(Text, 0)", StringComparison.Ordinal), "Delphi spin edit uses Int32 parsing");
Check(dfm.Contains("object ECheckBlock: TSpinEditEx", StringComparison.Ordinal) &&
      dfm.Contains("object EditProcessTime: TSpinEditEx", StringComparison.Ordinal) &&
      dfm.Contains("MaxValue = 1000", StringComparison.Ordinal) &&
      dfm.Contains("MinValue = 50", StringComparison.Ordinal), "DFM declares both unbounded and explicitly bounded edits");
var host = new Host();
using var form = new TFrmServerValue(host);
Check(host.Settings.MonLimit == 30, "initial live monster limit is 30");
form.BeginEditSession();
Check(form.EMon.Value == 30, "initial dialog displays live monster limit");
form.EMon.Value = 10;
Check(host.Settings.MonLimit == 10, "user can change monster limit to Delphi default");
form.SaveSettings();
form.ButtonDefaultClick();
Check(host.Settings.MonLimit == 10, "reset button uses 10, distinct from initial live setting");
form.BeginEditSession();
form.ECheckBlock.Value = -9;
Check(form.ECheckBlock.Value == -9 && host.Settings.CheckBlock == -9, "unbounded check block accepts negative Int32");
form.EHum.Value = -9;
Check(form.EHum.Value == -9 && host.Settings.HumLimit == -9, "negative HumLimit retains LongWord low-bit reinterpretation");
form.EditProcessTime.Value = 1000;
Check(form.EditProcessTime.Value == 1000 && host.Settings.ProcessMonstersTime == 1000,
      "controls with explicit Delphi bounds remain clamped");
Console.WriteLine("FSrvValue Delphi edge checks passed.");
sealed class Host : IServerValueSettingsHost {
 public ServerValueSettings Settings { get; } = new();
 public bool ConfirmRestoreDefaults() => true;
 public void WriteInteger(string section, string key, int value) { }
 public void WriteString(string section, string key, string value) { }
 public void WriteBool(string section, string key, bool value) { }
}
