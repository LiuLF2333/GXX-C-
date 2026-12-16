using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>A guild shown in the siege registration list.</summary>
public interface IAttackSabukGuild
{
    string Name { get; }
}

/// <summary>An existing siege registration whose scheduled date can be edited.</summary>
public interface IAttackSabukAttacker
{
    string GuildName { get; }
    DateTime AttackDate { get; set; }
}

/// <summary>Castle operations that were supplied by CurCastle in Delphi.</summary>
public interface IAttackSabukCastle
{
    IReadOnlyList<IAttackSabukAttacker> Attackers { get; }
    void AddAttackerInfo(IAttackSabukGuild guild, DateTime attackDate);
    void Save();
}

/// <summary>
/// Host adapter for the guild manager, selected attacker, castle and manager
/// form. This keeps M2Share globals and native Delphi object pointers outside
/// the managed dialog while making every side effect testable.
/// </summary>
public interface IAttackSabukWallHost
{
    IReadOnlyList<IAttackSabukGuild> Guilds { get; }
    IAttackSabukGuild? FindGuild(string guildName);
    IAttackSabukCastle? CurrentCastle { get; }
    IAttackSabukAttacker? SelectedAttacker { get; }
    void RefreshCastleAttackSabukWall();
    void ShowMessage(string message, string caption, MessageBoxIcon icon);
}

/// <summary>
/// WinForms port of TFrmAttackSabukWall. Control arrangement, captions,
/// defaults and button/list/check-box events follow AttackSabukWallConfig.dfm
/// and its event handlers.
/// </summary>
public sealed class AttackSabukWallConfigForm : Form
{
    private readonly IAttackSabukWallHost _host;
    private bool _addAttackGuild;
    private bool _loadingGuilds;

    public GroupBox GuildGroup { get; }
    public Label GuildNameLabel { get; }
    public Label AttackDateLabel { get; }
    public TextBox EditGuildName { get; }
    public DateTimePicker AttackDatePicker { get; }
    public Button ButtonOK { get; }
    public ListBox ListBoxGuild { get; }
    public CheckBox CheckBoxAll { get; }
    public Button ButtonCancel { get; }
    public bool IsAddMode => _addAttackGuild;

    public AttackSabukWallConfigForm(IAttackSabukWallHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));

        Text = "行会攻城配置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(411, 235);
        Font = new Font("SimSun", 9F, FontStyle.Regular, GraphicsUnit.Point);

        GuildGroup = new GroupBox
        {
            Text = "行会列表",
            Location = new Point(8, 8),
            Size = new Size(193, 217),
            TabIndex = 0
        };

        ListBoxGuild = new ListBox
        {
            Location = new Point(8, 16),
            Size = new Size(177, 193),
            IntegralHeight = false,
            TabIndex = 0
        };
        ListBoxGuild.SelectedIndexChanged += ListBoxGuildClick;
        GuildGroup.Controls.Add(ListBoxGuild);

        CheckBoxAll = new CheckBox
        {
            Text = "所有行会",
            AutoSize = true,
            Location = new Point(208, 16),
            TabIndex = 4
        };
        CheckBoxAll.CheckedChanged += CheckBoxAllClick;

        GuildNameLabel = new Label
        {
            Text = "行会名称:",
            AutoSize = false,
            Location = new Point(208, 52),
            Size = new Size(56, 18),
            TextAlign = ContentAlignment.MiddleLeft
        };

        AttackDateLabel = new Label
        {
            Text = "攻城时间:",
            AutoSize = false,
            Location = new Point(208, 76),
            Size = new Size(56, 18),
            TextAlign = ContentAlignment.MiddleLeft
        };

        EditGuildName = new TextBox
        {
            Location = new Point(264, 48),
            Size = new Size(137, 20),
            TabIndex = 1
        };

        AttackDatePicker = new DateTimePicker
        {
            Location = new Point(264, 72),
            Size = new Size(137, 20),
            Format = DateTimePickerFormat.Short,
            TabIndex = 2
        };

        ButtonOK = new Button
        {
            Text = "确定(&O)",
            Location = new Point(256, 192),
            Size = new Size(75, 25),
            TabIndex = 3,
            DialogResult = DialogResult.None
        };
        ButtonOK.Click += ButtonOKClick;

        ButtonCancel = new Button
        {
            Text = "取消(&C)",
            Location = new Point(336, 192),
            Size = new Size(75, 25),
            TabIndex = 5,
            DialogResult = DialogResult.Cancel
        };
        ButtonCancel.Click += ButtonCancelClick;

        Controls.Add(GuildGroup);
        Controls.Add(CheckBoxAll);
        Controls.Add(GuildNameLabel);
        Controls.Add(AttackDateLabel);
        Controls.Add(EditGuildName);
        Controls.Add(AttackDatePicker);
        Controls.Add(ButtonOK);
        Controls.Add(ButtonCancel);
        AcceptButton = ButtonOK;
        CancelButton = ButtonCancel;
    }

    /// <summary>Configure add/edit mode, reload guilds, then show the modal form.</summary>
    public DialogResult Open(bool add)
    {
        Prepare(add);
        return ShowDialog();
    }

    public DialogResult Open(bool add, IWin32Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        Prepare(add);
        return ShowDialog(owner);
    }

    /// <summary>Loads the dialog state without showing it, for host integration and tests.</summary>
    public void Prepare(bool add)
    {
        _addAttackGuild = add;

        if (add)
        {
            Text = "增加攻城行会";
            EditGuildName.Text = string.Empty;
            AttackDatePicker.Value = DateTime.Today;
        }
        else if (_host.SelectedAttacker is { } selected)
        {
            Text = "编辑攻城行会 " + selected.GuildName;
            EditGuildName.Text = selected.GuildName;
            AttackDatePicker.Value = ClampToPickerRange(selected.AttackDate);
        }
        else
        {
            Text = "编辑攻城行会";
            EditGuildName.Text = string.Empty;
            AttackDatePicker.Value = DateTime.Now;
        }

        LoadGuildList();
    }

    /// <summary>Runs the same save/refresh/close path as the OK button.</summary>
    public void Submit() => ButtonOKClick(this, EventArgs.Empty);

    private void LoadGuildList()
    {
        bool wasLoading = _loadingGuilds;
        _loadingGuilds = true;
        try
        {
            ListBoxGuild.BeginUpdate();
            try
            {
                ListBoxGuild.Items.Clear();
                foreach (var guild in _host.Guilds)
                    ListBoxGuild.Items.Add(new GuildListItem(guild));
                ListBoxGuild.ClearSelected();
            }
            finally { ListBoxGuild.EndUpdate(); }
        }
        finally { _loadingGuilds = wasLoading; }
    }

    private void ButtonOKClick(object? sender, EventArgs e)
    {
        if (_host.CurrentCastle is not { } castle)
        {
            Close();
            return;
        }

        ButtonOK.Enabled = false;
        var guildName = TrimDelphi(EditGuildName.Text);
        var attackDate = AttackDatePicker.Value.Date;

        if (_addAttackGuild)
        {
            if (CheckBoxAll.Checked)
            {
                foreach (var guild in _host.Guilds)
                    castle.AddAttackerInfo(guild, attackDate);
                castle.Save();
            }
            else
            {
                var guild = _host.FindGuild(guildName);
                if (guild is null)
                {
                    // The Delphi handler disables the OK button before this
                    // validation and exits without re-enabling it. Preserve
                    // that visible event behavior for compatibility.
                    _host.ShowMessage("输入的行会不存在！", "提示信息", MessageBoxIcon.Question);
                    return;
                }
                castle.AddAttackerInfo(guild, attackDate);
                castle.Save();
            }
        }
        else if (CheckBoxAll.Checked)
        {
            foreach (var attacker in castle.Attackers)
                attacker.AttackDate = attackDate;
            castle.Save();
        }
        else if (_host.SelectedAttacker is { } selected)
        {
            selected.AttackDate = attackDate;
            castle.Save();
        }

        _host.RefreshCastleAttackSabukWall();
        Close();
    }

    private void ListBoxGuildClick(object? sender, EventArgs e)
    {
        if (_loadingGuilds) return;
        EditGuildName.Text = ListBoxGuild.SelectedItem is GuildListItem item
            ? item.Guild.Name
            : string.Empty;
    }

    private void CheckBoxAllClick(object? sender, EventArgs e) =>
        EditGuildName.Enabled = !CheckBoxAll.Checked;

    private void ButtonCancelClick(object? sender, EventArgs e) => Close();

    private static DateTime ClampToPickerRange(DateTime value)
    {
        if (value < DateTimePicker.MinimumDateTime) return DateTimePicker.MinimumDateTime;
        if (value > DateTimePicker.MaximumDateTime) return DateTimePicker.MaximumDateTime;
        return value;
    }

    // Delphi SysUtils.Trim removes code units through U+0020; .NET Trim also
    // removes wider Unicode whitespace.
    private static string TrimDelphi(string value)
    {
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value[start..end];
    }

    private sealed record GuildListItem(IAttackSabukGuild Guild)
    {
        public override string ToString() => Guild.Name;
    }
}
