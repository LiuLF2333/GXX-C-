using GameOfGeeM2.CSharp.M2Engine.Forms;

var host = new Host();
var editor = new GameSpeedConfigEditor(host);
var settings = new GameSpeedSettings { HitIntervalTime = 555, SpeedControl = true, MaxSitDownMsgCount = 7 };

editor.Open(settings);
if (editor.IsDirty || editor.Settings.HitIntervalTime != 555)
    throw new InvalidOperationException("Open must snapshot values without triggering dirty handlers.");
editor.SetHitInterval(720);
if (!editor.IsDirty || !editor.ShouldSendServerConfig || editor.Settings.HitIntervalTime != 720)
    throw new InvalidOperationException("Hit interval edits mark dirty and request server config.");
if (editor.TryLeavePage(discardChanges: false) || !editor.IsDirty || settings.HitIntervalTime != 720)
    throw new InvalidOperationException("Declining discard blocks tab change; direct config mutation remains live.");
if (!editor.TryLeavePage(discardChanges: true) || editor.IsDirty || editor.Settings.HitIntervalTime != 720)
    throw new InvalidOperationException("Accepting discard clears dirty flags but does not revert g_Config.");

host.Confirm = false;
if (editor.RestoreDefaults() || editor.Settings.HitIntervalTime != 720)
    throw new InvalidOperationException("Declining default reset leaves values unchanged.");
host.Confirm = true;
if (!editor.RestoreDefaults()) throw new InvalidOperationException("Confirmed defaults must apply.");
if (!ReferenceEquals(editor.Settings, settings) || settings.HitIntervalTime != 700 ||
    editor.Settings.HitIntervalTime != 700 || editor.Settings.MagicHitIntervalTime != 450 ||
    editor.Settings.RunIntervalTime != 400 || editor.Settings.WalkIntervalTime != 400 ||
    editor.Settings.TurnIntervalTime != 100 || editor.Settings.DigUpIntervalTime != 100 ||
    editor.Settings.MaxHitMsgCount != 1 || editor.Settings.OverSpeedKickCount != 2 || editor.Settings.SpeedControl != true ||
    editor.Settings.MaxSitDownMsgCount != 7 ||
    !editor.Settings.KickOverSpeed || editor.Settings.DisableSelfStruck != true ||
    editor.Settings.StruckTime != 300 || editor.Settings.SpeedControlMode != 0 ||
    editor.Settings.MaxHitDeliveryTime != 100 || editor.Settings.SendUpdateMsg || editor.Settings.HorseRun3Grid)
    throw new InvalidOperationException("Source defaults do not match.");
if (!editor.OverSpeedKickCountEnabled)
    throw new InvalidOperationException("Kick counter enablement is KickOverSpeed && SpeedControl.");

host.Reset();
editor.Save();
var keys = host.Writes.Select(item => item.Key).ToArray();
var duplicatedWalkTimeWrites = keys.Count(key => key == "MaxWalkDeliveryTime");
if (keys[12] != "MaxSitDonwMsgCount" || duplicatedWalkTimeWrites != 2)
    throw new InvalidOperationException("Preserve the original INI typo and duplicate write.");
if (host.ServerSends != 1 || editor.IsDirty || editor.ShouldSendServerConfig)
    throw new InvalidOperationException("Save sends pending server config once and resets dirty state.");

editor.Open(new GameSpeedSettings());
editor.SetSpeedControl(true);
if (!editor.ShouldSendServerConfig || !editor.Settings.SpeedControl)
    throw new InvalidOperationException("Speed checkbox triggers server-config send.");

editor.Open(GameSpeedSettings.DelphiDefaults());
if (!editor.RestoreDefaults() || !editor.IsDirty || editor.ShouldSendServerConfig)
    throw new InvalidOperationException("Resetting already-default interval values marks dirty without an unnecessary server send.");

Console.WriteLine("GameConfig speed-page behavior checks passed.");

sealed class Host : IGameSpeedConfigHost
{
    public bool Confirm { get; set; }
    public int ServerSends { get; private set; }
    public List<(string Kind, string Key, object Value)> Writes { get; } = new();
    public bool ConfirmRestoreDefaults() => Confirm;
    public void SendServerConfig() => ServerSends++;
    public void WriteBool(string section, string key, bool value) => Writes.Add(("bool", key, value));
    public void WriteInteger(string section, string key, int value) => Writes.Add(("int", key, value));
    public void Reset() { ServerSends = 0; Writes.Clear(); }
}
