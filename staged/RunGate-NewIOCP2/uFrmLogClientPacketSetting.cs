using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>Host boundary for GateShare globals, the synchronized user list and Config.ini.</summary>
public interface ILogClientPacketSettingsHost
{
    int PacketType { get; set; }
    bool LoggingEnabled { get; set; }
    string GateClass { get; }

    // The following list methods model TSafeHashStringList.Lock/Text/SaveToFile.
    void LockLogUsers();
    IReadOnlyList<string> GetLogUsersWhileLocked();
    void ReplaceLogUsersWhileLocked(IReadOnlyList<string> names);
    void UnlockLogUsers();
    void SaveLogUsersToFile();

    void WriteIniBool(string section, string key, bool value);
    void WriteIniInteger(string section, string key, int value);
}

public sealed record LogClientPacketSettings(int PacketType, bool LoggingEnabled, IReadOnlyList<string> UserNames);

/// <summary>Behavioral rules for packet category flags and the Delphi TStringList duplicate check.</summary>
public static class LogClientPacketSettingsRules
{
    public const int Move = 1;
    public const int Hit = 2;
    public const int Spell = 4;
    public const int Query = 8;
    public const int Team = 16;
    public const int Guild = 32;
    public const int Shop = 64;

    public static int ComposePacketType(bool move, bool hit, bool spell, bool query, bool team, bool guild, bool shop)
    {
        int value = 0;
        if (move) value |= Move;
        if (hit) value |= Hit;
        if (spell) value |= Spell;
        if (query) value |= Query;
        if (team) value |= Team;
        if (guild) value |= Guild;
        if (shop) value |= Shop;
        return value;
    }

    public static string ValidateUserName(string? rawName, IReadOnlyList<string> existingNames)
    {
        string name = Wave8_077_DelphiSysUtilsTrimPolicy.Trim(rawName);
        if (name.Length == 0) return "人物名称不能为空";
        if (existingNames.Any(existing => string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)))
            return "人物名称已经在列表中存在";
        return string.Empty;
    }
}

/// <summary>WinForms port of uFrmLogClientPacketSetting.pas and its 339x238 DFM.</summary>
public sealed class TFrmLogClientPacketSetting : Form
{
    private readonly ILogClientPacketSettingsHost _host;

    public CheckBox ChkLogMove { get; } = new() { Text = "移动相关", Location = new Point(8, 20), Size = new Size(74, 17) };
    public CheckBox ChkLogHit { get; } = new() { Text = "攻击相关", Location = new Point(8, 41), Size = new Size(74, 17) };
    public CheckBox ChkLogSpell { get; } = new() { Text = "魔法相关", Location = new Point(8, 62), Size = new Size(74, 17) };
    public CheckBox ChkLogQuery { get; } = new() { Text = "查询相关", Location = new Point(8, 83), Size = new Size(74, 17) };
    public CheckBox ChkLogTeam { get; } = new() { Text = "组队相关", Location = new Point(8, 104), Size = new Size(74, 17) };
    public CheckBox ChkLogGuild { get; } = new() { Text = "行会相关", Location = new Point(8, 125), Size = new Size(74, 17) };
    public CheckBox ChkLogShop { get; } = new() { Text = "商铺摆摊", Location = new Point(8, 146), Size = new Size(74, 17) };
    public CheckBox ChkLogOther { get; } = new() { Text = "其他操作", Location = new Point(8, 167), Size = new Size(74, 17), Checked = true, Enabled = false };
    public CheckBox ChkLogClientPacket { get; } = new() { Text = "开启封包记录", Location = new Point(8, 210), Size = new Size(105, 17), Font = new Font("SimSun", 9.75f, FontStyle.Bold, GraphicsUnit.Point) };
    public ListBox LogUserList { get; } = new() { Location = new Point(8, 20), Size = new Size(216, 141), IntegralHeight = false };
    public TextBox UserNameTextBox { get; } = new() { Location = new Point(35, 165), Size = new Size(100, 20) };
    public Button DeleteUserButton { get; } = new() { Text = "删除", Location = new Point(183, 164), Size = new Size(42, 22) };

    public TFrmLogClientPacketSetting(ILogClientPacketSettingsHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "封包记录设置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(339, 238);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("SimSun", 9.75f, FontStyle.Regular, GraphicsUnit.Point);

        var packetGroup = new GroupBox { Text = "封包类型", Location = new Point(8, 8), Size = new Size(87, 191) };
        packetGroup.Controls.AddRange(new Control[] { ChkLogMove, ChkLogHit, ChkLogSpell, ChkLogQuery, ChkLogTeam, ChkLogGuild, ChkLogShop, ChkLogOther });
        Controls.Add(packetGroup);

        var userGroup = new GroupBox { Text = "记录指定人物（为空表表示记录所有）", Location = new Point(101, 8), Size = new Size(231, 192) };
        userGroup.Controls.Add(new Label { Text = "人物", Location = new Point(7, 168), Size = new Size(24, 12) });
        userGroup.Controls.Add(LogUserList);
        userGroup.Controls.Add(UserNameTextBox);
        var add = new Button { Text = "添加", Location = new Point(138, 164), Size = new Size(42, 22) };
        add.Click += (_, _) => AddUser();
        userGroup.Controls.Add(add);
        DeleteUserButton.Click += (_, _) => DeleteSelectedUser();
        userGroup.Controls.Add(DeleteUserButton);
        LogUserList.Click += (_, _) => UpdateDeleteEnabled();
        LogUserList.SelectedIndexChanged += (_, _) => UpdateDeleteEnabled();
        Controls.Add(userGroup);

        var ok = new Button { Text = "确定", Location = new Point(176, 206), Size = new Size(75, 25) };
        ok.Click += (_, _) =>
        {
            CommitSettings();
            DialogResult = DialogResult.OK;
        };
        Controls.Add(ok);
        var cancel = new Button { Text = "取消", Location = new Point(256, 206), Size = new Size(75, 25), DialogResult = DialogResult.Cancel };
        Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;
        Controls.Add(ChkLogClientPacket);

        LoadFromHost();
    }

    public static DialogResult Show(IWin32Window? owner, ILogClientPacketSettingsHost host)
    {
        using var form = new TFrmLogClientPacketSetting(host);
        return owner is null ? form.ShowDialog() : form.ShowDialog(owner);
    }

    public void LoadFromHost()
    {
        int packetType = _host.PacketType;
        ChkLogMove.Checked = (packetType & LogClientPacketSettingsRules.Move) != 0;
        ChkLogHit.Checked = (packetType & LogClientPacketSettingsRules.Hit) != 0;
        ChkLogSpell.Checked = (packetType & LogClientPacketSettingsRules.Spell) != 0;
        ChkLogQuery.Checked = (packetType & LogClientPacketSettingsRules.Query) != 0;
        ChkLogTeam.Checked = (packetType & LogClientPacketSettingsRules.Team) != 0;
        ChkLogGuild.Checked = (packetType & LogClientPacketSettingsRules.Guild) != 0;
        ChkLogShop.Checked = (packetType & LogClientPacketSettingsRules.Shop) != 0;
        ChkLogClientPacket.Checked = _host.LoggingEnabled;

        _host.LockLogUsers();
        try
        {
            LogUserList.Items.Clear();
            foreach (string userName in _host.GetLogUsersWhileLocked()) LogUserList.Items.Add(userName);
        }
        finally { _host.UnlockLogUsers(); }
        UpdateDeleteEnabled();
    }

    /// <summary>Applies the same update and persistence sequence as the Delphi OK handler.</summary>
    public void CommitSettings()
    {
        int packetType = LogClientPacketSettingsRules.ComposePacketType(
            ChkLogMove.Checked, ChkLogHit.Checked, ChkLogSpell.Checked, ChkLogQuery.Checked,
            ChkLogTeam.Checked, ChkLogGuild.Checked, ChkLogShop.Checked);
        _host.PacketType = packetType;
        _host.LoggingEnabled = ChkLogClientPacket.Checked;

        string[] names = LogUserList.Items.Cast<object>().Select(item => item.ToString() ?? string.Empty).ToArray();
        _host.LockLogUsers();
        try { _host.ReplaceLogUsersWhileLocked(names); }
        finally { _host.UnlockLogUsers(); }
        _host.SaveLogUsersToFile();
        _host.WriteIniBool(_host.GateClass, "LogClientPacket", _host.LoggingEnabled);
        _host.WriteIniInteger(_host.GateClass, "LogClientPacketType", _host.PacketType);
    }

    public bool AddUser()
    {
        IReadOnlyList<string> existing = LogUserList.Items.Cast<object>().Select(item => item.ToString() ?? string.Empty).ToArray();
        string name = Wave8_077_DelphiSysUtilsTrimPolicy.Trim(UserNameTextBox.Text);
        string error = LogClientPacketSettingsRules.ValidateUserName(name, existing);
        if (error.Length > 0)
        {
            MessageBox.Show(this, error, "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            UserNameTextBox.Focus();
            return false;
        }
        LogUserList.Items.Add(name);
        return true;
    }

    public void DeleteSelectedUser()
    {
        if (LogUserList.Items.Count > 0 && LogUserList.SelectedIndex >= 0)
            LogUserList.Items.RemoveAt(LogUserList.SelectedIndex);
        UpdateDeleteEnabled();
    }

    private void UpdateDeleteEnabled() => DeleteUserButton.Enabled = LogUserList.Items.Count > 0 && LogUserList.SelectedIndex >= 0;
}
