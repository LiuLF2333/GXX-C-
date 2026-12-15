using System.Windows.Forms;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

ApplicationConfiguration.Initialize();
var host = new FakeHost { PacketType = LogClientPacketSettingsRules.Move | LogClientPacketSettingsRules.Guild, LoggingEnabled = true };
host.Users.AddRange(new[] { "Alice", "Bob" });
using (var form = new TFrmLogClientPacketSetting(host))
{
    Check(form.ChkLogMove.Checked && form.ChkLogGuild.Checked && !form.ChkLogHit.Checked, "flags load from host");
    Check(form.ChkLogClientPacket.Checked && form.LogUserList.Items.Count == 2, "enabled flag and names load");
    form.LogUserList.SelectedIndex = 0;
    Check(form.DeleteUserButton.Enabled, "delete is enabled after selection");
    form.DeleteSelectedUser();
    Check(form.LogUserList.Items.Count == 1 && !form.DeleteUserButton.Enabled, "selected item deletion updates button");
    form.UserNameTextBox.Text = "\u001f Eve \t";
    Check(form.AddUser(), "production form trims Delphi edge control characters");
    Check((string)form.LogUserList.Items[^1] == "Eve", "production form stores the Delphi-trimmed name");
    form.UserNameTextBox.Text = "\u00a0";
    Check(form.AddUser(), "production form accepts a nonbreaking-space name as Delphi does");
    Check((string)form.LogUserList.Items[^1] == "\u00a0", "production form preserves nonbreaking space");
    form.ChkLogMove.Checked = false;
    form.ChkLogSpell.Checked = true;
    form.CommitSettings();
}
Check(host.PacketType == (LogClientPacketSettingsRules.Spell | LogClientPacketSettingsRules.Guild), "packet flags are recomposed");
Check(host.Users.SequenceEqual(new[] { "Bob", "Eve", "\u00a0" }), "user list replaces under lock");
Check(host.Saved && host.IniBool == true && host.IniInteger == host.PacketType, "persistence order and values");
Check(LogClientPacketSettingsRules.ValidateUserName(" alice ", new[] { "Alice" }) == "人物名称已经在列表中存在", "duplicate uses TStringList-style insensitive match");
Check(LogClientPacketSettingsRules.ValidateUserName("  ", Array.Empty<string>()) == "人物名称不能为空", "empty name validation");
Check(LogClientPacketSettingsRules.ValidateUserName("\u00a0", Array.Empty<string>()) == string.Empty, "NBSP is not trimmed by Delphi SysUtils.Trim");
Check(LogClientPacketSettingsRules.ValidateUserName("\u0000 \u001f", Array.Empty<string>()) == "人物名称不能为空", "Delphi edge controls trim to empty");
Console.WriteLine("Port019 smoke checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException("Failed: " + name);
}

sealed class FakeHost : ILogClientPacketSettingsHost
{
    private bool _locked;
    public int PacketType { get; set; }
    public bool LoggingEnabled { get; set; }
    public string GateClass => "GameGate";
    public List<string> Users { get; } = new();
    public bool Saved { get; private set; }
    public bool? IniBool { get; private set; }
    public int IniInteger { get; private set; }
    public void LockLogUsers() { if (_locked) throw new InvalidOperationException(); _locked = true; }
    public IReadOnlyList<string> GetLogUsersWhileLocked() { if (!_locked) throw new InvalidOperationException(); return Users.ToArray(); }
    public void ReplaceLogUsersWhileLocked(IReadOnlyList<string> names) { if (!_locked) throw new InvalidOperationException(); Users.Clear(); Users.AddRange(names); }
    public void UnlockLogUsers() { if (!_locked) throw new InvalidOperationException(); _locked = false; }
    public void SaveLogUsersToFile() { if (_locked) throw new InvalidOperationException(); Saved = true; }
    public void WriteIniBool(string section, string key, bool value) { if (section != GateClass || key != "LogClientPacket") throw new InvalidOperationException("Unexpected bool ini key."); IniBool = value; }
    public void WriteIniInteger(string section, string key, int value) { if (section != GateClass || key != "LogClientPacketType") throw new InvalidOperationException("Unexpected integer ini key."); IniInteger = value; }
}
