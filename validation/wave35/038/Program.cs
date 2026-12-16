using GameOfGeeM2.CSharp.M2Engine.Forms;

string formSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ActionSpeedConfig.pas"));
string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ActionSpeedConfig.dfm"));
string shareSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Share.pas"));

Check(formSource.Contains("if not boModValued then", StringComparison.Ordinal) &&
      formSource.Contains("if (MessageBox(Handle, PChar(sExitMsg), PChar(sExitMsgTitle), MB_YESNO + MB_ICONQUESTION) = IDYES)", StringComparison.Ordinal),
    "Delphi close only requests confirmation when the form has unsaved modifications");
Check(formSource.Contains("if Application.MessageBox(PChar(sExitMsg), PChar(sExitMsgTitle), MB_YESNO + MB_ICONQUESTION) <> IDYES then", StringComparison.Ordinal),
    "Delphi default restoration requires explicit confirmation");
string[] intervals = ["ActionIntervalTime", "RunLongHitIntervalTime", "RunHitIntervalTime", "WalkHitIntervalTime", "RunMagicIntervalTime"];
string[] checkboxes = ["ControlActionInterval", "ControlRunLongHit", "ControlRunHit", "ControlWalkHit", "ControlRunMagic"];
foreach (string interval in intervals)
{
    string property = interval switch
    {
        "ActionIntervalTime" => "dwActionIntervalTime",
        "RunLongHitIntervalTime" => "dwRunLongHitIntervalTime",
        "RunHitIntervalTime" => "dwRunHitIntervalTime",
        "WalkHitIntervalTime" => "dwWalkHitIntervalTime",
        _ => "dwRunMagicIntervalTime"
    };
    Check(dfm.Contains($"object Edit{interval}: TSpinEditEx", StringComparison.Ordinal) &&
          dfm.Contains("MinValue = 10", StringComparison.Ordinal) && dfm.Contains("MaxValue = 2000", StringComparison.Ordinal),
        $"DFM declares the bounded numeric control for {interval}");
    Check(shareSource.Contains($"{property}: 200;", StringComparison.Ordinal) ||
          property == "dwRunMagicIntervalTime" && shareSource.Contains($"{property}: 300;", StringComparison.Ordinal),
        $"M2Share declares the source default for {property}");
}
foreach (string check in checkboxes)
    Check(dfm.Contains($"object CheckBox{check}: TCheckBox", StringComparison.Ordinal), $"DFM declares {check}");
Check(shareSource.Contains("boControlActionInterval: True", StringComparison.Ordinal) &&
      shareSource.Contains("boControlWalkHit: True", StringComparison.Ordinal) &&
      shareSource.Contains("boControlRunLongHit: True", StringComparison.Ordinal) &&
      shareSource.Contains("boControlRunHit: True", StringComparison.Ordinal) &&
      shareSource.Contains("boControlRunMagic: True", StringComparison.Ordinal),
    "M2Share enables all five action interval controls by default");
Check(formSource.Contains("CheckBoxControlRunLongHitClick(Sender);", StringComparison.Ordinal) &&
      formSource.Contains("CheckBoxControlRunHitClick(Sender);", StringComparison.Ordinal) &&
      formSource.Contains("CheckBoxControlWalkHitClick(Sender);", StringComparison.Ordinal) &&
      formSource.Contains("CheckBoxControlRunMagicClick(Sender);", StringComparison.Ordinal),
    "Delphi parent action toggle refreshes child-control state through child handlers");

var settings = new ActionSpeedSettings();
var host = new FakeHost();
var controller = new ActionSpeedConfigController(settings, host);
controller.Open();
Check(!controller.IsModified && settings.ActionIntervalTime == 200 && settings.RunMagicIntervalTime == 300,
    "managed settings defaults match the Delphi M2Share initializer");
controller.SetActionInterval(2000);
controller.SetActionControl(false);
Check(controller.IsModified && !controller.RunHitEnabled && host.Writes.Count == 0,
    "edits update live settings without writing INI until Save");
controller.Save();
Check(!controller.IsModified && host.Writes.Select(item => item.Key).SequenceEqual([
        "ControlActionInterval", "ControlWalkHit", "ControlRunLongHit", "ControlRunHit", "ControlRunMagic",
        "ActionIntervalTime", "RunLongHitIntervalTime", "RunHitIntervalTime", "WalkHitIntervalTime", "RunMagicIntervalTime"]),
    "save writes the Delphi Setup keys in the same order and clears the modified marker");

Console.WriteLine("ActionSpeedConfig Delphi source and settings checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost : IActionSpeedConfigHost
{
    public List<(string Key, object Value)> Writes { get; } = [];
    public void WriteBool(string section, string key, bool value) => Writes.Add((key, value));
    public void WriteInteger(string section, string key, uint value) => Writes.Add((key, value));
    public bool Confirm(string message, string title) => true;
}
