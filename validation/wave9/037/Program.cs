using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
using GameOfGeeM2.CSharp.M2Engine.Forms;

var settings = new ActionSpeedSettings
{
    ActionIntervalTime = 321,
    RunLongHitIntervalTime = 432,
    RunHitIntervalTime = 543,
    WalkHitIntervalTime = 654,
    RunMagicIntervalTime = 765,
    ControlActionInterval = true,
    ControlRunLongHit = true,
    ControlRunHit = true,
    ControlWalkHit = true,
    ControlRunMagic = true
};
var controller = new ActionSpeedConfigController(settings, new FakeHost());
controller.SetActionInterval(999);
controller.SetRunLongHitInterval(998);
controller.SetRunHitInterval(997);
controller.SetWalkHitInterval(996);
controller.SetRunMagicInterval(995);
controller.SetActionControl(false);
controller.SetRunLongHitControl(false);
controller.SetRunHitControl(false);
controller.SetWalkHitControl(false);
controller.SetRunMagicControl(false);
Check(settings.ActionIntervalTime == 321 &&
      settings.RunLongHitIntervalTime == 432 &&
      settings.RunHitIntervalTime == 543 &&
      settings.WalkHitIntervalTime == 654 &&
      settings.RunMagicIntervalTime == 765 &&
      settings.ControlActionInterval &&
      settings.ControlRunLongHit &&
      settings.ControlRunHit &&
      settings.ControlWalkHit &&
      settings.ControlRunMagic,
    "production controller ignores all interval and checkbox value events before Open");
Check(!controller.IsModified, "pre-open events do not mark settings modified");
controller.Open();
controller.SetActionInterval(999);
controller.SetRunLongHitInterval(998);
controller.SetRunHitInterval(997);
controller.SetWalkHitInterval(996);
controller.SetRunMagicInterval(995);
controller.SetActionControl(false);
controller.SetRunLongHitControl(true);
controller.SetRunHitControl(true);
controller.SetWalkHitControl(true);
controller.SetRunMagicControl(true);
Check(settings.ActionIntervalTime == 999 &&
      settings.RunLongHitIntervalTime == 998 &&
      settings.RunHitIntervalTime == 997 &&
      settings.WalkHitIntervalTime == 996 &&
      settings.RunMagicIntervalTime == 995 &&
      !settings.ControlActionInterval &&
      !settings.ControlRunLongHit &&
      !settings.ControlRunHit &&
      !settings.ControlWalkHit &&
      !settings.ControlRunMagic,
    "production controller applies post-open intervals and parent-disabled child values");
Check(controller.IsModified, "post-open events mark settings modified");

var beforeOpen = new List<string>();
Wave9_037_ActionSpeedOpenGuardPolicy.Apply(
    opened: false,
    updateControlState: () => beforeOpen.Add("ui"),
    updateSharedConfiguration: () => beforeOpen.Add("config"),
    markModified: () => beforeOpen.Add("dirty"));
Check(beforeOpen.SequenceEqual(["ui"]), "pre-open callback updates control state but does not touch shared config");

var afterOpen = new List<string>();
Wave9_037_ActionSpeedOpenGuardPolicy.Apply(
    opened: true,
    updateControlState: () => afterOpen.Add("ui"),
    updateSharedConfiguration: () => afterOpen.Add("config"),
    markModified: () => afterOpen.Add("dirty"));
Check(afterOpen.SequenceEqual(["ui", "config", "dirty"]), "opened callback preserves source operation order");

var failedWrite = new List<string>();
var expected = new IOException("config unavailable");
try
{
    Wave9_037_ActionSpeedOpenGuardPolicy.Apply(
        opened: true,
        updateControlState: () => failedWrite.Add("ui"),
        updateSharedConfiguration: () => { failedWrite.Add("config"); throw expected; },
        markModified: () => failedWrite.Add("dirty"));
    throw new InvalidOperationException("expected config write failure");
}
catch (IOException actual) when (ReferenceEquals(actual, expected))
{
}
Check(failedWrite.SequenceEqual(["ui", "config"]), "config failure propagates and skips dirty mark");

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ActionSpeedConfig.pas"));
string csharp = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "PortedActionSpeedConfig.cs"))
    .Replace("\r\n", "\n", StringComparison.Ordinal);
Check(delphi.Contains("if not boOpened then\r\n    Exit;\r\n  g_Config.dwActionIntervalTime := EditActionIntervalTime.Value;", StringComparison.Ordinal),
    "Delphi interval handler gates config write on boOpened");
Check(csharp.Contains("if (!_opened) return;\n        if (value is < Minimum or > Maximum)", StringComparison.Ordinal),
    "production interval handler gates configuration writes on boOpened");
Check(csharp.Contains("if (!_opened) return;\n        _settings.ControlActionInterval = enabled;", StringComparison.Ordinal),
    "production parent checkbox handler gates configuration writes on boOpened");

Console.WriteLine("Wave9/037 ActionSpeed boOpened compatibility checks passed.");

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

sealed class FakeHost : IActionSpeedConfigHost
{
    public bool Confirm(string message, string title) => false;
    public void WriteBool(string section, string key, bool value) { }
    public void WriteInteger(string section, string key, uint value) { }
}
